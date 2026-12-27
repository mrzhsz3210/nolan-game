using Godot;
using Nolan.Core.Winter;
using Nolan.Persistence;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private SaveSlot[]? _cached;
    private static bool BadFile(Exception ex)=>ex is IOException or UnauthorizedAccessException or
        InvalidDataException or System.Text.Json.JsonException or InvalidOperationException or ArgumentException;

    private const string BrokenResume = "旧续玩档损坏，原文件会单独保留。可恢复的备份已列入暂存。";
    private bool KeepResume(out bool damaged)
    {
        damaged=false;
        try
        {
            damaged=!_saves.PreserveResume();
            return true;
        }
        catch(Exception ex)when(BadFile(ex))
        {
            Warning("上一份进度无法另存。"+ex.Message);
            return false;
        }
    }
    private void OpenSlots(string mode)
    {
        _cached=null;
        _return=_screen;_restoreQuestion=_question;_slotMode=mode;
        if(_screen==Place.Map && _play.Active?.Playing==true)
        {
            _play.Play(false);
            ResumePoint();
        }
        ShowPage(Place.Slots);
    }
    private void LoadSlot(string key,bool backup=false)
    {
        try
        {
            var loaded=_saves.Load(key,_check?null:(ulong)Random.Shared.NextInt64(),backup);
            bool damaged=false;
            if(key!="resume")
            {
                if((_screen==Place.Map || _screen==Place.Slots && _return==Place.Map) && _play.Active!=null)
                    _saves.Save("held-"+WinterSaves.NewKey(),_play.Capture());
                else if(!KeepResume(out damaged))return;
            }
            _play=loaded;
            if(_play.Active!=null)
            {
                EnterMap();
                if(_play.Active.DeliveredReports<_play.Active.Reports.Length)
                    Settle(_play.AdvanceTo(_play.Active.Minute));
            }
            else ShowPage(Place.Borders);
            if(key!="resume" || backup)ResumePoint();
            if(damaged && _notice=="")Warning(BrokenResume);
        }
        catch(Exception ex)when(BadFile(ex))
        {
            if(!backup && _saves.Has(key,true))
                Confirm("无法读取此档。要尝试恢复它的上一份备份吗？",()=>LoadSlot(key,true));
            else Warning("未能载入。"+ex.Message);
        }
    }

    private void LeaveAttempt()
    {
        var state=_play.WithoutAttempt();
        TryWrite(()=>{
            var restore=WinterSession.Restore(_book,state);
            _saves.Save("held-"+WinterSaves.NewKey(),_play.Capture());
            _saves.Save("resume",state);
            _play=restore;
            ShowPage(Place.Borders);
        });
    }
    private void Collection()
    {
        Art(_root,"Home",0,0,W,H);
        Shade(_root,0,0,W,H,new Color(Dark,.97f),new Color(Dark,.64f));
        Txt(_root,"试演收藏     /     本机所有历史",16,Gold,63,50,600,36,_ui.Bold);
        Txt(_root,"已见结局",38,Paper,61,105,528,60,_ui.Serif);
        Txt(_root,"在此留名的结局来自各自的历史。若要回看原文，请读取相应的篇章记录。",17,Soft,63,176,W-139,39);
        string[] seen;
        try{seen=_saves.Seen();}
        catch(Exception e)when(BadFile(e)){seen=["未能读取目录，请检查本机记录。"];}
        int rows=Math.Max(3,(int)((H-356)/80)), count=3*rows, pages=Math.Max(1,(seen.Length+count-1)/count);
        var width=(W-122)/3;
        if(seen.Length==0)Txt(_root,"还没有封卷的经历。",21,Gold,65,285,578,43,_ui.Serif);
        int i=0;
        foreach(var name in seen.Skip(count*_page).Take(count))
        {
            var mat=Mat(_root,new Color(Deep,.96f),Rule,2).At(64+i%3*width,243+(i/3)*80,width-17,68);
            Txt(mat,"◆",16,Gold,19,0,35,68);
            Txt(mat,name,21,Paper,56,0,width-88,68,_ui.Serif);
            i++;
        }
        if(pages>1)Nav(_root,W-295,H-94,230,_page,pages,j=>{_page=j;Refresh();});
        Btn(_root,"Back","返回标题",63,H-97,172,46,Back,Tone.Primary,17);
        Btn(_root,"Records","篇章与分支",251,H-97,167,46,()=>OpenSlots("history"));
    }
    private void SaveManual(string key)
    {
        void Write()=>TryWrite(()=>{
            _saves.Save(key,_play.Capture());_cached=null;
            Warning("存入手动档 "+key[^1]+"。");
        });
        if(_saves.Has(key))Confirm("用眼下的进度覆盖手动档 "+key[^1]+"？上一次内容会保留为备份。",Write);
        else Write();
    }
    private void Slots()
    {
        bool inStory=_return==Place.Map;
        Art(_root,"Court",0,0,W,H);
        Mat(_root,new Color(Dark,.91f)).Fill();
        float left=Math.Clamp(W*.245f,305,417);
        Txt(_root,"白 榆 冬 赈    /    本机",15,Gold,45,41,left-60,35,_ui.Bold);
        Txt(_root,"存档与历史",30,Paper,43,84,left-60,48,_ui.Serif);
        Btn(_root,"Back",inStory?"回到当前经历":"返回",43,H-91,left-92,47,Back,Tone.Primary,17);
        int i=0;
        foreach(var (id,title) in new[]{("manual","手动存档"),("month","月初自动档"),("history","篇章与分支"),("held","暂存的经历")})
        {
            Btn(_root,"Group_"+id,title,43,172+i++*61,left-92,48,()=>{
                _slotMode=id;_page=0;_cached=null;Refresh();
            },id==_slotMode?Tone.Selected:Tone.Plain,17);
        }
        if(inStory)Btn(_root,"Discard","结束这次尝试",43,H-213,left-92,44,()=>
            Confirm("把本次尝试单独暂存，回到选择人物以前？手动档、月初档和已经完成的篇章全部保留。",LeaveAttempt),Tone.Warning);
        if(inStory)Btn(_root,"Title","保存并回到标题",43,H-153,left-92,44,()=>{
            TryWrite(()=>{_saves.Save("resume",_play.Capture());ShowPage(Place.Cover);});
        });
        bool manual=_slotMode=="manual";
        if(_cached==null)
        {
            try
            {
                _cached=_saves.List(_slotMode).ToArray();
                if(manual)_cached=Enumerable.Range(1,3).Select(j=>_cached.FirstOrDefault(s=>s.Key=="manual"+j)??
                    new SaveSlot("manual"+j,"空白位置","",false,DateTime.MinValue)).ToArray();
            }
            catch(Exception ex)when(BadFile(ex)){_cached=[];Warning("未能读取目录。"+ex.Message);}
        }
        var panel=Sheet(_root,new Color(Deep,.95f),Rule,3).At(left,44,W-left-53,H-84);
        float width=W-left-111;
        string text=_slotMode switch
        {
            "manual"=>"手动档保留当前时刻与尚未答复的选择。F5 可覆盖第一个位置。",
            "month"=>"月初零时留存。载入时送达上月报告，已经结清的收支保持原样。",
            "history"=>"每次完成一篇都留一份独立记录。读取后可从已见节点另开历史。",
            _=>"换档或新开历史前保存的进度。可从中途接着玩。"
        };
        Txt(panel,text,16,Gold,29,19,width,41);
        Line(panel,29,72,width);
        int count=manual?3:Math.Max(4,(int)((H-251)/93)),pages=Math.Max(1,(_cached.Length+count-1)/count);
        float pitch=Math.Min(manual?133:113,(H-251)/count);
        _page=Math.Clamp(_page,0,pages-1);
        if(_cached.Length==0)Txt(panel,"这里还没有记录。",22,Soft,31,133,width,47,_ui.Serif);
        int j=0;
        foreach(var data in _cached.Skip(_page*count).Take(count))
        {
            int number=_page*count+j;
            float y=88+pitch*j++;
            var row=Mat(panel,Dark,Rule,3).At(26,y,width+6,pitch-9);
            string label=manual?(number+1)+"    /    "+data.Caption:data.Caption;
            bool file=data.Created!=DateTime.MinValue;
            bool recovery=file && !data.Valid && _saves.Has(data.Key,true);
            Fitted(row,label,18,data.Valid?Paper:Dull,18,10,width-(inStory && manual?355:274),31,_ui.Bold);
            Fitted(row,data.When,14,Soft,18,45,width-270,27);
            if(file)Txt(row,data.Created.ToString("MM-dd  HH:mm"),14,Dull,width-290+(inStory && manual?-32:47),11,121,30,null,Align.Right);
            if(inStory && manual)
                Btn(row,"Write"+number,"保存",width-198,(pitch-49)/2,79,40,()=>SaveManual(data.Key),Tone.Plain);
            Btn(row,"Read"+number,recovery?"备份":"读取",width-104,(pitch-49)/2,91,40,()=>{
                if(inStory)Confirm("载入这份存档？当前经历会另外暂存。",()=>LoadSlot(data.Key,recovery));
                else LoadSlot(data.Key,recovery);
            },Tone.Selected,16,data.When,data.Valid||recovery);
        }
        if(pages>1)Nav(panel,26,H-159,207,_page,pages,j=>{_page=j;Refresh();});
        if(_saves.Has("resume"))
            Btn(panel,"Continue","继续上次进度",width-123,H-159,147,40,()=>LoadSlot("resume"),Tone.Plain,15);
    }

    private void OpenFork(Role who)
    {
        _from=who;_forkName="白榆冬赈 · "+(_play.Capture().Revision+1)+" 号分支";
        _forkNote="";_node=0;
        ShowPage(Place.Fork);
    }
    private LineEdit BoxFor(string id,string value,string prompt,int limit,float x,float y,float w,Action<string> update)
    {
        var box=_root.Put(new LineEdit{Name=id,Text=value,PlaceholderText=prompt, MaxLength=limit,
            ClearButtonEnabled=true, CaretBlink=true}).At(x,y,w,46);
        box.AddThemeColorOverride("font_color",Paper);
        box.AddThemeColorOverride("font_placeholder_color",Soft);
        box.AddThemeColorOverride("caret_color",Gold);
        foreach(string key in new[]{"normal","focus"})
        {
            var border=Box(Dark,key=="focus"?Gold:Rule,2);
            border.SetContentMarginAll(10);
            box.AddThemeStyleboxOverride(key,border);
        }
        box.TextChanged+=s=>update(s);
        return box;
    }
    private void ReadForkFields()
    {
        // 输入法提交的整段文字未必触发逐键信号。切换节点和最终送出前读取控件内的实际内容。
        if(_nameBox!=null)_forkName=_nameBox.Text;
        if(_noteBox!=null)_forkNote=_noteBox.Text;
    }
    private void ForkPage()
    {
        Art(_root,"Court",0,0,W,H);
        Shade(_root,0,0,W,H,new Color(Dark,.97f),new Color(Dark,.68f));
        float x=Math.Clamp(.058f*W,59,115),width=W-2*x;
        Txt(_root,_book.Person(_from).Full+"   /   重玩分支",16,Gold,x,31,width,36,_ui.Bold);
        Txt(_root,"再过一次这个冬天",34,Paper,x-2,81,width,53,_ui.Serif);
        Txt(_root,"原有历史保持封存。新选择影响他人已经做过的关键决定时，只须从受影响的地方续办。",16,Soft,x,143,width,34);
        _nameBox=BoxFor("HistoryName",_forkName,"输入历史名称",32,x,195,width*.39f,t=>_forkName=t);
        _noteBox=BoxFor("Notes",_forkNote,"备注，可留空",150,x+width*.39f+14,195,width*.61f-14,t=>_forkNote=t);
        Line(_root,x,270,width,Ochre);
        var choices=_play.Bookmarks(_from).Prepend((Key:"",Title:"从这一篇的开头")).ToArray();
        float cell=(width-30)/3,pitch=Math.Min(55,(H-409)/MathF.Ceiling(choices.Length/3f));
        for(int i=0;i<choices.Length;i++)
        {
            int k=i;
            var mark=choices[i];
            string stamp=i==0?"开篇":WinterTime.Date(_book[mark.Key].When).ToString("MM.dd");
            Btn(_root,"Branch"+i,stamp+"    "+mark.Title,x+i%3*(cell+15),296+(i/3)*pitch,cell,pitch-7,
                ()=>{_node=k;Refresh();},_node==i?Tone.Selected:Tone.Plain,16);
        }
        Btn(_root,"Back","取消",x,H-98,123,51,Back);
        void Split(bool replay)
        {
            ReadForkFields();
            if(string.IsNullOrWhiteSpace(_forkName)){Warning("请为这份分支取一个名称。");return;}
            if(_forkName.Length>32 || _forkNote.Length>150)
            {Warning("名称最多 32 字，备注最多 150 字，部分特殊字符计两字。");return;}
            var mark=choices[_node];
            var draft=_play.Fork(WinterSaves.NewKey(),_forkName,_forkNote,replay?_from:null,
                replay && mark.Key!=""?mark.Key:null);
            TryWrite(()=>{
                if(!replay) _saves.Milestone(draft.Capture());
                _saves.Save("resume",draft.Capture());
                _play=draft;
                if(replay){EnterMap();Forward();}else ShowPage(Place.Borders);
            });
        }
        Btn(_root,"Copy","复制整份历史",W-x-437,H-98,181,51,()=>Split(false),Tone.Plain,17);
        Btn(_root,"ForkNow","从选定节点重玩",W-x-237,H-98,237,51,()=>Split(true),Tone.Primary,18);
    }
}
