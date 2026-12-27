using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Politics;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align=Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private void CaseRoom()
    {
        var run=PathNow;
        if(!run.InHearing){AfterHearing(run);return;}
        var personal=run.Hearing();
        var hall=run.Hearing(true);
        var who=_book.Person(run.Viewer);
        Art(_root,run.OnFloor?"Chamber":run.Viewer==Role.Oswin?"Court":who.Painting,0,0,W,H);
        Shade(_root,0,0,W,H,new Color(Dark,.87f),new Color(Dark,.45f));
        CaseHeading(personal.When.ToString("MM 月 dd 日   HH:mm"),run.OnFloor?"中央议会    /    铎林听证":
            run.Phase==3?"休会    /    各处来报":run.Phase==0?"会前    /    家属委任":"散会    /    正式送达");
        float x=43,y=113,h=H-229,w=W-86,mid=w*.591f;
        var pane=Sheet(_root,new Color(Dark,.9f),Ochre,3).At(x+mid+22,y,w-mid-22,h);
        if(run.OnFloor)
        {
            BenchRoom(hall,x,y,mid,h);
            MeetingNotes(pane,personal,hall,w-mid-22,h);
        }
        else
        {
            float size=w-mid-22;
            if(!personal.Daily && run.Viewer<Role.Celestin)
            {
                var map=Sheet(_root,Dark,Rule,2).At(x,y,mid,h);
                _atlas=map.Put(new Atlas{Name="RecessAtlas"}).At(0,0,mid,h);
                _atlas.Setup(_cityCamera,_ui,CaseCities(),_caseCity,i=>{_caseCity=i;Refresh();});
            }
            else
            {
                Art(_root,who.Painting,x,y,mid,h);
                Shade(_root,x,y,mid,h,new Color(Dark,.04f),new Color(Dark,.88f),true);
                Txt(_root,who.Name+"    /    "+(personal.Daily?"按日安排":"周回合"),21,Cream,x+30,y+h-78,mid-65,45,_ui.Serif);
            }
            Txt(pane,who.Full,23,Gold,23,22,size-48,42,_ui.Serif);
            Txt(pane,personal.Daily?"听证期间    /    按日安排":run.Viewer>=Role.Celestin?"地点日程    /    周回合":"政务与通信",16,Lichen,24,76,size-48,32);
            Line(pane,24,126,size-48);
            string detail=personal.Phase switch {
                0=>"查访、市府递件、出席和具名陈情均有各自委任。家属另行决定哪些材料可见报。",
                3 when personal.KnowsPrivate=>"今日休会。兄妹单独核对交卷清单，未经宣读的谈话不随卷外送。",
                3=>"能看到的只有递进议场的条件。此时不能动用政治资源改案。",
                _=>personal.Notice+"  "+(personal.CourtWin==true?"法院案通过。":"议会续查案通过。")};
            Para(pane,detail,19,Paper,25,154,size-51,156,null,7);
            Para(pane,personal.Locked?"明日复会。四日内不能额外游说、动用威望或改动听证。":
                run.Phase==0?"依照委任逐项确认。正式会议期间自动限制最高速度。":"散会后，日常日程恢复。卷宗、责任和赔款各自办理。",
                16,Soft,25,h-117,size-52,92);
        }
        string pace=personal.Daily?"按日安排":run.Viewer>=Role.Celestin?"周回合":"连续时间";
        Txt(_root,pace+"    /    "+(run.OnFloor?"会议中，最高 4×":personal.Locked?"休会，不能干预":"日常速度"),15,Soft,44,H-98,406,36);
        bool can=run.Prepared && !run.CanSign;
        _caseBar=Mat(_root,Gold).At(45,H-60,_caseAuto?1:0,3);
        Btn(_root,"PlayClock",_caseAuto?"暂停":"继续",45,H-56,78,36,BeginCaseTime,Tone.Plain,15,can?"空格暂停和继续":"请先亲自作答",can);
        int j=0;
        foreach(int speed in new[]{1,4,12})
        {
            Btn(_root,"CaseSpeed"+speed,speed+"×",134+60*j++,H-56,54,36,()=>CaseGo(t=>t.SpeedTo(speed),false),
                Math.Min(run.Speed,run.OnFloor?4:12)==speed?Tone.Selected:Tone.Plain,15,"正式会议最高 4×",can&&(!run.OnFloor || speed!=12));
        }
        Btn(_root,"NoLobby","政治交涉",333,H-56,119,36,()=>{},Tone.Plain,15,"四日内兄妹不能改变议案和票向。",false);
        if(personal.Phase==6 && !personal.CanReconsider)
            Txt(_root,"书记官已经收件。",16,Lichen,W-627,H-94,235,38);
        Btn(_root,"ReopenPaper","回到现场   ›",W-388,H-84,155,50,()=>{_caseAuto=false;_casePopup=true;Refresh();},Tone.Selected,17);
        Btn(_root,"HearingNext","下一时点   ›",W-217,H-84,173,50,()=>CaseGo(t=>t.Step()),Tone.Primary,17,
            can?"只推进到下一项议程":"请本人先交答复",can);
        if(_casePopup)OnRecord(run,personal,hall);
    }
    private void CaseHeading(string time,string topic)
    {
        var bar=Sheet(_root,new Color(Dark,.96f)).At(0,0,W,92);
        var who=_book.Person(PathNow.Viewer);
        Btn(bar,"CaseExit","卷架",35,23,86,43,Back,Tone.Plain,16);
        Txt(bar,topic,22,Paper,145,13,468,42,_ui.Serif);
        Txt(bar,$"第 {_papers.Current} 卷    /    {who.Name}篇    ·    "+(_caseLab?"独立试演":"晚年推演"),15,Soft,146,54,488,31);
        if(PathNow.InHearing)_caseTimer=Txt(bar,time,18,Gold,W-639,26,338,40,_ui.Bold);
        else Fitted(bar,time,18,Gold,W-639,26,338,40,_ui.Bold);
        Btn(bar,"Mark","手存  F5",W-281,24,111,43,MarkCase,Tone.Plain,15);
        Btn(bar,"ReturnMark","读档  F9",W-153,24,111,43,RestoreMark,Tone.Plain,15,
            "从手存处另开一卷",_saves.HasPaper(CaseWorld));
        Line(bar,37,91,W-74,Ochre);
    }
    private void BenchRoom(ElmHearingView view,float x,float y,float width,float height)
    {
        var room=Sheet(_root,new Color(Dark,.87f),Rule,3).At(x,y,width,height);
        Txt(room,$"第 {view.Sitting} 次会议      /      在任 {view.Incumbent}      到会 {view.Present}      开议须 {view.Needed} 人",17,
            Gold,12,13,width-24,35,_ui.Bold,Align.Center);
        float outer=Math.Min(width*.46f,height-170),cy=outer+58;
        int serial=0;
        for(int row=0;row<4;row++)
        {
            int count=new[]{8,10,13,15}[row];
            float radius=outer*(.402f+.196f*row);
            for(int j=0;j<count;j++)
            {
                int seat=serial++;
                var deputy=view.Seats[seat];
                var offset=Vector2.Left.Rotated((float)(j+.5)*Mathf.Pi/count)*radius;
                var spot=new Vector2(width/2,cy)+offset;
                var c=deputy.Vote switch {"法院"=>Fern,"议会"=>new Color("834632"),"弃权"=>Ochre,_=>
                    deputy.Status=="在席"?new Color("355064"):Dark};
                var btn=Btn(room,"HearSeat"+deputy.Number,deputy.Number.ToString(),spot.X-18,spot.Y-18,36,36,
                    ()=>{_witnessRow=seat;Refresh();},Tone.Plain,14,
                    deputy.Name+"    /    "+deputy.Status+"    "+deputy.Vote);
                var style=Box(c,_witnessRow==seat||deputy.Changed?Gold:Rule,17);
                if(_witnessRow==seat)style.SetBorderWidthAll(3);
                btn.AddThemeStyleboxOverride("normal",style);
                btn.AddThemeStyleboxOverride("hover",Box(c.Lightened(.2f),Gold,17));
            }
        }
        Txt(room,"主席席",18,Gold,width/2-75,cy-61,150,33,_ui.Serif,Align.Center);
        Txt(room,view.Chair,15,Paper,width/2-98,cy-24,196,33,null,Align.Center);
        Line(room,24,height-88,width-48);
        string result=view.Announced?$"含陈情方    /    法院 {view.FinalCourt}       议会 {view.FinalHouse}":
            view.Court>0?$"议员票    /    法院 {view.Court}       议会 {view.House}       弃权 {view.Abstain}":"选一席查阅本次出席记录";
        Txt(room,result,18,Lichen,20,height-76,width-40,42,_ui.Bold,Align.Center);
    }
    private void MeetingNotes(Control pane,ElmHearingView personal, ElmHearingView hall,float w,float h)
    {
        Txt(pane,"庭内记录    /    "+hall.When.ToString("MM.dd"),21,Gold,24,20,w-48,42,_ui.Serif);
        Para(pane,hall.Notice,17,Paper,24,78,w-48,76);
        Line(pane,24,160,w-48);
        if(_witnessRow>=0)
        {
            var seat=hall.Seats[_witnessRow];
            Txt(pane,$"第 {seat.Number} 席    /    {seat.Status}    {seat.Vote}",18,Lichen,24,177,w-48,39,_ui.Bold);
            Fitted(pane,seat.Name+"    "+seat.Party,17,Paper,24,220,w-48,38);
            Para(pane,seat.District+"   "+seat.Kind+(seat.Changed?"    ·    听到书面条件后改投法院案。":""),16,Soft,24,265,w-48,72);
        }
        else
        {
            Txt(pane,"御前代表    /    康拉德·福格特",17,Lichen,24,177,w-48,39,_ui.Bold);
            Para(pane,"皇帝留在宫中。主持人由议会推举。陈情人的代表坐在家属席前，议员名册照旧。",17,Paper,24,230,w-48,103);
        }
        Line(pane,24,h-130,w-48);
        Txt(pane,_book.Person(PathNow.Viewer).Name+"所知",16,Gold,24,h-118,w-48,30,_ui.Bold);
        string opinion=personal.Opinion==""?"":personal.Opinion=="court"?"已知意见为法院案。":"已知意见为议会续查案。";
        Para(pane,personal.Notice+opinion,16,Soft,24,h-78,w-48,70);
    }

    private static string Petition(string vote)=>vote=="court"?"请将本案移送帝国法院。":"请中央议会继续查办。";
    private static string Winning(bool? court)=>court==true?"移送帝国法院案":court==false?"议会续查案":"尚无结果";
    private void OnRecord(HearingPath run,ElmHearingView personal,ElmHearingView hall)
    {
        string[] keys=["petition","first","second",personal.KnowsPrivate?"private":"corridor","bills","paper","fold",
            "ballot","invoke","object","ruling","read","announce","received"];
        string key=keys[run.Phase];
        var p=_book.Book.Proceedings[key];
        var body=p.Text.Replace("{court}",hall.Court.ToString()).Replace("{house}",hall.House.ToString())
            .Replace("{member}",hall.Seats.FirstOrDefault(s=>s.Changed)?.Name??"")
            .Replace("{abstain}",hall.Abstain>0?$"弃权 {hall.Abstain} 票。":"")
            .Replace("{petition}",hall.Opinion!=""?Petition(hall.Opinion):"")
            .Replace("{result}",Winning(hall.CourtWin))
            .Replace("{a}",hall.FinalCourt.ToString()).Replace("{b}",hall.FinalHouse.ToString());
        if(key=="petition" && run.Prepared)
            body+="\n登记在卷，"+(run.Publish?"另准公开不具名摘录。":"原件只供核验。");
        if(key=="paper" && run.Paper!=null)
            body+=run.Viewer==Role.Celestin?"\n你还记得那一行字。「"+Petition(personal.Opinion)+"」":
                "\n这份历史中的意见已经交过。书记官没有让他再写一遍。";
        string caption=run.Phase switch {
            0=>"由家属逐项委任    /    换用途须另问",
            3=>personal.KnowsPrivate?"私谈只留给当事人":"来文所载以外，旁人无从得知",
            5=>"玩家代塞莉斯汀呈交    /    只交一份",
            6=>"已签收    /    尚未宣读",
            13=>"御前正式收报，听证期间的限制解除",
            _ when run.Viewer==Role.Oswin=>"场外    /    奥斯温仍在宫中",
            _=>"议会会场    /    陈情案"};
        int count=!run.Prepared?3:run.CanSign?2:1;
        var f=Newspaper("hearing/"+key+"/"+_papers.Current,p.Source,personal.When.ToString("yyyy 年 M 月 d 日    HH:mm"),
            p.Title,body,p.Picture,run.OnFloor?"查看会场":"暂时收起","HideHearing",count,caption);
        float width=f.W-66,pitch=(f.H-f.Foot-30)/count;
        if(!run.Prepared)
        {
            Btn(f.Card,"RiskNotice",_describeRisk?"已逐户说明风险    /    再读一遍可能的后果。":"只读办理事项    /    今天先把手续讲完。",
                33,f.Foot,width,pitch-6,()=>{_describeRisk=!_describeRisk;Refresh();},_describeRisk?Tone.Selected:Tone.Plain,17);
            Btn(f.Card,"ReleaseNotice",_releaseExtract?"另准印一段不具名的摘录。":"只供核验，别交给报馆。",
                33,f.Foot+pitch,width,pitch-6,()=>{_releaseExtract=!_releaseExtract;Refresh();},_releaseExtract?Tone.Selected:Tone.Plain,17);
            Btn(f.Card,"PrepareHearing","照这两项答复登记。明早，议会见。",33,f.Foot+pitch*2,width,pitch-6,
                ()=>CaseGo(t=>t.Prepare(_describeRisk,_releaseExtract).Step()),Tone.Primary,18);return;
        }
        if(run.CanSign)
        {
            int i=0;
            foreach(var vote in new[]{"court","house"})
            {
                bool same=personal.Opinion==vote;
                void Submit()
                {
                    if(personal.CanReconsider && !same)
                        Confirm("要亲自改变原来的意见吗？这次将在交件前另开一卷。原来的投票、命令和结局都留在原卷。",()=>
                            CaseChange(()=>_papers.Fork(vote)));
                    else CaseGo(t=>t.Sign(vote));
                }
                var option=Btn(f.Card,"Submit_"+vote,"",33,f.Foot+i*pitch,width,pitch-6,Submit);
                var warn=new Color("ff9873");
                Mat(option,warn).At(0,0,5,pitch-6);
                Txt(option,(same?"沿用    ":"")+"我代表家属，"+Petition(vote),18,Paper,23,0,width-325,pitch-6,_ui.Bold);
                var reminder=Txt(option,"温特先生，请您想想。",18,warn,width-304,0,280,pitch-6,_ui.Serif,Align.Right);
                reminder.Visible=false;
                option.MouseEntered+=()=>reminder.Visible=true;
                option.MouseExited+=()=>reminder.Visible=false;
                option.AddThemeStyleboxOverride("hover",Box(new Color("502e2b"),new Color("a55940"),1));
                i++;
            }
            return;
        }
        Btn(f.Card,"HearingStep",run.Phase==5?"沿用原来的那张纸。":p.Reply,33,f.Foot,width,pitch-6,
            ()=>CaseGo(t=>t.Step()),Tone.Selected,18);
    }
}
