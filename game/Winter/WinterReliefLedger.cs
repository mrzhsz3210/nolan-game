using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Core.Winter.WinterTime;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private Place _aidOrigin,_streetOrigin;
    private ReliefReview? _morning;
    private bool _morningOther;
    private void OpenMorning()
    {
        _streetOrigin=_screen;
        _morningOther=false;
        _morning=_screen is Place.AidReview or Place.Samples?_ownLedger:_play.ReviewAid();
        if(_morning!=null)ShowPage(Place.StreetEnding);
    }
    private void NewYearMorning()
    {
        var paper=_morningOther?_otherLedger!:_morning!;
        var p=paper.Street;
        bool compare=_streetOrigin is Place.AidReview or Place.Samples && _otherLedger!=null;
        Setting(p.Picture);
        var f=Newspaper("postscript/"+paper.World+"/"+paper.EndingId,"场外    /    白榆市内","1029 年 1 月 1 日    早晨",
            p.Title,p.Text,p.Picture,_streetOrigin is Place.AidReview or Place.Samples?"返回账簿":"回到封卷","CloseMorning",1,
            (_morningOther?"对照":"本卷")+"    /    实领 "+paper.Days[^1].Delivered.ToString("#,##0")+" 户");
        Btn(f.Card,"Fold",p.Reply,33,f.Foot,f.W-66-(compare?218:0),45,Back,Tone.Selected,18);
        if(compare)
            Btn(f.Card,"OtherMorning",_morningOther?"看本卷的元旦":"看对照卷的元旦",f.W-239,f.Foot,206,45,()=>{
                _morningOther=!_morningOther;Refresh();
            });
    }
    private ReliefReview _ownLedger=null!;
    private readonly List<WinterSession> _otherHistories=[];
    private ReliefReview? _otherLedger;
    private int _dayOfReview,_otherHistory;
    private void OpenAidReview()
    {
        if(_play.ReviewAid() is not {} review)return;
        _aidOrigin=_screen;_ownLedger=review;
        _otherHistories.Clear();_otherLedger=null;
        _dayOfReview=review.Days.Length-1;_otherHistory=0;
        var ids=new HashSet<string>{review.World};
        bool skipped=false;
        try
        {
            foreach(var slot in _saves.List("history-"))
            {
                if(!slot.Valid){skipped=true;continue;}
                try
                {
                    var alternative=_saves.Load(slot.Key);
                    var data=alternative.Capture();
                    if(alternative.Active!=null || !alternative.IsDone(Role.Ilena) || !ids.Add(data.Id))continue;
                    if(data.Id==_play.Capture().Parent)_otherHistories.Insert(0,alternative);
                    else _otherHistories.Add(alternative);
                }
                catch(Exception ex)when(BadFile(ex)){skipped=true;}
            }
        }
        catch(Exception ex)when(BadFile(ex)){skipped=true;}
        ShowPage(Place.AidReview);
        if(_otherHistories.Count>0)SelectLedger(0);
        if(skipped)Warning("有历史节点暂时无法读取，已略过。");
    }
    private void SelectLedger(int index)
    {
        _otherHistory=(index+_otherHistories.Count)%_otherHistories.Count;
        _otherLedger=_otherHistories[_otherHistory].ReviewAid();
        Refresh();
    }
    private void TurnLedger(int day)
    {
        _dayOfReview=Math.Clamp(day,0,_ownLedger.Days.Length-1);
        Refresh();
    }
    private void ReviewTable(bool lab=false)
    {
        var own=_ownLedger;int day=_dayOfReview;
        var a=own.Days[day];
        int count=_otherHistories.Count;
        float width=W-88,half=(width-21)/2;
        Art(_root,"Elm",0,0,W,H);
        Mat(_root,new Color(Dark,.93f)).Fill();
        if(lab)SamplesTop();
        else
        {
            Txt(_root,"冬赈复盘",31,Paper,44,19,205,49,_ui.Serif);
            Fitted(_root,"每格一户，原册八百户另计。金色为刚过去一日的新增签收。",16,Soft,225,26,W-753,40);
            Btn(_root,"PublicOpinion","年终民情",W-493,23,143,42,()=>OpenStudy(false),Tone.Selected);
            Btn(_root,"Payee","核查那一票",W-336,23,146,42,()=>OpenStudy(true),Tone.Plain);
            Btn(_root,"Back","合上账簿",W-176,23,132,42,Back);
        }
        Line(_root,44,80,width,Ochre);
        Btn(_root,"DayEarlier","‹",44,100,50,40,()=>TurnLedger(day-1),Tone.Plain,23,"上一个零时",day>0);
        Btn(_root,"DayLater","›",W-94,100,50,40,()=>TurnLedger(day+1),Tone.Plain,23,"下一个零时",day<own.Days.Length-1);
        int[] dates=[0,10,17,24,25,26,27,28,29,30,31];
        float pitch=(width-118)/dates.Length;
        for(int i=0;i<dates.Length;i++)
        {
            int d=dates[i];var moment=Date(own.Days[d].Minute);
            Btn(_root,"AidDay"+d,moment.ToString("MM.dd"),106+i*pitch,100,pitch-6,40,
                ()=>TurnLedger(d),day==d?Tone.Selected:Tone.Plain,16);
        }
        Txt(_root,$"{Date(a.Minute):yyyy 年 M 月 d 日}    零时",19,Gold,44,149,half,42,_ui.Bold);
        Btn(_root,"Morning","元旦的白榆   /   读短篇    ›",330,152,254,36,OpenMorning,Tone.Selected,16,
            "回看年终结算之后，街坊们遇见的事。不同的收讫簿会留下不同的故事。");
        if(_otherLedger is {} b)
        {
            int diff=a.Delivered-b.Days[day].Delivered;
            string label=diff==0?"两册实领户数相同":$"本卷较对照{(diff>0?"多":"少")}发 {Math.Abs(diff)} 户";
            Txt(_root,label,17,diff<0?Rose:Lichen,65+half,149,half-257,42,_ui.Bold);
            float x=W-264;
            if(lab)
                Btn(_root,"SwapTrial","左右交换",x+24,153,196,35,SwapSamples,Tone.Selected,16);
            else
            {
                Btn(_root,"OlderCase","‹",x,153,45,35,()=>SelectLedger(_otherHistory-1),Tone.Plain,21,"上一份历史",count>1);
                Txt(_root,$"对照   {_otherHistory+1} / {count}",15,Paper,x+45,149,130,42,null,Align.Center);
                Btn(_root,"NextCase","›",x+175,153,45,35,()=>SelectLedger(_otherHistory+1),Tone.Plain,21,"下一份历史",count>1);
            }
        }
        float h=H-293;
        ShowLedger(own,44,half,h,true);
        if(_otherLedger!=null)ShowLedger(_otherLedger,65+half,half,h,false);
        else
        {
            var box=Sheet(_root,Deep,Rule,2).At(65+half,200,half,h);
            Art(box,"Cabinet",1,1,half-2,h-2);
            Shade(box,0,0,half,h,new Color(Dark,.25f),new Color(Dark,.99f),true);
            Txt(box,"还缺一本收讫簿",28,Cream,28,h-198,half-56,51,_ui.Serif);
            Para(box,"从下方建议的节点另开历史，办完伊蕾娜这一篇，再翻到这里。两份封卷会并排摊开，可以逐日核对。",17,Paper,29,h-128,half-59,111);
        }
        if(lab){SamplesFoot();return;}
        string scene=_book[own.ReturnTo].Title;
        Txt(_root,$"重玩建议    /    {_book.Person(own.Person).Name}    ·    {scene}",17,Gold,45,H-80,width-532,56,_ui.Bold);
        string additional=_play.AdditionalMaterial();
        if(additional=="")Txt(_root,"左右键逐日翻阅，重玩会另开历史。",15,Soft,W-575,H-80,310,56);
        else Btn(_root,"Supplement","带上后来补交的"+additional+"    ›",W-591,H-78,309,51,()=>{
            OpenFork(Role.Ilena);
            _node=1+_play.Bookmarks(Role.Ilena).ToList().FindIndex(x=>x.Key=="response");
            _forkNote="补交"+additional+"，重看十二月二十五日。";
        },Tone.Selected,16,"另开一份历史，从补登记当日亲自处理，不改变原卷或保证改判。");
        Btn(_root,"AidFork","查看重玩节点    ›",W-263,H-78,219,51,()=>{
            OpenFork(own.Person);
            _node=1+_play.Bookmarks(own.Person).ToList().FindIndex(x=>x.Key==own.ReturnTo);
        },Tone.Primary,18);
    }

    private void ShowLedger(ReliefReview data,float x,float w,float h,bool own)
    {
        var d=data.Days[_dayOfReview];
        var panel=Sheet(_root,Deep,own?Ochre:Rule,2).At(x,200,w,h);
        string head=(own?"本卷":"对照")+"   /   "+new[]{"甲","乙","丙"}[data.Group]+"组   ·   "+data.Name;
        Fitted(panel,head,18,Gold,23,9,w-46,33,min:13);
        Txt(panel,data.Route,15,Soft,23,42,w-46,30);
        Txt(panel,$"实领 {d.Delivered:#,##0} 户",26,Paper,22,76,210,42,_ui.Serif);
        Txt(panel,$"新领 {d.Today} 户    /    {d.Status}",16,Lichen,224,78,w-247,40,null,Align.Right);
        float gridHeight=Math.Min(h-366,108);
        panel.Put(new ReceiptGrid{Counted=d.Extra,Added=d.Today,MouseFilter=MouseFilterEnum.Ignore}).At(24,127,w-46,gridHeight);
        float y=134+gridHeight;
        Txt(panel,$"在册 {d.Listed:#,##0} 户   ·   临时食宿 {d.Lodging} 户   ·   "+(d.Cargo?"物资已到":"物资未到")+"   ·   "+(d.Verified?"已核明":"待复核"),15,Soft,23,y,w-46,30);
        Line(panel,23,y+35,w-46);
        float cell=(w-45)/4;
        string[] desc=["签准","转入市库","补发","市库留款"];
        decimal[] numbers=[d.Grant,d.AtCity,d.Distributed,d.Remainder];
        for(int i=0;i<4;i++)
        {
            Txt(panel,desc[i],14,Soft,23+i*cell,y+43,cell-5,27);
            Txt(panel,numbers[i].ToString("#,##0.##"),19,Gold,23+i*cell,y+69,cell-5,32,_ui.Bold);
        }
        Line(panel,23,y+109,w-46);
        string note=d.Minute==At(10101)?data.Conclusion:d.Minute<=At(1225)?
            "补发须等清册更正、款项转到市库、实物入城。十二月二十五日才能着手，过一整天才计入签收。":
            $"补发已签收 {d.Extra} 户，还差 {200-d.Extra} 户。"+(d.Owed>0?$"中央尚欠 {d.Owed:#,##0.##} 洛朗。":"每户须足额领取十洛朗。");
        string book=d.Minute==At(10101)?data.Account:
            $"截至当日，市库收到 {d.AtCity:#,##0.##}，实发 {d.Distributed:#,##0.##}，留款 {d.Remainder:#,##0.##} 洛朗。";
        Para(panel,note,17,Paper,23,y+119,w-49,56,null,3);
        Para(panel,book,15,Lichen,23,y+174,w-49,49,null,2);
    }

    private partial class ReceiptGrid : Control
    {
        internal int Counted,Added;
        public override void _Draw()
        {
            float w=Size.X/40,h=Size.Y/5;
            for(int i=0;i<200;i++)
            {
                Color color=i>=Counted?new Color("384e58"):i>=Counted-Added?Gold:new Color("72b19b");
                DrawRect(new Rect2(i%40*w,i/40*h,w-2,h-2),color);
            }
        }
    }
}
