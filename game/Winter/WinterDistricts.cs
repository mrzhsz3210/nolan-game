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
    private bool _townOpen,_townList,_showAgreement;
    private int _citySheet,_cityTab;
    private string _cityStory="";
    private static readonly string[] Strategies=["温和","正常","激进"];
    private static string DateOfVisit(int day)=>new DateOnly(1035,11,6).AddDays(day).ToString("yyyy 年 M 月 d 日");
    private static Color DistrictColor(string lead)=>lead=="Oswin"?DistrictPie.Imperial:
        lead=="Ilena"?DistrictPie.Princess:DistrictPie.Independent;
    private static string LeadWord(string lead)=>lead=="Oswin"?"御前":lead=="Ilena"?"公主":"中立";

    private void OpenDistrict()
    {
        _cityStory="";_casePopup=false;_townOpen=true;_townList=false;
        _cityTab=0;_citySheet=0;_showAgreement=false;_cityCamera=new();
        Refresh();
    }
    private bool CloseDistrict()
    {
        if(_cityStory!=""){_cityStory="";Refresh();return true;}
        if(_screen!=Place.Hearing || PathNow.InHearing || PathNow.IsFamily)return false;
        if(_townOpen)
        {
            _townOpen=false;_townList=false;
            if(!PathNow.WaitingForTerms&&!PathNow.ReplayingCities){Refresh();return true;}
        }
        if(PathNow.WaitingForTerms || PathNow.ReplayingCities)
        {
            _bookNumber=_papers.Current;_newCase=false;_caseViewer=PathNow.Viewer;
            ShowPage(Place.CaseDesk);return true;
        }
        return false;
    }
    private void AgainCity()
    {
        Confirm("回到两令收齐的当晚，由伊蕾娜重新争取地方？御前原先的选择保留。改变已签协议前会再询问。",()=>{
            CaseGo(t=>t.Entrust(Role.Ilena).Reconsider(),false);
            if(!PathNow.ReplayingCities)return;
            OpenDistrict();_caseCity=4;_cityStory="town-again";
        });
    }
    private void DistrictChange(Func<HearingArchive> f)
    {
        var before=_papers;
        bool list=_townList;
        CaseChange(f,false);
        if(before==_papers)return;
        _townOpen=true;_townList=list;_citySheet=0;_showAgreement=false;
    }
    private void BeforeMailDeadline(int day,Action proceed)
    {
        var due=PathNow.CityTable().Board.Pledges.Where(p=>p.Status=="pending" && p.Due<day).ToArray();
        if(due.Length==0){proceed();return;}
        var first=due[0];
        string names=first.City+(due.Length==1?"":$"等 {due.Length} 城");
        Confirm($"{names}的复核函还没送到，最早一封限第 {first.Due} 日。继续到第 {day} 日会失约。返回可在政治交涉中送函，仍要继续吗？",proceed);
    }

    private void FileOrder(string id)
    {
        void Proceed()=>CaseGo(t=>t.Act(id));
        var now=PathNow.Cabinet();
        if(!now.Frozen || now.Settled){Proceed();return;}
        var next=PathNow.Act(id);
        BeforeMailDeadline(next.FinalDay,Proceed);
    }

    private void TravelDay(int day,bool last=false)
    {
        BeforeMailDeadline(day,()=>
        {
            DistrictChange(()=>_papers.Update(last?PathNow.ConcludeCities():PathNow.CityDay(day)));
            if(last && PathNow.CityTable().Stage=="reply")_cityStory="town-reply";
        });
    }

    private void Districts(HearingPath run)
    {
        var politics=run.CityTable();
        var board=politics.Board;
        var town=board.Cities[_caseCity];
        bool reviewing=run.ReplayingCities;
        bool terms=!politics.Closed && politics.Stage!="contest";
        if(!politics.Closed && politics.Viewer!=run.Viewer)
        {
            Art(_root,"Court",0,0,W,H);
            Mat(_root,new Color(Dark,.87f)).Fill();
            CaseHeading(DateOfVisit(board.Day),"交接条件    /    来文");
            var note=Sheet(_root,Deep,Ochre,2).At(W/2-281,H/2-130,562,269);
            Txt(note,"最后一份回电",25,Gold,31,20,464,46,_ui.Serif);
            var who=politics.Viewer;
            Para(note,who==Role.Oswin?"原件已由御前收下。请先让奥斯温提出交接条件。":"这一回请由伊蕾娜亲自答复。",18,Paper,31,87,494,92);
            Btn(note,"DeliverBid","转请"+_book.Person(who).Name+"    ›",31,185,498,54,
                ()=>CaseGo(x=>x.Entrust(who),false),Tone.Primary,18);
            return;
        }
        bool agreement=terms || _showAgreement && politics.Closed;
        string title=reviewing?"伊蕾娜    /    重走二十城":agreement?"交接条件    /    邮运核账":
            board.Active?"宪政危机    /    二十城争夺":"交接以前    /    二十城纪要";
        CaseHeading(DateOfVisit(board.Day)+"    /    "+(board.Day==0?"两令俱收":$"第 {board.Day} 日"),title);
        float x=34,y=110,h=H-193,gap=18,todo=Math.Clamp(.374f*W,483,610),mapWidth=W-todo-x*2-gap;
        var map=Sheet(_root,Dark,Rule,2).At(x,y,mapWidth,h);
        var panel=Sheet(_root,Deep,Ochre,2).At(x+mapWidth+gap,y,todo,h);
        NationalBar(map,board,mapWidth);
        if(agreement)DispatchBook(map,politics,mapWidth,h);
        else if(_townList)DistrictList(map,board,mapWidth,h);
        else DistrictMap(map,board,mapWidth,h);
        if(agreement)ProposalSheet(panel,politics,todo,h);
        else DistrictLeaf(panel,politics,town,todo,h);
        FootOfMap(run,politics,agreement);
        if(_cityStory!="")ReadMail(board.Day);
    }

    private void NationalBar(Control host,ElmContestView board,float w)
    {
        float left=18;
        float unit=(w-132)/3;
        void Score(int i,string name,int count,Color color)
        {
            float x=left+i*unit;
            Mat(host,color).At(x,19,4,27);
            Txt(host,name,16,Soft,x+15,10,62,45);
            Txt(host,count+" 城",22,color,x+70,8,unit-73,47,_ui.Bold);
        }
        Score(0,"御前",board.Oswin,DistrictPie.Imperial);
        Score(1,"公主",board.Ilena,DistrictPie.Princess);
        Score(2,"中立",board.Neutral,DistrictPie.Independent);
        Txt(host,"共二十城",15,Paper,w-116,10,101,45,null,Align.Center);
        Line(host,18,65,w-36);
    }
    private void DistrictMap(Control map,ElmContestView board,float w,float h)
    {
        _atlas=map.Put(new Atlas{Name="ContestMap",CityTones=board.Cities.Select(t=>DistrictColor(t.Lead)).ToArray()})
            .At(1,70,w-2,h-133);
        _atlas.Setup(_cityCamera,_ui,CaseCities(),_caseCity,i=>{_caseCity=i;_citySheet=0;Refresh();});
        Btn(map,"VillageList","决议总览",15,h-51,115,38,()=>{_townList=true;Refresh();},Tone.Selected,16);
        Btn(map,"MapCenter","全图",139,h-51,70,38,()=>{_cityCamera.Reset();_atlas?.QueueRedraw();});
        Fitted(map,board.Active?"一城只计一次。并列归中立，每七日重看地方风向。":"两令冲突已经解除。保留最后一次计数与所有约定。",
            15,Soft,222,h-54,w-239,42);
    }
    private void DistrictList(Control map,ElmContestView board,float w,float h)
    {
        float dx=(w-30)/2,dy=(h-142)/10;
        for(int i=0;i<board.Cities.Length;i++)
        {
            int n=i;
            var town=board.Cities[n];
            float x=17+dx*(i/10),y=76+dy*(i%10);
            var row=Btn(map,"DistrictRow"+i,"",x,y,dx-6,dy-3,()=>{
                _caseCity=n;_citySheet=0;_cityTab=0;Refresh();
            },n==_caseCity?Tone.Selected:Tone.Plain,15,town.Interest);
            Fitted(row,town.Name,16,Paper,10,0,dx*.43f,dy-4);
            Txt(row,LeadWord(town.Lead),15,DistrictColor(town.Lead),dx*.47f,0,53,dy-4);
            int count=town.Moves.Count(j=>j.Available);
            Txt(row,board.Active?$"可办 {count} / 3":"已收束",14,Lichen,dx-117,0,94,dy-4,_ui.Bold,Align.Right);
        }
        Btn(map,"VillageMap","回到地图",16,h-52,120,39,()=>{_townList=false;_cityCamera.Reset();Refresh();});
        Fitted(map,"各城单独计时。来访与调人共用冷却的地方会另行标出。",15,Soft,154,h-53,w-172,42);
    }
}
