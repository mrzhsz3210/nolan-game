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
    private void DistrictLeaf(Control panel,ElmRivalView view,ElmTown town,float w,float h)
    {
        var board=view.Board;
        var role=view.Viewer;
        panel.Put(new DistrictPie{Name="CouncilPie"}).At(14,10,139,139).Paint(town.Pie);
        Fitted(panel,town.Name,25,Gold,164,12,w-305,44,_ui.Serif);
        string lead=LeadWord(town.Lead);
        Txt(panel,"计入"+lead,15,DistrictColor(town.Lead),w-137,14,112,40,_ui.Bold,Align.Right);
        Fitted(panel,town.Interest,16,Lichen,165,59,w-188,30,_ui.Bold);
        if(town.Trend=="")Para(panel,town.Description,15,Paper,165,96,w-186,59);
        else
        {
            Fitted(panel,town.Description,15,Paper,165,90,w-185,29);
            Fitted(panel,"最近    /    "+town.Trend,15,Gold,165,120,w-185,29);
        }
        string[] tabs=["常驻决议","政治交涉","往来记录"];
        float dx=(w-32)/3;
        for(int i=0;i<tabs.Length;i++)
        {
            int page=i;
            Btn(panel,"DistrictTab"+i,tabs[i],17+dx*i,161,dx-4,38,()=>{
                _cityTab=page;_citySheet=0;Refresh();
            },i==_cityTab?Tone.Selected:Tone.Plain,16);
        }
        if(_cityTab==2)
        {
            var rows=LocalRows(view).ToArray();
            if(rows.Length==0)rows=["值房还没有收到本篇的第一份回电。"];
            int shown=Math.Max(3,(int)((h-275)/81)),pages=(rows.Length+shown-1)/shown;
            int sheet=Math.Clamp(_citySheet,0,pages-1);
            float pitch=(h-274)/shown;
            int k=0;
            foreach(var txt in rows.Skip(sheet*shown).Take(shown))
            {
                float top=215+k++*pitch;
                if(k%2==1)Mat(panel,new Color(Dark,.56f)).At(17,top,w-34,pitch-2);
                int size=ParagraphHeight(txt,15,w-59,2)<=pitch-8?15:14;
                var t=Para(panel,txt,size,k==1?Gold:Paper,25,top+4,w-51,pitch-6,null,2);
                t.MouseFilter=MouseFilterEnum.Stop;t.TooltipText=txt;
            }
            Txt(panel,"本篇收到的消息",15,Lichen,20,h-57,w-241,38);
            Nav(panel,w-210,h-56,192,sheet,pages,n=>{_citySheet=n;Refresh();},"LocalLog");
            return;
        }
        var choices=_cityTab==0?town.Moves:town.Talks;
        float section=211,space=h-section-15;
        if(_cityTab==1)
        {
            var obligation=board.Pledges.FirstOrDefault(p=>p.City==town.Name);
            string answer=obligation==null?town.Reply==""?"本城诉求书尚未答复。":town.Reply:
                obligation.Status=="pending"?$"同意联署。第 {obligation.Due} 日结束前送函，逾期记失约。":
                obligation.Status=="kept"?$"同意联署。复核函于第 {obligation.Completed} 日送达。":"联署照旧，复核函逾期未送，已失约。";
            Fitted(panel,answer,15,Gold,21,207,w-39,36,_ui.Bold);
            section=248;space=h-section-12;
        }
        float line=space/Math.Max(1,choices.Length);
        int pos=0;
        foreach(var option in choices)
        {
            float top=section+pos++*line;
            bool active=!PathNow.DueToday && option.Available && !view.Closed && view.Viewer==PathNow.Viewer &&
                view.Choices.Any(c=>c.Id==town.Name+":"+option.Id);
            string cost=option.Cooldown>0?$"等 {option.Cooldown} 日":option.Cost>0?$"耗 {option.Cost} 点":"不扣点";
            string meaning=PathNow.DueToday?"先回原案处理今日到期的白榆核对表。":option.Reason==""?option.Direction:option.Reason;
            float actionH=Math.Clamp(line*.46f,32,47);
            var button=Btn(panel,"District_"+option.Id,"",18,top,w-36,actionH,
                ()=>OrderIn(town,option,role),active?Tone.Selected:Tone.Plain,16,active?meaning:meaning+" "+option.Direction,active);
            Fitted(button,option.Label,16,active?Paper:Soft,14,0,w-162,actionH);
            Txt(button,cost,15,active?Gold:Soft,w-161,0,108,actionH,null,Align.Right);
            if(line-actionH>=52)
                Para(panel,meaning,15,active?Paper:Soft,24,top+actionH+4,w-50,line-actionH-6,null,1);
            else Fitted(panel,meaning,15,active?Paper:Soft,24,top+actionH+1,w-50,line-actionH-2);
        }
    }

    private static IEnumerable<string> LocalRows(ElmRivalView view)
    {
        foreach(var row in view.Board.Receipts.Reverse())
            yield return row.Text.StartsWith("第 ")?row.Text:$"第 {row.Day} 日  /  {row.City}    "+row.Text;
        foreach(string text in view.History.Reverse())yield return text;
    }
    private void OrderIn(ElmTown town,ElmMove choice,Role actor)
    {
        int before=PathNow.CityTable().Board.Receipts.Length;
        ulong seed=choice.Id is "ask" or "offer"?_check?2UL:(ulong)Random.Shared.NextInt64():0;
        DistrictChange(()=>_papers.PoliticalDecision(town.Name+":"+choice.Id,seed));
        var now=PathNow.CityTable().Board;
        if(now.Receipts.Length<=before)return;
        var page=now.Receipts.Last();
        string text=page.Text;
        if(choice.Id=="draw" && now.Receipts.Count(p=>p.Id=="draw")==1)_cityStory="town-draw";
        if(town.Name=="白榆" && now.Receipts.Count(p=>p.Id==choice.Id && p.City==town.Name)==1)
        {
            if(choice.Id=="envoy" && actor==Role.Oswin)_cityStory="town-envoy";
            if(choice.Id=="local" && actor==Role.Ilena)_cityStory="town-local";
        }
        if(choice.Id is "ask" or "offer" && page.Agreed.HasValue &&
           now.Receipts.Count(p=>p.Agreed==page.Agreed)==1)
            _cityStory=page.Agreed.Value?"town-yes":"town-no";
        if(_cityStory=="")
        {
            string shortText=choice.Id=="pledge"?$"{town.Name}已允联署。第 {now.Day+7} 日结束前须送达复核函。":
                choice.Id=="keep"?town.Name+"已收讫。":text.Length>41?town.Name+"已回函，详见往来记录。":text;
            Warning(shortText);
        }
    }

    private void ReadMail(int today)
    {
        var p=_book.Book.Proceedings[_cityStory];
        var f=Newspaper("civic/"+_cityStory+today,p.Source,DateOfVisit(today),p.Title,p.Text,p.Picture,
            "回到案头","HideLetter",1,"二十城    /    见闻");
        Btn(f.Card,"MailNext",p.Reply,33,f.Foot,f.W-66,f.H-f.Foot-35,Back,Tone.Selected,18);
    }

    private void FootOfMap(HearingPath run,ElmRivalView view,bool agree)
    {
        var b=view.Board;
        bool changing=run.ReplayingCities;
        float y=H-64;
        string title=agree && view.Stage=="terms"?"御前    /    拟约":view.Viewer==Role.Oswin?"御前":"公主";
        Fitted(_root,$"{title}    /    地方政治点 {b.Points}    ·    对手{Strategies[run.Conditions.Style]}",17,Gold,36,y-7,422,34,_ui.Bold);
        string key=changing?"重新走到撤令日。御前的原令、到访和支出只入卷一次。":
            b.Active?"两令相抵。已从御前预留二十点，日常政务照办。":
            "只列本篇收到的信件。地方约定仍须履行。";
        Fitted(_root,key,14,Soft,36,y+24,539,30);
        if(!agree)
        {
            var notices=b.Receipts;
            var due=b.Pledges.FirstOrDefault(p=>p.Status=="pending");
            string note=due!=null?$"{due.City}    /    第 {due.Due} 日结束前须送函":
                notices.Length>0?$"{notices[^1].City}    /    已收回函，见往来记录":"正式声明另见各城回函";
            if(changing)
            {
                int stop=run.FinalDay;
                int day=b.Day;
                if(day<stop)
                {
                    Btn(_root,"NextVisitDay","次日",W-597,y,113,45,()=>TravelDay(day+1));
                    Btn(_root,"NextVisitWeek","七日后",W-474,y,119,45,()=>TravelDay(Math.Min(stop,day+7)));
                    Btn(_root,"ToWithdrawal","至撤令日",W-344,y,140,45,()=>TravelDay(stop),Tone.Selected,16);
                }
                else Btn(_root,"CloseWindow","取回交接条件    ›",W-432,y,220,45,()=>TravelDay(day,true),Tone.Primary,17);
                Btn(_root,"PauseOpinion","回卷架",W-189,y,154,45,Back);
                return;
            }
            if(view.Closed)Btn(_root,"ReadTerms","查交接条件",W-569,y,148,45,()=>{_showAgreement=true;Refresh();},Tone.Selected);
            else
            {
                Fitted(_root,note,15,Lichen,461,y-6,W-968,37,_ui.Bold);
                Fitted(_root,"日期随政务推进。请回原案办理下一项。",14,Soft,582,y+23,W-1025,29);
            }
            Nav(_root,W-409,y+3,190,_caseCity,20,i=>{_caseCity=i;_cityCamera.Reset();_citySheet=0;Refresh();},"DistrictCity");
            Btn(_root,"CabinetAgain","回到原案   ›",W-199,y,164,45,Back,Tone.Primary,17);
            return;
        }
        if(!view.Closed)
        {
            if(!view.NeedsReview)Btn(_root,"TermsLetter","读来信    ›",W-387,y,172,45,()=>{
                _cityStory=changing?"town-reply":"town-post";Refresh();
            },Tone.Selected,16);
            Btn(_root,"PauseAgreement","回卷架",W-202,y,167,45,Back);
        }
        else
        {
            Btn(_root,"PriorBoard","看各城",W-413,y,160,45,()=>{_showAgreement=false;Refresh();});
            Btn(_root,"AfterAgreement","回到原案   ›",W-238,y,201,45,Back,Tone.Primary,17);
        }
    }
}
