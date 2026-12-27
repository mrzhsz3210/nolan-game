using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Politics;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private static readonly string[] Rolls=["full","absent","away","vacant","retired","mixed"];
    private static readonly string[] NamesOfRoll=["全员","代表易人","原人缺席","选区空席","注销建国席","混合"];
    private HearingArchive _papers=null!;
    private HearingPath PathNow=>_papers.Live;
    private bool _caseLab,_caseThrough,_newCase,_casePopup,_caseMap,_caseAuto;
    private Role _caseViewer;
    private HearingConditions _conditions=new();
    private Transition _succession=WinterTransfer.Original;
    private string _caseAfter="",_casePane="";
    private int _bookNumber,_witnessRow=-1,_caseSheet,_caseCity=4,_caseIssue;
    private double _caseDelta;
    private Panel? _caseBar;
    private Label? _caseTimer;
    private bool _releaseExtract, _describeRisk=true;
    private const string TrialWorld="late-teaching";
    private string CaseWorld=>_caseLab?TrialWorld:_play.Capture().Id;
    private void OpenProceedings(bool independent,bool onward=false,bool backup=false)
    {
        _caseLab=independent;_caseThrough=onward;
        _caseViewer=independent?Role.Oswin:_archiveRole;
        _conditions=new(Delivered:independent?1000:_play.ReviewAid()?.Days[^1].Delivered??800);
        _caseAuto=false;_caseDelta=0;_caseCity=4;_caseIssue=0;_cityCamera=new();
        try
        {
            _disclosure=independent?"":_saves.ReadDecision(CaseWorld);
            _papers=_saves.Proceedings(CaseWorld,backup);
            if(backup)_saves.StoreProceedings(_papers);
            _bookNumber=_papers.Current;
            _newCase=_bookNumber==0;
            ShowPage(Place.CaseDesk);
        }
        catch(Exception e) when(BadFile(e))
        {
            if(!backup && _saves.HasPaper(CaseWorld,false,true))
                Confirm("这架听证卷无法读取，是否恢复上一份备份？原文件将保留。",()=>OpenProceedings(independent,onward,true));
            else Warning("未能打开听证卷。"+e.Message);
        }
    }
    private void LeaveHearing()
    {
        _caseAuto=false;
        if(_screen==Place.Hearing && CloseDistrict())return;
        if(_screen==Place.Hearing)
        {
            if(_casePopup){_casePopup=false;Refresh();return;}
            if(_caseMap){_caseMap=false;Refresh();return;}
            _bookNumber=_papers.Current;
            _newCase=false;
            ShowPage(Place.CaseDesk);return;
        }
        if(_newCase && _papers.Current>0){_newCase=false;Refresh();return;}
        if(_caseLab){ShowPage(Place.Trials);return;}
        ReadRole(_archiveRole);
    }
    private void CaseChange(Func<HearingArchive> change,bool open=true)
    {
        try
        {
            var next=change();
            _saves.StoreProceedings(next);
            _papers=next;_bookNumber=next.Current;
            _newCase=false;
            _caseDelta=0;_caseAuto=false;
            _townOpen=false;_cityStory="";_citySheet=0;_townList=false;
            _caseMap=false;_casePane="";_caseSheet=0;_witnessRow=-1;
            if(_screen!=Place.Hearing)ShowPage(Place.Hearing);
            _casePopup=open && !PathNow.ReplayingCities && !PathNow.WaitingForTerms && (PathNow.InHearing || CaseHasText());
            if(PathNow.Phase==0){_releaseExtract=PathNow.Publish;_describeRisk=!PathNow.Prepared||PathNow.Explained;}
            Refresh();
        }
        catch(Exception e)when(BadFile(e)){Warning("未能办理这一步。"+e.Message);}
    }
    private void CaseGo(Func<HearingPath,HearingPath> apply,bool open=true)
        => CaseChange(()=>_papers.Update(apply(PathNow)),open);
    private void MarkCase()=>TryWrite(()=>{
        _saves.KeepPaper(_papers);
        Warning("听证进度已另存。F9 可从此刻另开一份卷。");
    });
    private void ReadMark(bool backup=false)
    {
        try
        {
            var branch=_saves.ReturnToPaper(_papers,backup);
            CaseChange(()=>branch);
        }
        catch(Exception e)when(BadFile(e))
        {
            if(!backup && _saves.HasPaper(CaseWorld,true,true))
                Confirm("这页不能读取，尝试上一份听证手存吗？",()=>ReadMark(true));
            else Warning("未能恢复听证手存。"+e.Message);
        }
    }
    private void RestoreMark()
    {
        if(!_saves.HasPaper(CaseWorld))return;
        Confirm("从听证手存处另开一卷？现有意见和后续办理均保留在原卷。",()=>ReadMark());
    }
    private void CaseKey(Key key)
    {
        if(key==Key.F5)MarkCase();
        else if(key==Key.F9)RestoreMark();
        else if(_townOpen || _cityStory!="" || !PathNow.InHearing && !PathNow.IsFamily && (PathNow.ReplayingCities || PathNow.WaitingForTerms))
        {
            if(_cityStory!="" && key is Key.Left or Key.Pageup or Key.Right or Key.Pagedown)
                PageTo(_leaf+(key is Key.Left or Key.Pageup?-1:1));
            else if(_cityStory!="" && key is Key.Enter or Key.KpEnter){if(_leaf+1<_leafCount)PageTo(_leaf+1);else Back();}
        }
        else if(_casePopup && key is Key.Left or Key.Pageup or Key.Right or Key.Pagedown)
            PageTo(_leaf+(key is Key.Left or Key.Pageup?-1:1));
        else if(key==Key.Space && PathNow.InHearing && !_casePopup && !_caseMap && !PathNow.CanSign)
            BeginCaseTime();
        else if(key is Key.KpEnter or Key.Enter && !_caseMap)
        {
            if(!_casePopup){_caseAuto=false;_casePopup=PathNow.InHearing||CaseHasText();Refresh();}
            else if(_leaf+1<_leafCount)PageTo(_leaf+1);
            else if(PathNow.InHearing && PathNow.Prepared && !PathNow.CanSign)CaseGo(x=>x.Step());
        }
    }
    private void CaseClock(double elapsed)
    {
        if(!_caseAuto || !PathNow.InHearing || _casePopup || _caseMap || _zoomPlate!="")return;
        if(!PathNow.Prepared || PathNow.CanSign){_caseAuto=false;_casePopup=true;Refresh();return;}
        _caseDelta+=Math.Min(.2,elapsed)*Math.Min(PathNow.OnFloor?4:12,PathNow.Speed);
        if(_caseBar!=null)_caseBar.Size=new(Math.Min(407,407*(float)_caseDelta/1.7f),3);
        if(_caseTimer!=null && PathNow.Phase<13)
        {
            var from=ElmHearing.At(PathNow.Phase);
            var minutes=(long)((ElmHearing.At(PathNow.Phase+1)-from).TotalMinutes*Math.Clamp(_caseDelta/1.7d,0,1));
            _caseTimer.Text=from.AddMinutes(minutes).ToString("MM 月 dd 日   HH:mm");
        }
        if(_caseDelta>=1.7d)CaseGo(t=>t.Step());
    }
    private void BeginCaseTime()
    {
        if(PathNow.CanSign || !PathNow.Prepared || !PathNow.InHearing){_casePopup=true;Refresh();return;}
        _caseAuto=!_caseAuto;_caseDelta=0;Refresh();
    }
    private void MoveToTransfer()
    {
        if(!_caseThrough || PathNow.InHearing || PathNow.IsFamily || !PathNow.Cabinet().Closed)return;
        if(PathNow.ReplayingCities)return;
        _succession=PathNow.Succession();
        if(_archiveRole==Role.Oswin && PathNow.NeedsOwnSignature && !PathNow.Conditions.Delegated)
            _succession=_succession with{By=SignaturePath.Settlement};
        if(_archiveRole==Role.Ilena && !PathNow.Campaign.Retired)
            _succession=_succession with{By=SignaturePath.Delegated};
        var x=PathNow.Cabinet();
        _caseAfter=(x.Ruptured?(PathNow.Decisions.Contains("stand")?"街口的命令已经撤回。后来，兄妹只托人传递文书。":
            "两道命令都送到过。原件交了，兄妹却再没共用过一份日程。"):x.LostPower?"那道撤令还在。再有话要说，伊蕾娜须从市议会具文。":"他们还共事过一个冬天。再谈到北行的车次，各自拿出了一张地图。")+
            (x.Paid>0?$"铎林已有 {x.Paid:#,##0.##} 洛朗赔偿实收。":x.Budgeted?"铎林的赔款仍待签收。":"赔偿法已经签了，拨款却还没议。");
        PrepareAccession();
        ShowPage(Place.Transfer);
    }
    private void CaseDesk()
    {
        Art(_root,"Chamber",0,0,W,H);
        Shade(_root,0,0,W,H,new Color(Dark,.96f),new Color(Dark,.81f));
        Txt(_root,_caseLab?"同案对照    /    独立听证试演":"白榆冬赈    /    同一历史的晚年推演",16,Gold,52,27,550,36,_ui.Bold);
        Txt(_root,"铎林听证",36,Cream,50,69,388,59,_ui.Serif);
        Txt(_root,"1035 年 11 月    /    中央议会",18,Soft,270,82,503,43);
        Btn(_root,"LeaveDesk","返回",W-170,44,115,42,Back);
        float left=50,gap=24,split=Math.Clamp(W*.318f,388,552),x=left+split+gap,
            w=W-x-52,y=152,h=H-206;
        var column=Sheet(_root,new Color(Deep,.96f),Ochre,2).At(left,y,split,h);
        Txt(column,"从谁的经历看这四天",21,Gold,25,20,split-45,41,_ui.Serif);
        for(int i=0;i<5;i++)
        {
            var p=_book.Book.People[i];bool present=_caseLab||p.Id==_archiveRole;
            Btn(column,"LookAs"+i,p.Name+"    /    "+p.Position,24,78+i*55,split-48,44,()=>{
                _caseViewer=p.Id;Refresh();
            },p.Id==_caseViewer?Tone.Selected:Tone.Plain,16,present?"选择视角":"请从相应的冬赈封卷进入。",present);
        }
        Para(column,_caseLab?"独立卷可任选起点。本人复经时可以改选，须另存原卷。":"从本人的封卷进入。再走到同一场听证，沿用已交的意见。",16,Soft,26,365,split-51,h-372);
        var panel=Sheet(_root,new Color(Deep,.968f),Rule,2).At(x,y,w,h);
        if(_newCase)SetupHearing(panel,w,h);
        else SelectHearing(panel,w,h);
        Txt(_root,"本机另卷    ·    进度自动记录，F5 / F9 只存读听证。全部时间、威望和经费均为试演值。",15,Soft,52,H-46,W-102,32);
    }

    private void SetupHearing(Control panel,float w,float h)
    {
        Txt(panel,"本卷假设",23,Paper,25,18,w-54,42,_ui.Serif);
        string[] names=["当届名册","行政职权","普通副署","前案承诺","收文顺序","御前进度","系统对手","本冬缓征"];
        string[][] options=[NamesOfRoll,["主持敕令","实权相位","已失权"],["照章办理","可提异议"],
            ["另无旧诺","对白榆有约"],["议会在前","御前在前"],["本人办理","提前结束后续办"],["温和","正常","激进"],["裁定仍有效","没有有效裁定"]];
        int[] selected=[Array.IndexOf(Rolls,_conditions.Roster),_conditions.Mandate,
            _conditions.Risk?1:0,_conditions.Promised?1:0,_conditions.Reverse?1:0,_conditions.Delegated?1:0,
            _conditions.Style,_conditions.Deferral?0:1];
        for(int i=0;i<names.Length;i++)
        {
            int group=i;
            Txt(panel,names[i],16,Lichen,25,61+i*41,100,37,_ui.Bold);
            int count=options[i].Length;
            float width=(w-148)/count;
            for(int j=0;j<count;j++)
            {
                int opt=j;
                Btn(panel,$"Profile{group}_{j}",options[i][j],123+width*j,61+i*41,width-6,36,()=>{
                    selected[group]=opt;
                    _conditions=new(Rolls[selected[0]],selected[1],selected[2]>0,selected[4]>0,selected[3]>0,selected[5]>0,
                        selected[6],selected[7]==0,_conditions.Delivered);
                    Refresh();
                },j==selected[group]?Tone.Selected:Tone.Plain,count>4?14:16);
            }
        }
        Para(panel,_caseLab?"试排取千户全领。旧诺指费用核对表，争夺从两令齐收开始。":
            _play.IsDone(Role.Ilena)?"沿用本卷实领。旧诺指费用核对表，对手设置限二十城。":
            "行政尚未封卷，暂取原册 800 户。补完后新开听证可用实领数。",15,Soft,25,392,w-50,41);
        Btn(panel,"StartHear","核对委任书    ›",w-273,h-73,242,48,()=>CaseChange(()=>_papers.Create(_caseViewer,_conditions)),Tone.Primary,18);
        if(_papers.Current>0)Btn(panel,"CancelNew","回到卷架",26,h-73,138,48,Back);
    }
    private void SelectHearing(Control panel,float w,float h)
    {
        int number=_bookNumber;
        var path=_papers.Books[number-1];
        string name=_book.Person(path.Viewer).Name;
        Txt(panel,$"卷 {number}    /    {path.Note}",23,Paper,24,18,w-253,45,_ui.Serif);
        if(_papers.Books.Length>1)
            Nav(panel,w-221,24,192,number-1,_papers.Books.Length,i=>{_bookNumber=i+1;Refresh();},"SelectRoll");
        Line(panel,25,77,w-50);
        var conditions=path.Conditions;
        string[] lines=[
            $"上次读到    /    {name}    ·    "+(path.InHearing?path.Hearing().When.ToString("MM 月 dd 日  HH:mm"):"听证闭幕以后"),
            path.Phase<6?"书面意见    /    继续原来的进度":path.Phase<11?"书面意见    /    已签收，尚未宣读":"书面意见    /    已宣读",
            $"本次名册    /    {NamesOfRoll[Array.IndexOf(Rolls,conditions.Roster)]}    ·    "+new[]{"主持敕令","实权相位","已失权"}[conditions.Mandate],
            path.Parent>0?$"上册    /    卷 {path.Parent} 仍在原处。":"同一册的五份经历共用一份书面意见。"];
        for(int i=0;i<lines.Length;i++)Txt(panel,lines[i],17,i==1?Gold:Paper,25,96+47*i,w-52,42);
        var selected=_papers.Choose(number);
        if(path.ReplayingCities)
        {
            Para(panel,"伊蕾娜正在重走二十城。原始经过已经封好，新的答复还未收齐。",17,Gold,24,308,w-49,h-400);
            Btn(panel,"ContinueHear","继续伊蕾娜的应对    ›",w-305,h-74,281,50,()=>
                CaseChange(()=>selected.Update(path.Entrust(Role.Ilena)),false),Tone.Primary,17);
            Btn(panel,"NewHear","另案试排",24,h-74,170,50,()=>{_newCase=true;Refresh();});
            return;
        }
        bool reassign=!path.InHearing && !path.IsFamily && _caseViewer<=Role.Ilena && path.Attended.Contains(_caseViewer);
        bool resume=reassign || path.Viewer==_caseViewer && (path.InHearing || path.Attended.Contains(_caseViewer));
        if(path.Paper?.FirstIn==_caseViewer)
            Btn(panel,"HearFork","从签字前另存一卷",24,301,204,46,()=>{
                Confirm("按原来委任，回到交书面意见以前？原卷仍可从卷架打开。",()=>
                    CaseChange(()=>selected.Update(path.EnterAs(_caseViewer)).Fork()));
            });
        if(_saves.HasPaper(CaseWorld))Btn(panel,"ReadMark","从手动档续办",253,301,187,46,RestoreMark);
        float width=(w-68)/3;
        Btn(panel,"NewHear","另案试排",24,h-74,width,50,()=>{_newCase=true;Refresh();});
        Btn(panel,"AgainHear","从开会前回看",34+width,h-74,width,50,
            ()=>CaseChange(()=>selected.Update(path.EnterAs(_caseViewer))));
        Btn(panel,"ContinueHear",resume?"继续    ›":"进入本篇    ›",44+2*width,h-74,width,50,()=>
            CaseChange(()=>!resume?selected.Update(path.EnterAs(_caseViewer)):
                reassign && path.Viewer!=_caseViewer?selected.Update(path.Entrust(_caseViewer)):selected),Tone.Primary,18);
    }
}
