using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private void ReadRole(Role who)
    {
        if(!_play.IsDone(who))return;
        _archiveRole=who; ShowPage(Place.Inspect); _full="archive";
    }
    private void Inspect()
    {
        var who=_book.Person(_archiveRole);
        var ch=_play.Capture().Finished.Single(x=>x.Role==who.Id);
        var v=_play.Read(who.Id);
        Fitted(_root,who.Full+"   /   "+ch.FinalTitle,27,Paper,42,27,W-814,50,_ui.Serif);
        Btn(_root,"ViewLife","人物生涯",W-740,30,122,41,()=>OpenCareer(who.Id),Tone.Selected,17);
        Btn(_root,"ReviewArchive","经历",W-608,30,84,41,()=>{_full="archive";_page=0;Refresh();},
            _full=="archive"?Tone.Selected:Tone.Plain);
        Btn(_root,"ReviewReports","报告",W-514,30,84,41,()=>{_full="reports";_page=0;Refresh();},
            _full=="reports"?Tone.Selected:Tone.Plain);
        Btn(_root,"ReviewResult","本篇结尾",W-420,30,110,41,()=>{_full="ending";_page=0;Refresh();},
            _full=="ending"?Tone.Selected:Tone.Plain);
        Btn(_root,"Replay","从这里重玩",W-300,30,138,41,()=>OpenFork(who.Id),Tone.Primary);
        Btn(_root,"Back","国界",W-151,30,104,41,Back,Tone.Plain);
        ReadingRoom(v,true);
    }
    private void ReadingRoom(PlayerView v,bool review)
    {
        float h=H-Upper;
        var host=Sheet(_root,Deep).At(0,Upper,W,h);
        if(_full=="rolls"){DivisionRecords(host,h,review,v);if(_entry!=null)ReadPaper(v,_entry);return;}
        if(_full=="opinions"){LocalView(host,v,h,review);return;}
        if(_full=="survey"){Survey(host,h,review,v);return;}
        string title;
        PanelLine[] entries;
        var person=_book.Person(v.Role);
        switch(_full)
        {
            case "overview" when !review && _play.CurrentConditions() is {} overview:
                title=overview.Title;entries=overview.Lines;break;
            case "sheet":
                var detail=v.Sections.FirstOrDefault(d=>d.Id==_drawer)??v.Sections.First();
                title=detail.Title; entries=detail.Lines;break;
            case "enclosures" when _litReport is {} original && v.Reports.Contains(original):
                title=original.Heading+"   /   分项";
                entries=original.Details.Select(d=>new PanelLine(d.Heading,d.Text,d.Author)).ToArray();
                break;
            case "reports":
                title=person.Paper;
                entries=v.Reports.Reverse().Select(r=>new PanelLine(r.Heading,r.Text,
                    r.Addendum?"补报":r.Annual?"年报":"原报")).ToArray();
                break;
            case "archive":
                title="历史档案"; entries=v.Archive;break;
            case "ending":
                var part=_play.Capture().Finished.Single(c=>c.Role==v.Role);
                title="本篇封卷";entries=[new(part.FinalTitle,part.FinalText)];break;
            case "options":
                title="试演设置";entries=[];break;
            default:
                title="二十城";entries=[];break;
        }
        bool art=_full!="cities";
        float margin=art?Math.Clamp(W*.282f,341,440):20;
        if(art)
        {
            string painting=_full=="sheet"?_drawer switch
            {
                "vote"=>"Chamber","meeting"=>"Cabinet","probe" or "works"=>"Elm",_=>v.Artwork
            }:v.Artwork;
            Art(host,painting,0,0,margin,h);
            Shade(host,0,0,margin,h,new Color(Dark,.08f),new Color(Dark,.94f),true);
            Mat(host,Ochre).At(margin-1,0,1,h);
            Txt(host,review?"封存于这份历史":"当时所见",16,Gold,35,h-155,margin-70,29,_ui.Bold);
            Txt(host,person.Name,28,Paper,33,h-121,margin-60,50,_ui.Serif);
            Fitted(host,_play.Capture().Name,16,Soft,34,h-62,margin-62,35);
        }
        float x=margin+41,w=W-x-50;
        Txt(host,title,27,Paper,x,17,w-191,50,_ui.Serif);
        if(_full=="enclosures" && _litReport is {} attached)
            Btn(host,"ReturnReport","回到总报",W-188,21,142,38,()=>OpenMonth(v,PeriodOf(attached)));
        else if(!review)Btn(host,"CloseSheet","收起    ×",W-156,21,110,38,Back);
        Line(host,x,79,w,Ochre);
        if(_full=="options"){Options(host,x,w);return;}
        if(_full=="cities"){Gazette(host,v,x,w,h);return;}
        if(_full=="sheet" && _drawer=="tree"){TreeDetails(host,v,entries,x,w,h);return;}
        if(_full=="overview")
        {
            int target=0;
            foreach(var targetPage in v.Sections)
            {
                string label=targetPage.Id switch { "tree" => v.Role==Role.Oswin?"展开国策树":"展开行政树",
                    "works"=>"查看决议","probe"=>"查阅核查记录",_=>"查看"+targetPage.Title };
                Btn(host,"Jump_"+targetPage.Id,label+"   ›",36,36+target++*51,190,41,()=>{
                    _drawer=targetPage.Id;_leftPage=0;OpenPlan(v);
                },Tone.Plain,16);
            }
            if(v.Scene!=null)
                Btn(host,"ReturnQuestion","回到待答事项   ›",36,36+target*51,190,41,()=>{
                    _full="";_page=0;Forward();
                },Tone.Primary,16);
        }
        if(_full=="sheet" && _drawer=="vote")
        {
            var fan=Sheet(host,new Color(Dark,.89f),Ochre).At(22,41,margin-45,231);
            Txt(fan,"追加案   /   46 席",17,Paper,0,7,margin-45,34,_ui.Bold,Align.Center);
            var dots=fan.Put(new CallArt{MouseFilter=MouseFilterEnum.Ignore}).At(14,49,margin-74,119);
            var ballots=_play.Ballots();
            dots.Seats=ballots.LastOrDefault(t=>t.Id=="winter-supplement")?.Seats;
            if(ballots.Length>0)
                Btn(host,"OpenRoll","逐席查阅   /   历次表决",26,294,margin-54,42,OpenRolls,Tone.Selected);
            var result=v.Ballot is {} a?$"赞成 {a.Yes}    反对 {a.No}    弃权 {a.Abstain}":"尚未唱票";
            Txt(fan,result,16,Gold,0,179,margin-45,40,null,Align.Center);
        }
        bool reports=_full is "reports" or "ending";
        int n=_full=="ending"?1:ItemsOnPage(reports);
        int pages=Math.Max(1,(entries.Length+n-1)/n);
        _page=Math.Clamp(_page,0,pages-1);
        float pitch=(h-152)/n;
        if(entries.Length==0)
        {
            Txt(host,"这个月还没有结清。",25,Paper,x,137,w,51,_ui.Serif);
            Para(host,"月末结算后，次月收到报告。原报在前，迟到的材料另外归档。",17,Soft,x,205,w,85);
        }
        int i=0;
        foreach(var entry in entries.Skip(_page*n).Take(n))
        {
            float y=92+pitch*i++;
            if(_full=="reports")
            {
                var report=v.Reports[^(i+_page*n)];
                if(report==_litReport)Mat(host,Lichen).At(x-12,y+1,3,pitch-14);
                int month=PeriodOf(report);
                if(report.Details.Length>0)
                    Btn(host,"Departments"+(i-1),"分项  "+report.Details.Length,x+w-354,y,88,31,()=>{
                        _litReport=report;_full="enclosures";_page=0;Refresh();
                    },Tone.Selected,15);
                var paper=v.Archive.Select(a=>a.Record).OfType<Reading>().FirstOrDefault(r=>MonthOf(r)==month &&
                    (!report.Addendum || r.Scene=="supplement"));
                if(paper!=null)
                    Btn(host,"Source"+(i-1),"关联原件",x+w-256,y,96,31,()=>{_entry=paper;Refresh();},Tone.Plain,15);
                if(v.Role==Role.Oswin && _play.Statistics(month)!=null)
                    Btn(host,"Graph"+(i-1),"产出",x+w-151,y,66,31,()=>{
                        _observed=month;_frozen=month==11&&!report.Addendum;_full="survey";Refresh();
                    },Tone.Plain,15);
            }
            if(entry.Record is {} record)
            {
                Btn(host,"OpenEntry"+(i-1),"原件  ›",x+w-91,y-1,91,32,()=>{_entry=record;Refresh();},Tone.Plain,15);
                Txt(host,entry.Tag,15,Lichen,x+w-244,y,138,30,null,Align.Right);
            }
            else Txt(host,entry.Tag,15,Lichen,x+w-145,y,145,30,null,Align.Right);
            Txt(host,entry.Title,18,Gold,x,y,w-(_full=="reports"?360:entry.Record==null?138:249),30,_ui.Bold);
            int size=_full=="ending"?21:16;
            while(size>14 && ParagraphHeight(entry.Text,size,w,2)>pitch-41)size--;
            Para(host,entry.Text,size,Paper,x,y+32,w,pitch-37,null,2);
            Line(host,x,y+pitch-6,w);
        }
        if(pages>1)Nav(host,x,h-54,185,_page,pages,i=>{_page=i;Refresh();});
        if(review && _full=="sheet")
            Btn(host,"ReviewBack","回到经历",43,357,157,41,()=>{_full="archive";_page=0;Refresh();});
        if(review && _full!="sheet" && v.Role==Role.Oswin)
            Btn(host,"ReadRoll","历次记名表决",43,251,157,41,OpenRolls);
        if(review && _full!="sheet" && v.Role<=Role.Ilena)
        {
            Btn(host,"LaterCrown","晚年交接推演",43,v.Role==Role.Oswin?304:198,157,41,StartOldFile,Tone.Plain,16,
                "从铎林旧案到退位交接。兄妹共用本次推演的答复，另开历史可重选。含剧透，不写回正卷。");
        }
        if(review && _full!="sheet")
            Btn(host,"Hear","铎林听证    ›",43,v.Role switch {Role.Oswin=>357,Role.Ilena=>251,Role.Karla=>92,_=>39},157,41,
                ()=>OpenProceedings(false),Tone.Selected,16,"从本篇看同一场听证。与晚年交接共用意见和卷架。");
        if(review && _full!="sheet" && v.Role==Role.Oswin)
            Btn(host,"ReadTax","税案与决算",43,39,157,41,()=>OpenTax(true));
        if(review && _full!="sheet" && v.Role==Role.Oswin)
            Btn(host,"ReadGDP","产出与更正",43,92,157,41,OpenSurvey);
        if(review && _full!="sheet" && v.Role<=Role.Ilena)
            Btn(host,"ReadTree",v.Role==Role.Oswin?"回看国策树":"回看行政树",43,v.Role==Role.Oswin?198:92,157,41,()=>{
                _drawer="tree";_full="sheet";_sectionIndex=0;Refresh();
            });
        if(review && _full!="sheet" && v.Role<Role.Celestin)
            Btn(host,"ReadOpinion","市情与换届",43,v.Role==Role.Oswin?145:39,157,41,()=>OpenOpinion(4));
        string foot= _full=="overview"?"点左侧查看相关办理事项。原件限本人经手的文书。":_full=="enclosures"?"各部来文按收到时的内容封存，只供查阅。":_full=="reports"?"按送达顺序倒排。原报保留，补报另附。":"这里只收录本篇已经取得的材料。";
        Txt(host,foot,14,Soft,x+203,h-53,w-203,36,null,Align.Right);
        if(_entry!=null)ReadPaper(v,_entry);
    }

    private void Options(Control host,float x,float w)
    {
        Btn(host,"Auto",_readThrough?"连读开启":"逐件停留",x,106,171,42,()=>{_readThrough=!_readThrough;Settings();Refresh();},
            _readThrough?Tone.Selected:Tone.Plain,16);
        Txt(host,"连读会在选择后推进到下一处待答，保留月初存档。",16,Paper,x+191,103,w-191,48);
        Btn(host,"Edges",_edges?"边缘移动开启":"边缘移动关闭",x,174,171,42,()=>{_edges=!_edges;Settings();Refresh();},
            _edges?Tone.Selected:Tone.Plain,16);
        Txt(host,"鼠标靠近大地图边缘时，沿该方向平移。",16,Paper,x+191,172,w-191,48);
        Line(host,x,247,w);
        Txt(host,"操作",22,Gold,x,264,w,38,_ui.Serif);
        Para(host,"空格    暂停或继续       1 / 2 / 3    时间速度       Enter    到下一件事\n"+
            "滚轮    缩放       中键拖动或 WASD    移动地图       Esc    逐层收起\n"+
            "F5    覆盖手动档一       F9    读取手动档一\n\n"+
            "遇到待答事项会自动暂停。收起现场后，可查看地图、地点和报告。\n"+
            "生活篇点亮的地点通往本时段的选择。随处看看不扣款，也不耗时间。",
            17,Soft,x,318,w,H-Upper-326,null,7);
    }

    private void Gazette(Control host,PlayerView v,float x,float w,float h)
    {
        float cell=(w-28)/2;
        for(int i=0;i<20;i++)
        {
            var city=v.Cities[i];int id=i;
            float pitch=(h-137)/10;
            var b=Btn(host,"City"+i,"",x+i/10*(cell+28),93+i%10*pitch,cell,pitch-5,()=>{
                _full="";_city=id;_cityFront=true;Refresh();
            },i==_city?Tone.Selected:Tone.Plain,16,city.Industry);
            Txt(b,city.Name,16,i==4?Gold:Paper,16,0,156,pitch-5,_ui.Bold);
            Txt(b,city.Residents.ToString("N0")+" 人",15,Soft,183,0,136,pitch-5);
            Txt(b,city.Treasury!=""?city.Treasury:city.Industry,14,Lichen,314,0,cell-325,pitch-5,null,Align.Right);
        }
        Txt(host,"选择任一城市查看详情。以辖区人口计，各城上缴按年核定。",14,Soft,x,h-38,w,27);
    }

    private void TreeDetails(Control host,PlayerView v,PanelLine[] _,float x,float w,float h,PlanBoard? archive=null)
    {
        var board=archive??_play.Planning(v.Role)!;
        var nodes=board.Tiles;
        int index=Math.Clamp(_sectionIndex,0,nodes.Length-1);
        var row=nodes[index];
        float margin=x-41;
        var status=Sheet(host,new Color(Dark,.91f),Ochre,2).At(24,38,margin-48,298);
        for(int i=0;i<2;i++)
        {
            Txt(status,board.Slots[2*i],16,Lichen,22,14+90*i,margin-87,33,_ui.Bold);
            Txt(status,board.Slots[2*i+1],19,Paper,22,48+90*i,margin-82,40,_ui.Serif);
        }
        Line(status,21,198,margin-90,Ochre);
        Para(status,board.Caption,15,Soft,22,215,margin-88,79);
        float gap=23,bw=(w-2*gap)/3,step=(h-226)/(nodes.Max(n=>n.Row)+1),high=step-12;
        Vector2 Center(PlanTile n)=>new(x+n.Column*(bw+gap)+bw/2,96+n.Row*step+high/2);
        void Edge(PlanTile a,PlanTile b)
        {
            var u=Center(a);var d=Center(b);
            float midY=(u.Y+d.Y)/2;
            Color line=a.State is "已成" or "前史" or "已调" or "已核" or "办结" or "已发"?Lichen:Ochre;
            if(a.Row!=b.Row)
            {
                Mat(host,line).At(u.X,u.Y,1,midY-u.Y);
                Mat(host,line).At(d.X,midY,1,d.Y-midY);
            }
            if(u.X!=d.X)Mat(host,line).At(Math.Min(u.X,d.X),midY,Math.Abs(d.X-u.X),1);
        }
        foreach(var entry in nodes)
            foreach(string name in entry.From)Edge(nodes.Single(t=>t.Title==name),entry);
        for(int i=0;i<nodes.Length;i++)
        {
            var id=i;var item=nodes[i];
            var origin=Center(item)-new Vector2(bw/2,high/2);
            var btn=Btn(host,"Node"+i,"",origin.X,origin.Y,bw,high,
                ()=>{_sectionIndex=id;Refresh();},index==id?Tone.Selected:item.Current?Tone.Warning:Tone.Plain,16,item.Detail);
            Txt(btn,item.Title,16,Paper,13,0,bw-81,high,_ui.Bold);
            Txt(btn,item.State,14,item.Current?Paper:item.State is "已成" or "已核" or "办结"?Lichen:Gold,bw-74,0,62,high,null,Align.Right);
        }
        Line(host,x,h-134,w,Ochre);
        Txt(host,row.Title=="诺岚的未来"?"奥斯温陛下，诺岚的未来":row.Title,20,Gold,x,h-125,w-195,36,_ui.Serif);
        int font=17;
        while(font>14&&ParagraphHeight(row.Detail,font,w-201,2)>80)font--;
        Para(host,row.Detail,font,Paper,x,h-83,w-201,78,null,2);
        Btn(host,"Brief","翻开札记   ›",43,356,157,41,()=>{_brief=true;Refresh();});
        if(row.Paper!=null)
            Btn(host,"PlanRecord","查看原件",x+w-181,h-121,181,40,()=>{_entry=row.Paper;Refresh();});
        if(archive!=null)
            Btn(host,"ExitFrozen",_archiveRole==Role.Ilena?"回到新君任务树":"回到尾声",x+w-181,h-67,181,45,Back);
        else if(_screen==Place.Inspect)
            Btn(host,"ReadAgain","回到经历",x+w-181,h-67,181,45,()=>{_full="archive";_page=0;Refresh();});
        else Btn(host,"Attend",row.Current?"办理此项":v.Scene==null?"到下一项待办":"回到待答事项",x+w-181,h-67,181,45,
            ()=>{_full="";Forward();},Tone.Primary);
        if(_entry!=null)ReadPaper(v,_entry);
        if(_brief)ReadBrief(row,v);
    }

    private void FinishTransfer()
    {
        ShowPage(Place.Transfer);
        _page=CourtPages.Length-1;
    }

    private void Frozen()
    {
        var v=_play.Read(_archiveRole);
        var done=_retirement!;
        bool princess=_archiveRole==Role.Ilena;
        Txt(_root,$"{done.On:yyyy 年 M 月 d 日}  {WinterTransfer.Clock(done.Succession.Minute)}    /    同案推演",20,Gold,42,25,500,47,_ui.Bold);
        Txt(_root,"伊蕾娜继位    ·    奥斯温已退位",19,Paper,530,25,W-890,47);
        Btn(_root,"ExitTransfer","退出推演",W-186,25,142,44,()=>ReadRole(_archiveRole));
        Btn(_root,"LaterPost","迟到的消息",W-340,25,142,44,()=>{
            var life=new LaterYears(done.Succession,"本次交接",false,false,false,false,
                _archiveRole==Role.Oswin,_archiveRole==Role.Ilena);
            OpenNews(life);
        });
        float h=H-Upper,margin=Math.Clamp(W*.282f,341,440);
        var host=Sheet(_root,Deep).At(0,Upper,W,h);
        Art(host,"Court",0,0,margin,h);
        Shade(host,0,0,margin,h,new Color(Dark,.08f),new Color(Dark,.94f),true);
        Txt(host,princess?"继位前的行政树    /    只读":"交接日的发展树    /    只读",26,Paper,margin+41,15,W-margin-95,54,_ui.Serif);
        Line(host,margin+41,79,W-margin-91,Ochre);
        Txt(host,"同案对照，原卷保持不变。",15,Gold,40,h-84,margin-74,53);
        TreeDetails(host,v,[],margin+41,W-margin-91,h,princess?_play.NewReign(done.Succession)!.Earlier:done.Archive);
    }

    private void ReadBrief(PlanTile item, PlayerView v)
    {
        var shield=Sheet(_root,new Color(Dark,.83f)).Fill();
        float w=Math.Min(W-90,1030),h=Math.Min(H-92,530),cut=w*.345f;
        var host=Sheet(shield,Tint,Ochre,3).At((W-w)/2,(H-h)/2,w,h);
        string painting=item.Title switch{
            "选举权改革" or "设立监察机关"=>"Chamber",
            "来岁仓储" or "冬季干线" or "黄金年代" or "冬运接济" or "沿线储备" or "煤荒应急"=>"Elm",
            "两年清册" or "限期调卷" or "入户复核" or "补正与发放"=>"Street", _=>v.Artwork
        };
        Art(host,painting,1,1,cut-1,h-2);
        Shade(host,0,0,cut,h,new Color(Dark,0),new Color(Dark,.6f),true);
        string name=item.Title=="诺岚的未来"?"奥斯温陛下，诺岚的未来":item.Title;
        float x=cut+43,space=w-x-45;
        Txt(host,(v.Role==Role.Oswin?"国策":"政务")+"   /   卷边札记",16,Gold,x,39,space,31,_ui.Bold);
        Txt(host,name,31,Paper,x-2,80,space,58,_ui.Serif);
        Line(host,x,153,space,Ochre);
        Para(host,_book.Book.Briefs[item.Title],20,Paper,x,184,space,h-286,null,7);
        Btn(host,"CloseBrief","合上札记",w-201,h-81,155,45,Back,Tone.Plain);
    }
}
internal partial class CallArt : Control
{
    public Nolan.Core.Winter.Politics.CabinetSeat[]? Seats {get;set;}
    public override void _Draw()
    {
        int seat=0;
        foreach(int row in new[]{8,10,13,15})
        {
            float r=Size.Y*(.35f+.075f*(row-8));
            for(int i=0;i<row;i++)
            {
                var center=new Vector2(Size.X/2,Size.Y-5)+Vector2.Left.Rotated((float)(i+.47f)*Mathf.Pi/row)*r;
                var color=Seats==null?Rule:Seats[seat].Vote switch{"赞成"=>new Color("84c7ac"),"反对"=>Red,"弃权"=>Gold,_=>Soft};
                DrawCircle(center,5.6f,color);seat++;
            }
        }
    }
}
