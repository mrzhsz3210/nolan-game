using Godot;
using Nolan.Game.Interface;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.WinterTime;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private bool _foldedDraft,_draftPopup;
    private bool InExercise=>_screen==Place.Trials && _trial is "chancellor" or "mandate";
    private List<string> Rehearsal=>_trial switch
    {
        "mandate"=>_reform,"confidence"=>_confidence,"ministry"=>_ministry,_=>_chancellor
    };
    private void StoreTrial(int slot)
    {
        var type=_trial;var path=Rehearsal.ToArray();
        void Write()=>TryWrite(()=>{
            _saves.SaveExercise(type,slot,path);
            Warning($"已存演练档 {slot}。只在本专题读取。");
        });
        if(_saves.HasExercise(type,slot))Confirm($"覆盖本专题的演练档 {slot}？上一次的内容会留作备份。",Write);
        else Write();
    }
    private void RestoreTrial(int slot)
    {
        if(!_saves.HasExercise(_trial,slot))return;
        void Load(bool backup)
        {
            try
            {
                var path=_saves.LoadExercise(_trial,slot,backup);
                Rehearsal.Clear();Rehearsal.AddRange(path);_trail=0;_foldedDraft=false;_notice="";
                Refresh();
            }
            catch(Exception ex)when(BadFile(ex))
            {
                if(!backup && _saves.Has($"exercise-{_trial}-{slot}",true))
                    Confirm("这份演练档暂不可用。改读上一次的备份吗？",()=>Load(true));
                else Warning("演练档无法读回。原来的决定仍然保留。");
            }
        }
        Confirm($"读取演练档 {slot}？当前未保存的演练会被替换，冬赈正卷不受影响。",()=>Load(false));
    }
    private void TrialButtons(Control box,float width,float y)
    {
        float w=(width-57)/2;
        for(int i=0;i<2;i++)
        {
            int slot=i+1;
            Btn(box,"SaveTrial"+slot,"存档 "+slot,22,y+i*49,w,39,()=>StoreTrial(slot),Tone.Plain,15);
            Btn(box,"LoadTrial"+slot,"读取 "+slot,34+w,y+i*49,w,39,()=>RestoreTrial(slot),Tone.Plain,15,
                "仅会替换本专题的演练",_saves.HasExercise(_trial,slot));
        }
    }
    private void RecordStep(string action)
    {
        Rehearsal.Add(action);_trail=0;_foldedDraft=false;_notice="";Refresh();
    }
    private void DraftPage(Control host,float w,float h,ChancellorView view,ChancellorProgress state)
    {
        float left=w*.32f,x=left+31,width=w-x-34;
        Art(host,"Court",1,1,left-1,h-2);
        Shade(host,0,0,left,h,new Color(Dark,.39f),new Color(Dark,.94f),true);
        Txt(host,"奥斯温   /   设相国策",16,Gold,23,21,left-46,43,_ui.Bold);
        Txt(host,$"{state.WorkDays} / {state.TotalDays} 日",28,Paper,22,76,left-43,48,_ui.Serif);
        Mat(host,Rule).At(24,137,left-48,5);
        Mat(host,Gold).At(24,137,(left-48)*state.WorkDays/state.TotalDays,5);
        Txt(host,$"占用 {state.ActiveSlots} 槽   ·   已扣 {state.DailyCosts:0.00} 政治点",15,Paper,23,156,left-39,36);
        Txt(host,Stamp((int)state.Minute),15,Soft,23,195,left-39,34);
        Txt(host,"独立演练档",16,Gold,22,h-221,left-43,38,_ui.Bold);
        TrialButtons(host,left,h-174);
        Btn(host,"RestartDecree","另开一份演练",22,h-63,left-44,41,()=>{_foldedDraft=false;_chancellor.Clear();_notice="";Refresh();},Tone.Selected);
        Txt(host,"冬季复核令的署名人",24,Paper,x,17,width-143,52,_ui.Serif);
        Txt(host,state.Answered==4?"已定稿  ·  未生效":"草  稿",16,Gold,x+width-167,22,167,42,_ui.Bold,Align.Right);
        Line(host,x,78,width,Ochre);
        string[] subjects=["产生办法","行政职权","免职程序","继位安排"];
        float dy=Math.Min(75,(h-314)/4);
        for(int i=0;i<4;i++)
        {
            bool next=state.Question==i+1;
            float y=96+i*dy;
            if(next)Mat(host,new Color(Fern,.39f)).At(x-6,y,width+12,dy-5);
            Txt(host,Numerals[i],20,Gold,x+2,y,41,dy-5,_ui.Roman,Align.Center);
            Txt(host,subjects[i],16,Soft,x+55,y,115,dy-5);
            Txt(host,i<state.Answered?state.Clauses[i]:next?"待答":"尚未呈阅",18,i<state.Answered?Paper:next?Gold:Dull,
                x+181,y,width-194,dy-5,_ui.Bold);
        }
        Line(host,x,102+dy*4,width);
        Para(host,view.Detail,17,Soft,x,118+dy*4,width,h-210-dy*4,null,3);
        if(state.Question==0)
        {
            var choice=view.Choices.Single();
            Btn(host,"Decide_"+choice.Id,choice.Label+"   ›",x,h-72,width,46,()=>RecordStep(choice.Id),Tone.Primary,18);
            return;
        }
        Btn(host,"OpenDraft","回到待答事项   ›",x,h-72,width,46,()=>{_foldedDraft=false;Refresh();},Tone.Primary,18);
        if(_foldedDraft)return;
        var paper=_book.Book.Amendment[state.Question-1];
        var folio=Newspaper("amend/"+state.Question,paper.Date,Stamp((int)state.Minute),paper.Title,
            paper.Text,paper.Picture,"暂放案头","HideDraft",view.Choices.Length,
            $"第 {state.WorkDays} 日    ·    F5 存档一    /    F9 读取");
        _draftPopup=true;
        DraftChoices(folio,view.Choices,true);
    }
    private void DraftChoices(Folio f,ReformChoice[] choices,bool law=false)
    {
        float pitch=(f.H-f.Foot-30)/choices.Length,w=f.W-66;
        int i=0;
        foreach(var c in choices)
        {
            string effect=(_trial=="mandate" || law)?c.Id switch
            {
                "appoint"=>"人选由御前决定","elect"=>"当选须获议会支持","nominate"=>"两方都须同意",
                "limited"=>"保留御前主导","executive"=>"列明的重大事项需要副署","responsible"=>"内阁须维持议会信任",
                "direct"=>"无须议会同意","report"=>"不能省去交接","confirm"=>"议会可以拒绝",
                "both"=>"兼任的其他资格仍须另核","leave"=>"继位即卸任宰相，新君仍掌实权","interim"=>"期满交接只在尾声呈现",
                "finance"=>"委托核账，不承诺开工","cities"=>"听取三城意见，不替地方签字",_=>""
            }:"";
            var opt=Btn(f.Card,"Decide_"+c.Id,"",33,f.Foot+i*pitch,w,pitch-6,()=>RecordStep(c.Id));
            Mat(opt,Ochre).At(0,0,4,pitch-6);
            Txt(opt,Numerals[i++],18,Gold,10,0,43,pitch-6,_ui.Roman,Align.Center);
            Txt(opt,c.Label,18,Paper,56,0,w*.50f,pitch-6,_ui.Bold);
            Txt(opt,effect,16,Soft,w*.55f+13,0,w*.45f-34,pitch-6,null,Align.Right);
        }
    }
}
