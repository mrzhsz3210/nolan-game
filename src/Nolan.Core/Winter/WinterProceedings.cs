using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;
using Nolan.Core.Winter.Economy;

namespace Nolan.Core.Winter;

/// <summary>晚年推演沿用一份冬赈世界的已知事实。各次推演的假设与正卷分开存放。</summary>
public sealed record HearingConditions(string Roster="full", int Mandate=0, bool Risk=false,
    bool Reverse=false, bool Promised=false, bool Delegated=false,
    int Style=1, bool Deferral=true, int Delivered=1000)
{
    internal void Check()
    {
        if(Roster is not ("full" or "absent" or "vacant" or "retired" or "mixed" or "away") || Mandate is <0 or >2 ||
           Style is <0 or >2 || Delivered is <0 or >1000)
            throw new InvalidDataException("听证试演条件不符。");
    }
}

public sealed record PetitionPaper(string Opinion, Role FirstIn, DateTime Signed, DateTime? Read,
    DateTime? Proclaimed, DateTime? Notified, int Court, int House)
{
    [JsonIgnore] public Role Author=>Role.Celestin;
}

public sealed partial record HearingPath(HearingConditions Conditions, Role Viewer)
{
    public int Phase {get;init;}
    public int Parent {get;init;}
    public string Note {get;init;}="初次听证";
    public bool Explained {get;init;}
    public bool Publish {get;init;}
    public bool Prepared {get;init;}
    public PetitionPaper? Paper {get;init;}
    public ImmutableArray<string> Decisions {get;init;}=[];
    public ImmutableArray<Role> Attended {get;init;}=[];
    public string Visit {get;init;}="";
    public int Speed {get;init;}=1;
    [JsonIgnore] public bool IsFamily => Viewer>=Role.Karla;
    [JsonIgnore] public bool InHearing=> Phase<14;
    [JsonIgnore] public bool OnFloor=> Phase is 1 or 2 or >=4 and <=12;
    [JsonIgnore] public bool CanSign=> Phase==5 && (Paper==null || Viewer==Role.Celestin);
    [JsonIgnore] public bool Sealed=>Paper?.Proclaimed!=null;
    [JsonIgnore] public bool Informed=> Phase>=13 && Paper?.Notified!=null;
    [JsonIgnore] public ElmMandate Agency=>new(Publish:Publish,Explained:Explained,FollowUp:Visit!="");
    // 玩家看见的会场与个人收到的卷宗分开。剧情送达以前绝不用历史中已知的结果填角色面板。
    public ElmHearingView Hearing(bool hall=false) => ElmHearing.Read(hall?"Hall":Viewer.ToString(),
        Math.Min(Phase,13),Paper?.Opinion??"",Conditions.Roster,Agency,Paper?.FirstIn.ToString()??"");

