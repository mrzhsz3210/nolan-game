using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Office;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private static string SceneAfter(HearingPath run,ElmConflictView? now=null)=>run.Viewer switch
    {
        Role.Karla=>"worker",Role.Celestin=>"visitor",Role.Mathilde=>"sister",
        _=>now!.Stage switch
        {
            "terms"=>"terms"+now.Phase,
            "closed"=>now.Ruptured?"separation":"compromise",
            _=>now.Stage
        }
    };
    private bool CaseHasText()=>_book.Book.Proceedings.ContainsKey(
        SceneAfter(PathNow,PathNow.IsFamily?null:PathNow.Cabinet()));
    private void AfterHearing(HearingPath run)
    {
        if(!run.IsFamily && (_townOpen || run.ReplayingCities || run.WaitingForTerms))
        {
            Districts(run);return;
        }
        if(_caseMap){CitiesAtIssue(run);return;}
        if(run.IsFamily){FamilyEvening(run);return;}
        var now=run.Cabinet();
        string stage=now.Phase==0?"散会以后    /    调卷与赔偿":now.Settled?"权力争夺    /    撤令以后":
            "宪政危机    /    "+new[]{"","两令冲突","法院受理","二十城表态","现场命令"}[now.Phase];
        Art(_root,now.Phase switch{3=>"Elm",4=>"Street",_=>run.Viewer==Role.Oswin?"Court":"Cabinet"},0,0,W,H);
        Shade(_root,0,0,W,H,new Color(Dark,.88f),new Color(Dark,.66f));
        CaseHeading(now.Clock,stage);
        float gap=20,x=40,w=W-2*x,y=119,h=H-205,left=Math.Min(840,w*.536f);
        var panel=Sheet(_root,new Color(Deep,.97f),Ochre,2).At(x,y,left,h);
        var log=Sheet(_root,new Color(Dark,.95f),Rule,2).At(x+left+gap,y,w-left-gap,h);
        var key=SceneAfter(run,now);
        bool hasStory=_book.Book.Proceedings.TryGetValue(key,out var page);
        var owner=run.Viewer==Role.Oswin?"御前":"中央行政";
        if(run.Viewer==Role.Ilena && now.LostPower)owner="洛维恩市议会";
        var heading=now.Stage switch {
            "direction"=>"危机方向", "terms"=>"中途答复", "task"=>"接续事务",
            "closed"=>"结案","authority"=>"行政职权","bill" or "budget"=>"议会常会",_=>"办理"};
        Fitted(panel,owner+"    /    "+heading,16,Lichen,28,17,left-(now.Frozen?378:235),34,_ui.Bold);
        if(now.Frozen)Btn(panel,"TalkOnFile","危机交涉    ›",left-339,17,150,36,()=>OpenTalk(run),Tone.Plain,15,
            "以这份已经送达的文书另试担保和反制。不会改变本案的原件。");
        if(hasStory)Btn(panel,"OpenRecord","读现场记录   ›",left-175,17,148,36,()=>{_casePopup=true;Refresh();},Tone.Selected,15);
        Txt(panel,now.Title,29,Paper,27,61,left-54,51,_ui.Serif);
        Line(panel,28,124,left-56,Ochre);
        string detail=now.Detail;
        if(_disclosure=="publish" && now.Stage=="public")
            detail="二十年前的原令已有经核刊本。此次核查的主要认定、行动回报和具名附件仍须分别办理。";
        Para(panel,detail,18,Paper,29,144,left-58,109,null,6);
        int count=now.Choices.Length;
        float pitch=Math.Clamp((h-280)/Math.Max(1,count),43,57);
        float start=h-25-pitch*Math.Max(count,1);
        Fitted(panel,now.Closed?"收讫簿    /    "+now.Clock:"下一时点    /    "+now.NextDate,16,Gold,29,start-47,left-57,34,_ui.Bold);
        if(now.Closed)
        {
            Para(panel,now.Outcome,17,Lichen,30,263,left-58,92);
            Btn(panel,"Deed",_caseThrough?"查阅退位与交接文书    ›":"收进原卷，返回卷架    ›",27,start,left-54,pitch-6,()=>{
                if(_caseThrough)MoveToTransfer();else Back();
            },Tone.Primary,18);
        }
        else ChoicesAfter(panel,now,27,start,left-54,pitch,false);
        CabinetLog(log,now,w-left-gap,h);
        if(now.Frozen)
        {
            var local=run.CityTable();
            bool second=now.Closed && run.Campaign.Response==null;
            bool handOver=run.Viewer!=local.Viewer;
            string boardTitle=handOver?(local.Viewer==Role.Oswin?"御前看各城":"公主看各城"):now.Settled?"二十城纪要   ›":"二十城争夺   ›";
            Btn(_root,"CityOpinion",boardTitle,x,H-69,173,45,()=>{
                if(handOver)CaseGo(p=>p.Entrust(local.Viewer),false);
                if(PathNow.Viewer!=local.Viewer)return;
                OpenDistrict();
            },Tone.Selected,17,local.Closed?"查已送达的回单与交接条件":"由奥斯温争取地方，查看可办事项及回单。");
            if(second)
                Btn(_root,"AgainCity","伊蕾娜重新应对    ›",x+185,H-69,215,45,AgainCity,Tone.Primary,17,
                    "从两令到齐那天重走。御前先前派出的人照来，公主这次的安排取代原有行动。");
            else Fitted(_root,$"御前 {local.Board.Oswin}    公主 {local.Board.Ilena}    中立 {local.Board.Neutral}    /    "+
                (run.NeedsOwnSignature?"本人须补办退位":now.Settled?"撤令已收":"临时国策"),16,Paper,x+193,H-67,W-860,42,_ui.Bold);
        }
        else Fitted(_root,now.Outcome,16,Paper,x,H-67,W-666,43,_ui.Bold);
        Btn(_root,"Exchange",run.Viewer==Role.Oswin?"转交伊蕾娜":"转交奥斯温",W-595,H-69,164,45,
            ()=>CaseGo(t=>t.Entrust(t.Viewer==Role.Oswin?Role.Ilena:Role.Oswin),false),Tone.Plain,16,
            "换到另一人的案头。已办事项不会重来。");
        DeclarationButton(now.Phase>=3);
        Btn(_root,"CabinetShelf","回到卷架",W-207,H-69,167,45,Back,Tone.Plain,16);
        if(!_casePopup || page==null)return;
        var f=Newspaper("case/"+_papers.Current+"/"+key+"/"+run.Viewer,page.Source,now.Clock,page.Title,
            page.Text,page.Picture,"查看公文","HideCrisis",Math.Max(1,count),
            now.Closed?(now.Paid>0?"家属已经签领":"赔偿尚未实收"):now.Title);
        if(now.Closed)Btn(f.Card,"EndDispute",page.Reply,33,f.Foot,f.W-66,f.H-f.Foot-36,Back,Tone.Selected,18);
        else ChoicesAfter(f.Card,now,33,f.Foot,f.W-66,(f.H-f.Foot-30)/count,true);
    }

    private void ChoicesAfter(Control host,ElmConflictView state,float x,float y,float w,float pitch,bool paper)
    {
        int line=0;
        foreach(var choice in state.Choices)
        {
            var role=state.RequiredRole(choice.Id);
            bool send=role!="Either" && PathNow.Viewer.ToString()!=role;
            var owner=role=="Ilena"?Role.Ilena:Role.Oswin;
            string who=owner==Role.Oswin?"奥斯温":"伊蕾娜";
            string label=send?"转请"+who+"    /    "+choice.Label+"    ›":choice.Label;
            string hint=send?"交给有权人处理，仍须另行作答。":role=="Either"?state.Detail:who+"亲办。"+state.Detail;
            string id=(send?"Send_":"Handle_")+choice.Id;
            if(_casePopup && !paper)id="Below"+id;
            Btn(host,id,label,x,y+pitch*line++,w,pitch-6,()=>{
                if(send)CaseGo(t=>t.Entrust(owner),paper);
                else FileOrder(choice.Id);
            },send?Tone.Plain:state.Choices.Length==1?Tone.Primary:Tone.Selected,paper?18:16,hint);
        }
    }
    private void CabinetLog(Control panel,ElmConflictView now,float w,float h)
    {
        string[] keys=["","docs","work","diary"];
        string[] tabs=["各方立场","文书","国策与日常","历程"];
        float dx=(w-42)/4;
        for(int j=0;j<4;j++)
        {
            string tag=keys[j];
            Btn(panel,"Record"+j,tabs[j],23+j*dx,20,dx-5,39,()=>{_casePane=tag;_caseSheet=0;Refresh();},
                _casePane==tag?Tone.Selected:Tone.Plain,16);
        }
        var rows=_casePane switch
        {
            "docs"=>now.Documents.Reverse().ToArray(),
            "work"=>now.Slots.Concat(now.Accounts).ToArray(),
            "diary"=>now.History.Reverse().ToArray(),_=>now.Positions.ToArray()
        };
        if(_casePane=="" && _disclosure=="publish" && Array.FindIndex(rows,x=>x.StartsWith("公众")) is int publicNews && publicNews>=0)
            rows[publicNews]="公众 · 已刊原令，"+(now.PublicFindings?"已知主要认定":"本次认定尚未公开");
        if(rows.Length==0)rows=["尚未收到新的文书。"];
        var visible=Math.Clamp((int)((h-219)/43),6,12);
        var pages=(rows.Length+visible-1)/visible;
        int page=Math.Clamp(_caseSheet,0,pages-1);
        float rowH=Math.Min((h-205)/visible,59);
        int jn=0;
        foreach(string text in rows.Skip(page*visible).Take(visible))
        {
            float top=78+jn*rowH;
            Mat(panel,jn%2==0?new Color(Deep,.84f):new Color(Deep,.28f)).At(22,top,w-44,rowH-3);
            Fitted(panel,text,16,jn==0?Gold:Paper,34,top,w-67,rowH-3,null,14);
            jn++;
        }
        Line(panel,24,h-114,w-48);
        Fitted(panel,now.Authority,15,Soft,24,h-101,w-44,33);
        if(pages>1)Nav(panel,w-219,h-56,192,page,pages,i=>{_caseSheet=i;Refresh();},"CabinetBook");
        Txt(panel,_casePane switch {
            "diary"=>"新近记录在前","work"=>now.Frozen?"原槽已冻结":"原槽照常推进","docs"=>"按已送达的文书查阅",
            _=>now.Ruptured?"兄妹已决裂":"尚未发生两令冲突"
        },15,now.Ruptured?Gold:Lichen,24,h-57,w-248,37,_ui.Bold);
    }

    private void FamilyEvening(HearingPath run)
    {
        var who=_book.Person(run.Viewer);
        var key=SceneAfter(run);
        var page=_book.Book.Proceedings[key];
        var term=Winning(run.Hearing().CourtWin);
        bool visit=run.Viewer==Role.Celestin && run.Visit=="";
        Art(_root,page.Picture,0,0,W,H);
        Shade(_root,0,0,W,H,new Color(Dark,.54f),new Color(Dark,.73f));
        string field=run.Viewer switch { Role.Karla=>"编辑部",Role.Celestin=>"事务所",_=>"温特家"};
        CaseHeading("1035 年 11 月 6 日    晚间",field+"    /    散会以后");
        float w=Math.Clamp(.5f*W,640,802),h=H-207;
        var sheet=Sheet(_root,new Color(Dark,.94f),Ochre,2).At(40,123,w,h);
        Txt(sheet,who.Full,27,Gold,28,21,w-50,47,_ui.Serif);
        Txt(sheet,term+"通过    /    "+(run.Viewer==Role.Karla?"收到公开消息":"日程恢复周回合"),17,Lichen,29,82,w-56,38);
        Line(sheet,29,138,w-58);
        string note=run.Viewer switch {
            Role.Karla when run.Publish=>"报上可以刊登获准的摘录。卡拉把姓名从校样上一一划去，连那家门前水井的名字也没有放过。",
            Role.Karla=>"具名的那几行不能见报。卡拉把后半栏腾给了旁听席上亲眼看见的、亲耳听来的话。",
            Role.Celestin=>(run.Explained?"每一户都听过说明。":"上次只讲了递件的手续。")+
                (run.Publish?"只准刊无名摘录。":"材料只供查核。")+
                (run.Visit=="letter"?"塞莉斯汀另写了几封信，在每一张信纸背面都留了回话的地方。":
                    run.Visit=="visit"?"他收起名册。上次坐在最后一排的那一家，他想头一个去。":"还得再跟他们谈一次。"),
            _=>"没有人把行动回报送到家里。玛蒂尔德只在图上标下自己记得的几处火光。妹妹问起父亲和母亲的时候，她指了指厂门。"
        };
        Para(sheet,note,20,Paper,30,167,w-60,148,_ui.Serif,7);
        if(visit)ArrangeVisit(sheet,29,h-141,w-58,56);
        else
        {
            Para(sheet,"本册各篇沿用同一张书面意见。要接着看政务，请从兄妹的经历回到同卷。",16,Soft,29,h-164,w-59,71);
            Btn(sheet,"HomeAfter","收好这张剪报，回到卷架",29,h-79,w-58,49,Back,Tone.Selected,17);
        }
        Btn(_root,"OpenRecord","重读    /    "+page.Title,40,H-66,397,44,()=>{_casePopup=true;Refresh();});
        Btn(_root,"LaterNews","翻到后来的公报    ›",W-436,H-69,211,45,()=>{
            _caseMap=true;_casePopup=false;_caseAuto=false;
            _cityCamera=new();Refresh();
        },Tone.Plain,16,"查看卷中后来已经刊印的公报。");
        Btn(_root,"FamilyShelf","回到卷架",W-207,H-69,167,45,Back);
        if(!_casePopup)return;
        var f=Newspaper("family/"+key+_papers.Current,page.Source,"1035 年 11 月 6 日    晚间",page.Title,
            page.Text.Replace("{result}",term),page.Picture,"查看日程","HideCrisis",visit?2:1,field+"    /    "+who.Name);
        if(visit)ArrangeVisit(f.Card,33,f.Foot,f.W-66,(f.H-f.Foot-30)/2);
        else Btn(f.Card,"HomeReply",run.Viewer==Role.Celestin?"已经安排好了。":page.Reply,33,f.Foot,f.W-66,f.H-f.Foot-36,Back,Tone.Selected,18);
    }

    private void ArrangeVisit(Control host,float x,float y,float w,float pitch)
    {
        string prefix=_casePopup && x==29?"Below":"";
        Btn(host,prefix+"ReturnVisit","带上委任书，到他们家里去。",x,y,w,pitch-6,()=>CaseGo(t=>t.Revisit("visit"),false),Tone.Selected,18);
        Btn(host,prefix+"ReturnLetter","先写信，问他们愿不愿意来。",x,y+pitch,w,pitch-6,()=>CaseGo(t=>t.Revisit("letter"),false),Tone.Selected,18);
    }
}
