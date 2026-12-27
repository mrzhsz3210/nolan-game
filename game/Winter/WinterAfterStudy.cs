using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align=Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private bool _inquiry,_voteStory;
    private readonly List<string> _auditSteps=[];
    private InquiryOffice _caseAuthority=InquiryOffice.Special;
    private SupportingFiles _receipts;
    private int _urban=4,_hypothesis,_wageSample;
    private string _election="official";
    private void OpenStudy(bool vote)
    {
        _inquiry=vote;_voteStory=false;
        _caseAuthority=InquiryOffice.Special;_receipts=SupportingFiles.Recorded;
        _auditSteps.Clear();_urban=4;_hypothesis=_wageSample=0;_election="official";
        ShowPage(Place.AfterStudy);
    }
    private void WinterAfterStudy()
    {
        Art(_root,_inquiry?"Cabinet":"Elm",0,0,W,H);
        Mat(_root,new Color(Dark,.91f)).Fill();
        Txt(_root,"冬赈复盘    /    "+(_inquiry?"核查那一票":"年终民情"),27,Cream,41,19,500,62,_ui.Serif);
        Txt(_root,"本卷材料    ·    另作试算",16,Lichen,W-743,32,298,38);
        Btn(_root,"ChangeStudy",_inquiry?"年终民情":"核查那一票",W-362,28,155,43,()=>{_inquiry=!_inquiry;Refresh();});
        Btn(_root,"StudyBack","返回账簿",W-192,28,151,43,Back,Tone.Selected,16);
        Line(_root,42,96,W-84,Ochre);
        if(_inquiry)AuditFiles();else CivicReading();
    }
    private void CivicReading()
    {
        var model=_play.Sentiment(_election,_hypothesis==1?800:_hypothesis==2?1000:null,
            _wageSample==1?20:_wageSample==2?0:null)!;
        var town=model.Towns[_urban];
        var view=town.Support!;
        float left=42,span=W-84,split=Math.Min(912,span*.542f),y=196,h=H-y-54;
        float s=span/3;
        void Select(int j,string title,string key,int active,string[] names,Action<int> press)
        {
            float x=left+j*s,unit=(s-120)/names.Length;
            Txt(_root,title,16,Gold,x,126,103,39,_ui.Bold);
            for(int i=0;i<names.Length;i++)
            {
                int id=i;
                Btn(_root,key+i,names[i],x+107+i*unit,126,unit-5,39,()=>{press(id);Refresh();},active==i?Tone.Selected:Tone.Plain,15);
            }
        }
        Select(0,"实领户数","Given",_hypothesis,["本卷","800","1,000"],n=>_hypothesis=n);
        Select(1,"工钱不足","Short",_wageSample,["本卷","20 户","0 户"],n=>_wageSample=n);
        Select(2,"换届试算","SamplePoll",_election=="official"?0:1,["原资格","扩大资格"],n=>_election=n==0?"official":"expanded");
        var table=Sheet(_root,Deep,Rule,2).At(left,y,split,h);
        Txt(table,town.Name+"    /    施政评价",22,Paper,24,15,split-235,44,_ui.Serif);
        Nav(table,split-208,19,185,_urban,20,i=>{_urban=i;Refresh();},"SurveyLocal");
        float row=Math.Min((h-125)/10,62);
        void Column(int i,string family,string count,string rate,decimal support)
        {
            float top=i<0?67:107+i*row;
            float height=i<0?33:row;
            if(i>=0 && i%2==0)Mat(table,new Color(Dark,.66f)).At(18,top,split-36,row-1);
            var color=i<0?Gold:Paper;
            var face=i<0?_ui.Bold:_ui.Body;
            Txt(table,family,15,color,30,top,182,height,face);
            Txt(table,count,15,color,206,top,110,height,face,Align.Right);
            if(i>=0)
            {
                float bar=split-462;
                Mat(table,Dim).At(344,top+height/2-4,bar,8);
                Mat(table,Lichen).At(344,top+height/2-4,bar*(float)support/100,8);
            }
            Txt(table,rate,15,color,split-145,top,112,height,face,Align.Right);
        }
        Column(-1,"家庭主要生计","常住人口","支持率",0);
        int j=0;
        foreach(var group in view.Groups)Column(j++,group.Name,group.Population.ToString("N0"),$"{group.Percent:0.00}%",group.Percent);
        float w=span-split-21;
        var paper=Sheet(_root,new Color(Dark,.9f),Ochre,2).At(left+split+21,y,w,h);
        Txt(paper,_hypothesis==0&&_wageSample==0?"按年终收讫簿与工场账试算":"改动白榆的两份样本后",18,Gold,23,12,w-48,38,_ui.Bold);
        string received=model.Received?.ToString("N0")??"未核",shortfall=model.Needy?.ToString()??"未计";
        Fitted(paper,$"白榆    /    实领 {received} 户，工场百户中赊购前工钱不足 {shortfall} 户",15,Soft,24,57,w-50,36);
        StatRow(paper,24,112,w-48,("本城支持",$"{view.Percent:0.00}%"),("全国支持",$"{view.NationalPercent:0.0000}%"),("本城忠诚",town.Loyalty.ToString()!));
        Fitted(paper,town.District+"    /    原市议席和试算后的份额",16,Lichen,24,200,w-46,34,_ui.Bold);
        var changes=town.Council.Zip(town.After,(a,b)=>(a,b)).OrderByDescending(z=>Math.Abs(z.a.Percent-z.b.Percent)).Take(3);
        int line=0;
        foreach(var (before,after) in changes)
        {
            Txt(paper,before.Name,16,Paper,24,241+32*line,w*.51f,29);
            Txt(paper,$"{before.Percent:0.#}%    ›    {after.Percent:0.#}%",16,Paper,w*.52f,241+32*line,w*.48f-25,29,null,Align.Right);
            line++;
        }
        Line(paper,24,349,w-48);
        Para(paper,"按各组人口加权。地方忠诚、思想与施政评价分别记录。只列试选变动较大的三组，现任议员与原始账目保持原样。",15,Soft,24,369,w-48,h-376);
        Txt(_root,"1029 年元旦另算    /    分组、反应和换届结果供试验，左右翻页查二十城。",15,Soft,44,H-43,W-85,33);
    }

    private void AuditFiles()
    {
        string[] captions=["只用原卷","另有回单","只留约定","两件俱存","回单缺失"];
        string[] powers=["决裂以前","专查获准","限普通卷","此前失权"];
        string[] examples=[
            "沿用本卷议案。这里没有新证据，旧约、凭单的下落和履行均须查验。",
            "假设承运单已派给该商户，支付回单仍存，另无约定原件。",
            "假设没有发单。如当时确有私约，其原件存留。",
            "假设确有发单和付款，且保存了回单。如当时确有私约，其原件也在。",
            "假设订单已经发出，但回单遗失。如当时确有私约，只余约定原件。"];
        var view=_play.ReviewFreight(_receipts,_caseAuthority,_auditSteps.ToArray())!;
        float span=W-84,split=Math.Clamp(span*.47f,524,750),wide=span-split-22,h=H-208,y=124;
        var source=Sheet(_root,Deep,Rule,2).At(42,y,split,h);
        var action=Sheet(_root,new Color(Dark,.93f),Ochre,2).At(64+split,y,wide,h);
        bool editable=_auditSteps.Count==0;
        Txt(source,"当年的凭据",21,Gold,24,17,200,38,_ui.Serif);
        Fitted(source,editable?"另作假定    ·    不向原卷添证":"本次条件已定",15,Soft,split-239,21,218,33);
        float step=(split-41)/5;
        for(int n=0;n<5;n++)
        {
            var value=(SupportingFiles)n;
            Btn(source,"Exhibit"+n,captions[n],23+n*step,66,step-6,41,()=>{_receipts=value;Refresh();},
                _receipts==value?Tone.Selected:Tone.Plain,14,examples[n],editable || value==_receipts);
        }
        Para(source,examples[(int)_receipts],16,Paper,24,121,split-48,73);
        Line(source,24,202,split-48);
        Txt(source,"复核时的职权",20,Gold,24,211,split-30,42,_ui.Serif);
        step=(split-41)/4;
        for(int n=0;n<4;n++)
        {
            var level=(InquiryOffice)n;
            Btn(source,"Permit"+n,powers[n],23+n*step,261,step-6,42,()=>{_caseAuthority=level;Refresh();},
                _caseAuthority==level?Tone.Selected:Tone.Plain,15,"假设中的当时职权",editable || _caseAuthority==level);
        }
        Fitted(source,$"核查经过    /    {view.Minutes/60} 小时        余 {view.Points:0.##} 点        "+
            (view.Working?"主持席在办":view.OriginalsHeld?"原件在手":"手边没有原件"),16,Lichen,24,316,split-44,39,_ui.Bold);
        string papers=string.Join("    /    ",view.Papers);
        Para(source,papers==""?"尚未取得对应凭证。":papers,16,Paper,24,366,split-48,76);
        Btn(source,"NewInquiry","重新试算",23,h-62,151,41,()=>{_auditSteps.Clear();Refresh();},Tone.Plain,16);
        if(view.Closed)
            Btn(source,"AuditStory","重读复核笔记    ›",split-232,h-62,208,41,()=>{_voteStory=true;Refresh();},Tone.Selected,16);
        Fitted(action,"伊蕾娜    /    "+view.Title,23,Gold,25,17,wide-47,53,_ui.Serif);
        Line(action,26,83,wide-52,Ochre);
        Para(action,view.Detail,18,Paper,27,105,wide-55,149,null,5);
        float position=h-24-view.Choices.Length*54;
        int k=0;
        foreach(var choice in view.Choices)
        {
            Btn(action,"Inquiry_"+choice.Id,choice.Label,27,position+k*54,wide-54,46,()=>{
                _auditSteps.Add(choice.Id);
                var stepNow=_play.ReviewFreight(_receipts,_caseAuthority,_auditSteps.ToArray())!;
                _voteStory=stepNow.Closed;
                Refresh();
            },choice.Id=="withdraw"?Tone.Plain:choice.Id=="refer"?Tone.Primary:Tone.Selected,16);
            k++;
        }
        if(view.Closed)
        {
            Line(action,26,266,wide-52);
            Para(action,string.Join("   /   ",view.History),16,Soft,27,291,wide-52,128);
            Btn(action,"BackToAccounts","回到账簿",27,h-75,wide-54,48,Back,Tone.Primary,18);
        }
        Fitted(_root,"只沿用封卷时对费尔德的答复。其余条件为独立试算，核查不改原来的表决、交涉和实领。",16,Soft,43,H-72,W-90,49);
        if(!_voteStory)return;
        string key=_auditSteps.Contains("withdraw") && (view.AgreementKnown||view.PayeeKnown)?"price-lost":
            view.Proven?"price-both":
            view.PayeeKnown?"price-alone":view.AgreementKnown?"price-note":"price-empty";
        if(_caseAuthority==InquiryOffice.Withdrawn || !view.AgreementKnown && !view.PayeeKnown && !_auditSteps.Contains("receipt") && !_auditSteps.Contains("trace"))
            key="price-closed";
        var p=_book.Book.Proceedings[key];
        var f=Newspaper("after-the-ballot/"+key,p.Source,"另案试演    /    核查以后",
            p.Title,p.Text,p.Picture,"回到记录","FoldAudit",1,view.Title);
        Btn(f.Card,"FileAudit",p.Reply,33,f.Foot,f.W-66,f.H-f.Foot-36,Back,Tone.Selected,18);
    }
}
