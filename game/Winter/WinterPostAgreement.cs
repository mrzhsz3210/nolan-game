using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Office;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align=Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private void DispatchBook(Control left,ElmRivalView view,float w,float h)
    {
        Fitted(left,view.MustRestoreOriginal?"御前原卷，或从调令前分卷":view.NeedsReview?"沿用原件，或由本人重答":"此次交接所据文书",22,Gold,24,79,w-233,47,_ui.Serif);
        var lines=(view.NeedsReview?view.Review.Reverse().ToArray():Array.Empty<string>())
            .Concat(view.Papers.Reverse())
            .Concat(view.Board.Pledges.Select(p=>p.City+"    /    "+p.Text+
                (p.Status=="pending"?$"　限第 {p.Due} 日。":p.Status=="kept"?"　已送达。":"　已逾期。")))
            .Concat(view.Substitutions)
            .Concat(view.History.Reverse()).Distinct().ToArray();
        if(view.NeedsReview)Array.Reverse(lines,0,view.Review.Length);
        if(lines.Length==0)lines=["没有其他列入交接条件的来文。"];
        int perPage=Math.Clamp((int)((h-198)/64),5,9),pages=(lines.Length+perPage-1)/perPage;
        int page=Math.Clamp(_citySheet,0,pages-1);
        Nav(left,w-204,84,186,page,pages,t=>{_citySheet=t;Refresh();},"Clause");
        float gap=(h-200)/perPage;
        int i=0;
        foreach(var line in lines.Skip(page*perPage).Take(perPage))
        {
            float y=139+i++*gap;
            if(i%2!=0)Mat(left,new Color(Deep,.93f)).At(18,y,w-36,gap-4);
            int size=17;
            while(size>14 && ParagraphHeight(line,size,w-62,3)>gap-10)size--;
            var txt=Para(left,line,size,i==1?Gold:Paper,31,y+8,w-62,gap-9,null,3);
            txt.MouseFilter=MouseFilterEnum.Stop;txt.TooltipText=line;
        }
        Fitted(left,"市议会的回函、中央表决和两令送达各有自己的原件。",15,Soft,22,h-49,w-48,34);
    }

    private void ProposalSheet(Control host,ElmRivalView view,float w,float h)
    {
        string who=view.Viewer==Role.Oswin?"御前送出":"伊蕾娜答复";
        Fitted(host,view.MustRestoreOriginal?"调令复核    /    地方人手":view.NeedsReview?"改约以前    /    两份签名":view.Closed?"两篇共用    /    邮运核账":who+"    /    邮运核账",16,
            Lichen,23,18,w-46,37,_ui.Bold);
        Fitted(host,view.Title,28,Paper,22,64,w-43,53,_ui.Serif);
        Line(host,24,130,w-48,Ochre);
        Para(host,view.Detail,18,Paper,24,150,w-49,143,null,6);
        if(view.Closed)
        {
            string result=view.Forked&&view.ForkDay<view.Board.Day?$"从第 {view.ForkDay} 日调令失去前提时另开一卷。":
                view.Forked?$"从第 {view.ForkDay} 日签字前另开一卷。":"同一卷内继续。";
            if(PathNow.NeedsOwnSignature)result+="原先退位的必要条件已变。需由奥斯温本人补办。";
            else if(view.Compatible && view.Viewer==Role.Ilena)result+="相容的本人经历保留。";
            Para(host,result,17,Lichen,24,309,w-52,99);
            string mail=view.Signed?"town-both":view.Forked?"town-break":"town-post";
            Btn(host,"ReadSettlement",view.Signed?"读一读新约以后的回函    ›":view.Forked?"未签的约稿    ›":"御前旧信    ›",
                25,h-88,w-50,54,()=>{_cityStory=mail;Refresh();},Tone.Selected,17);
            return;
        }
        var final=view.Choices.Where(c=>!c.Id.Contains(':')).ToArray();
        var rush=view.Choices.FirstOrDefault(c=>c.Id.EndsWith(":keep",StringComparison.Ordinal));
        float pitch=53;
        float bottom=h-21-pitch*final.Length;
        if(rush!=null)Btn(host,"Courier",rush.Label,24,bottom-50,w-48,41,
            ()=>DistrictChange(()=>_papers.PoliticalDecision(rush.Id)),Tone.Plain,16,
            "签字前也可另交。封卷时信差继续递送其余仍有效的复核函。");
        else if(!view.NeedsReview)Fitted(host,"签约只用政治点。另列承诺仍须照原文履行。",15,Lichen,25,bottom-48,w-52,37);
        int k=0;
        foreach(var c in final)
        {
            Btn(host,"Bid_"+c.Id,c.Label,24,bottom+pitch*k++,w-48,pitch-6,()=>{
                DistrictChange(()=>_papers.PoliticalDecision(c.Id));
                _showAgreement=PathNow.CityTable().Closed;
                if(_showAgreement)_citySheet=0;
            },c.Id=="branch"?Tone.Warning:c.Id is "refuse" or "ask"?Tone.Plain:Tone.Selected,17);
        }
    }
}