    public HearingPath Prepare(bool information,bool disclose)
    {
        if(Phase!=0 || Prepared)throw new InvalidOperationException("委任已经登记。");
        var authority=ElmHearing.Prepare(Agency,Agency with {Explained=information,Publish=disclose},Phase);
        return this with {Prepared=true,Explained=authority.Explained,Publish=authority.Publish};
    }
    public HearingPath SpeedTo(int rate)
    {
        if(!InHearing || rate is not (1 or 4 or 12) || OnFloor && rate>4)
            throw new InvalidOperationException("开会时限制最高速度。");
        return this with {Speed=rate};
    }
    public HearingPath Step()
    {
        if(!InHearing || !Prepared || CanSign || Phase==5 && Paper==null)
            throw new InvalidOperationException("本次等待亲自作答。");
        int next=Phase+1;
        var paper=Paper;
        if(next==11 && paper is {Read:null})paper=paper with{Read=ElmHearing.At(11)};
        if(next==12 && paper is {Proclaimed:null})
        {
            var vote=ElmHearing.Read("Hall",12,paper.Opinion,Conditions.Roster,Agency,paper.FirstIn.ToString());
            if(!vote.Quorum || vote.Court!=vote.House || vote.Court==0 ||
                vote.FinalCourt+vote.FinalHouse!=vote.Court+vote.House+1)
                throw new InvalidDataException("陈情意见不得重复计票。");
            paper=paper with{Proclaimed=ElmHearing.At(12),Court=vote.FinalCourt,House=vote.FinalHouse};
        }
        if(next==13 && paper is {Notified:null})paper=paper with{Notified=ElmHearing.At(13)};
        var seen=next==14 && !Attended.Contains(Viewer)?Attended.Add(Viewer):Attended;
        return this with {Phase=next,Paper=paper,Attended=seen};
    }
    public HearingPath Sign(string choice,bool player=true)
    {
        if(!CanSign || choice is not ("court" or "house"))throw new InvalidOperationException("此时不能再次代交。");
        var act=ElmHearing.Submit(Viewer.ToString(),choice,Paper?.Opinion??"",false,player,Agency,Phase);
        if(act.RequiresConfirmation)throw new InvalidOperationException("本人改选须确认另开历史。");
        var sheet=Paper??new PetitionPaper(act.Opinion,Viewer,ElmHearing.At(6),null,null,null,0,0);
        return this with{Phase=6,Paper=sheet};
    }
    public HearingPath EnterAs(Role who)
    {
        if(!Enum.IsDefined(who))throw new ArgumentOutOfRangeException(nameof(who));
        if(ReplayingCities)throw new InvalidOperationException("先答复尚未办结的交接条件。");
        // 已办的表决、交涉与费用绝不随视角重走一遍。
        return this with {Viewer=who,Phase=0,Speed=1};
    }
    internal HearingPath ForkAtPaper(int parent,Role who,string? replace)
    {
        if(Paper==null || parent<=0)throw new InvalidOperationException("没有可重玩的原件。");
        if(replace!=null)
        {
            if(!CanSign || who!=Role.Celestin || Viewer!=who || replace==Paper.Opinion ||
                !ElmHearing.Submit(who.ToString(),replace,Paper.Opinion,true,true,Agency,5).Fork)
                throw new InvalidOperationException("只有本人在原件处能改选。");
        }
        else if(who!=Paper.FirstIn)throw new InvalidOperationException("请回到首次提交的那一篇。");
        var fork=this with{Parent=parent,Viewer=who,Phase=5,Paper=null,Decisions=[],Attended=[],
            Note=replace==null?"重玩签收前":"家属代表改选",Visit="",Campaign=new()};
        return replace==null?fork:fork.Sign(replace);
    }
    public HearingPath Revisit(string method)
    {
        if(Phase<14 || Viewer!=Role.Celestin || Visit!="" || method is not ("letter" or "visit"))
            throw new InvalidOperationException("回访须由受托人本人安排。");
        return this with {Visit=method};
    }
    private ElmConflictInput ConflictInput()
    {
        if(!Informed)throw new InvalidOperationException("御前尚未收到正式结果。");
        return new(Paper!.Opinion=="court",Conditions.Reverse,Conditions.Promised,Conditions.Mandate,Conditions.Risk);
    }
    public ElmConflictView Cabinet()
    {
        if(IsFamily || Phase<14)throw new InvalidOperationException("此篇没有办理御前及中央政务的权限。");
        var view=WinterOffice.ElmConflict(ConflictInput(),Decisions.ToArray());
        return view.Frozen?WithCampaign(view):view;
    }
    // 散会当晚只有听证消息。家属必须翻到以后的公报，才能看到后来的各地声明。
    public ElmDeclarationView Declarations(bool readLater=false)
    {
        if(Phase<14)throw new InvalidOperationException("听证尚未结束。");
        if(IsFamily && !readLater)return ElmDeclarations.Read(0,visible:false);
        var x=WinterOffice.ElmConflict(ConflictInput(),Decisions.ToArray());
        return ElmDeclarations.Read(x.Phase,x.Promised,x.CityAction,x.CourtAccepted,x.Transferred,
            x.PublicFindings,x.Settled,true,x.CityDelivered,x.CityBroken);
    }
    public (string Date,string Notice) LaterBulletin()
    {
        if(Phase<14 || !IsFamily)throw new InvalidOperationException("请先回到散会后的个人篇。");
        var x=WinterOffice.ElmConflict(ConflictInput(),Decisions.ToArray());
        return (x.Clock,x.PublicFindings?"公报已经刊出主要认定。":
            x.Investigated?"办结消息已经收到，未见主要认定。":x.Transferred?"只看到移交消息。":
            x.Phase>=3?"各城已有公开答复。":"卷里暂时没有后续的公开消息。");
    }
    public bool ImperialReply=>!IsFamily && Phase>=14 && Cabinet().Stage is "reply" or "draft" or "signed";
    public HearingPath Entrust(Role who)
    {
        if(Phase<14 || IsFamily || ReplayingCities && who!=Role.Ilena || who is not (Role.Oswin or Role.Ilena))
            throw new InvalidOperationException("会期内不能从宫中改动议程。");
        return this with {Viewer=who};
    }
    public HearingPath Act(string id)
    {
        var view=Cabinet();
        if(WaitingForTerms || ReplayingCities)throw new InvalidOperationException("先答复交接条件。");
        if(view.Closed || !view.Choices.Any(x=>x.Id==id) ||
            view.RequiredRole(id) is var required && required!="Either" && required!=Viewer.ToString())throw new InvalidOperationException("没有这一项可办职权。");
        var changed=this with{Decisions=Decisions.Add(id)};
        _=changed.Cabinet();
        return changed;
    }
    public Transition Succession()
    {
        var x=Cabinet();
        if(!x.Closed || ReplayingCities)throw new InvalidOperationException("争议尚未处理完毕。");
        var prior=x.LostPower?PreviousPower.Withdrawn:Conditions.Mandate==1?PreviousPower.Leave:
            x.Ruptured&&!x.Partial?PreviousPower.Mandate:PreviousPower.Limited;
        // 尾声试排。单方撤令的那一次按受压亲署推演，交卷和解本身始终有效。
        var cause=Conditions.Delegated || NeedsOwnSignature?SignaturePath.Delegated:
            Decisions.Contains("stand") && Decisions.Contains("remove")?SignaturePath.Pressured:SignaturePath.Settlement;
        return WinterPressure.FinalCourse(this,new(prior,cause,true,false)
        {
            WithdrawnAt=x.LostPower?DecreeSession.At(new(1035,11,5))+18*60:null,
            Frozen=x.TakeoverAt is long at?new(at,(long)Math.Round(x.PrimaryDays*1440),(long)Math.Round(x.SecondaryDays*1440)):null
        });
    }

    internal void Check(int before)
    {
        if(Conditions==null || Phase is <0 or >14 || Parent<0 || Parent>before || string.IsNullOrWhiteSpace(Note) ||
            Note.Length>32 || Speed is not (1 or 4 or 12) || !Enum.IsDefined(Viewer) || Decisions.IsDefault ||
            Decisions.Length>96 || Decisions.Any(d=>string.IsNullOrEmpty(d)||d.Length>40) ||
            Attended.IsDefault || Attended.Any(r=>!Enum.IsDefined(r)) || Attended.Distinct().Count()!=Attended.Length ||
            Visit is not ("" or "letter" or "visit") || (Phase>0 || Paper!=null) && !Prepared ||
            Phase>=6 && Paper==null)
            throw new InvalidDataException("听证记录不符。");
        Conditions.Check();
        if(Paper!=null)
        {
            var p=Paper;
            if(p.Opinion is not ("court" or "house") || !Enum.IsDefined(p.FirstIn) || p.Signed!=ElmHearing.At(6) ||
               p.Read!=null && p.Read!=ElmHearing.At(11) || p.Proclaimed!=null && (p.Read==null || p.Proclaimed!=ElmHearing.At(12)) ||
               p.Notified!=null && (p.Proclaimed==null || p.Notified!=ElmHearing.At(13)) ||
               Phase>=11 && p.Read==null || Phase>=12 && p.Proclaimed==null || Phase>=13 && p.Notified==null)
                throw new InvalidDataException("书面意见的交付与公开时刻不符。");
            var counts=ElmHearing.Read("Hall",12,p.Opinion,Conditions.Roster,Agency,p.FirstIn.ToString());
            if(p.Court!=(Sealed?counts.FinalCourt:0) || p.House!=(Sealed?counts.FinalHouse:0))
                throw new InvalidDataException("唱票记载与本届出席册不符。");
        }
        if((Decisions.Length>0 || Attended.Length>0 || Visit!="") && Paper?.Notified==null ||
            Visit!="" && !Attended.Contains(Role.Celestin))
            throw new InvalidDataException("宣读前不能预备御前答复。");
        if(Decisions.Length>0)
        {
            var options=new ElmConflictInput(Paper!.Opinion=="court",Conditions.Reverse,Conditions.Promised,Conditions.Mandate,Conditions.Risk);
            ValidateCities(WinterOffice.ElmConflict(options,Decisions.ToArray()));
        }
        else if(Campaign==null || !Campaign.Empty)throw new InvalidDataException("听证前不能预填地方的答复。");
    }
}

/// <summary>每个冬赈世界有独立的听证卷架。原卷与改选前的存档均保留。</summary>
public sealed partial record HearingArchive(string Edition,string World,int Current,ImmutableArray<HearingPath> Books)
{
    [JsonIgnore] public HearingPath Live=>Books[Current-1];
    public static HearingArchive Empty(string edition,string world)=>new(edition,world,0,[]);
    public HearingArchive Choose(int number)=> number<=0 || number>Books.Length?
        throw new ArgumentOutOfRangeException(nameof(number)):this with{Current=number};
    public HearingArchive Create(Role who,HearingConditions options)
    {
        if(!Enum.IsDefined(who))throw new ArgumentOutOfRangeException(nameof(who));
        options.Check();
        return Append(new(options,who));
    }
    private HearingArchive Append(HearingPath next)=>this with{Books=Books.Add(next),Current=Books.Length+1};

    public HearingArchive Update(HearingPath next)
    {
        var old=Live;
        if(next.Campaign==null || !next.Campaign.Extends(old.Campaign) || !Equals(old.Conditions,next.Conditions) || old.Parent!=next.Parent || old.Prepared&&!next.Prepared ||
           old.Prepared && (old.Publish!=next.Publish || old.Explained!=next.Explained) ||
           old.Paper is {} p && (next.Paper is not {} n || p.Opinion!=n.Opinion || p.FirstIn!=n.FirstIn ||
              p.Signed!=n.Signed || p.Read!=null && p.Read!=n.Read || p.Proclaimed!=null && p.Proclaimed!=n.Proclaimed ||
              p.Notified!=null && p.Notified!=n.Notified) ||
           next.Decisions.Length<old.Decisions.Length || !old.Decisions.SequenceEqual(next.Decisions.Take(old.Decisions.Length)) ||
           old.Visit!="" && old.Visit!=next.Visit || old.Attended.Except(next.Attended).Any())
            throw new InvalidOperationException("旧卷已经有了决定。请先另开历史。");
        next.Check(Current-1);
        return this with {Books=Books.SetItem(Current-1,next)};
    }
    public HearingArchive Fork(string? replacement=null)
    {
        var role=replacement==null?Live.Viewer:Role.Celestin;
        return Append(Live.ForkAtPaper(Current,role,replacement));
    }
    // 读回较早的手动档时另放一册，避免已经发生的决议倒退。未在原册消耗任何资源。
    public HearingArchive RestoreMark(HearingMark mark)
    {
        if(mark.World!=World || mark.Edition!=Edition || mark.Book<1 || mark.Book>Books.Length ||
            mark.Path==null || mark.Path.Conditions!=Books[mark.Book-1].Conditions)
            throw new InvalidDataException("手动档来自另一场听证。");
        mark.Path.Check(mark.Book-1);
        return Append(mark.Path with {Parent=mark.Book,Note="手动档续办"});
    }
    public void Validate(string edition,string world)
    {
        if(Edition!=edition || World!=world || Books.IsDefaultOrEmpty || Current<1 || Current>Books.Length)
            throw new InvalidDataException("历史架上的卷号不符。");
        for(int i=0;i<Books.Length;i++)(Books[i]??throw new InvalidDataException("听证记录缺页。")).Check(i);
    }
}
public sealed record HearingMark(string Edition,string World,int Book,HearingPath Path);
