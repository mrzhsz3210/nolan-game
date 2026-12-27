using System.Collections.Immutable;
using Nolan.Core.Winter.Economy;

namespace Nolan.Core.Winter;

/// <summary>选定一份已生效的交接。生涯页、原始判定和同案试排不共用进度。</summary>
public sealed record LaterYears(TransferView Transfer,string Source,bool Familiar,bool JointWork,bool Broken,bool Severed,
    bool PersonalOswin,bool PersonalIlena)
{
    public long Effective=>Transfer.HandedOver && Transfer.Deed.Effective is long at?at:
        throw new InvalidOperationException("须等交接生效。");
    // 试写的相处条件。政治上的分道扬镳已经发生，谁取得皇位与此无关。
    public string Letter=>Broken || Severed && !JointWork?"apart":
        JointWork && Familiar?"visit":Familiar || JointWork?"post":"apart";

    public static LaterYears Trial(bool worked=true,bool broken=false,bool severe=false,bool late=false,bool lost=false)
    {
        var input=WinterTransfer.Original with {Prior=lost?PreviousPower.Withdrawn:PreviousPower.Limited,Late=late};
        var record=WinterTransfer.Read(input,WinterTransfer.Sample(late).Effective!.Value);
        return new(record,"同案试排",true,worked,broken,severe,false,false);
    }
}

/// <summary>国家事实、送达、个人听闻分别计时。媒介只传递交接公报。</summary>
public sealed record RoyalNotice(Role Who,long Arrived,long Learned,string Channel,string Story);
public sealed record PostState(long Minute,TransitionWorksView Works,ImmutableArray<RoyalNotice> Messages,
    bool Cameo,int PolicyMinutes)
{
    public bool Knows(Role who)=>Messages.Any(x=>x.Who==who && x.Learned<=Minute);
    public bool Arrived(Role who)=>Messages.Any(x=>x.Who==who && x.Arrived<=Minute);
    public string? CanRead(Role who)=>Knows(who)?Messages.Single(x=>x.Who==who).Story:null;
}

public static class WinterNews
{
    // 到达日按试排固定，实际知情不会早于消息抵达或国家交接。
    public static ImmutableArray<RoyalNotice> Schedule(LaterYears life,bool missed)
    {
        long at=life.Effective;
        long Hour(int day,int hour,int minute=0)=>WinterTransfer.Midnight+1440L*day+60*hour+minute;
        return [
            new(Role.Oswin,at,at,"退位书","finally"),
            new(Role.Ilena,at,at,"继位核验","ascend"),
            new(Role.Karla,Hour(0,22),missed?Hour(2,14):Hour(0,22,15),missed?"工友谈起":"印刷所夜报",missed?"karlaLate":"karlaNews"),
            new(Role.Celestin,Hour(1,8),Hour(1,9,30),"事务所谈话","celestinNews"),
            new(Role.Mathilde,Hour(3,10),Hour(3,11,45),"家中来客","mathildeNews")
        ];
    }

    public static Unlocks Eligibility(LaterYears life,int rehearsal)
    {
        if(rehearsal is <0 or >2)throw new ArgumentOutOfRangeException(nameof(rehearsal));
        const string world="eligibility-sample";
        List<Attainment> done=[
            HistoryRules.AtTransfer(world,Role.Oswin,life.Transfer,true),
            HistoryRules.AtTransfer(world,Role.Ilena,life.Transfer,true)
        ];
        if(rehearsal>0)
            foreach(var who in new[]{Role.Karla,Role.Celestin,Role.Mathilde})
                done.Add(new(who,world,true,rehearsal==2 || who!=Role.Mathilde,true,true));
        return HistoryRules.Assess(world,done);
    }

    public static PostState At(LaterYears life,long minute,bool missed=false,bool cameo=false)
    {
        if(minute<life.Effective || minute>life.Effective+1440L*90)throw new ArgumentOutOfRangeException(nameof(minute));
        var notes=Schedule(life,missed);
        return new(minute,WinterMarket.TransitionWorks(checked((int)(minute-life.Effective))),notes,
            cameo && minute>=notes[^1].Learned,0);
    }
}

public sealed partial class WinterSession
{
    public LaterYears? Later(HearingArchive? archive=null)
    {
        if(!Complete)return null;
        bool familiar=_save.Finished.Single(c=>c.Role==Role.Oswin).Orders.Any(o=>o.Scene=="yard" && o.Choice=="deputy");
        if(archive!=null && (archive.Edition!=_save.Edition || archive.World!=_save.Id))
            throw new InvalidOperationException("后日谈不能引用别卷的交接。");
        // 尚未亲历晚年时，明示按这一冬天的交办关系试写。没有去替任何一人补做交接。
        var sample=LaterYears.Trial(false) with {Familiar=familiar,Source="依本冬往来试写"};
        if(archive==null || archive.Current==0)return sample;
        archive.Validate(_save.Edition,_save.Id);
        var roll=archive.Live;
        if(roll.Decisions.IsEmpty || roll.ReplayingCities ||
            !(roll.Campaign.Retired || roll.Campaign.Acceded))return sample;
        // 重看签收的一页不影响已经办妥的交接。仅在本人已经达成的卷内核读原文。
        if(roll.InHearing || roll.IsFamily)roll=roll with{Phase=14,Viewer=Role.Oswin};
        if(roll.NeedsOwnSignature)return sample;
        var x=roll.Cabinet();
        if(!x.Closed)return sample;
        var course=roll.Succession();
        var record=WinterTransfer.Read(course,WinterTransfer.Sample(course.Late).Effective!.Value);
        bool shared=x.CityDelivered && x.Paid>0 || x.Frozen && roll.CityTable().Signed && x.Transferred;
        return new(record,$"晚年推演第 {archive.Current} 卷",familiar,shared,x.CityBroken,
            roll.Decisions.Contains("stand") || x.LostPower,roll.Campaign.Retired,roll.Campaign.Acceded);
    }

    public ImmutableArray<PastScene> Postscript(HearingArchive? archive=null)
    {
        var life=Later(archive)??throw new InvalidOperationException("共同终章尚未开启。");
        PastScene Excerpt(string key)
        {
            var tale=_pack.Book.Proceedings[key];
            return new(tale.Source,tale.Title,tale.Text,tale.Picture);
        }
        var karla=_save.Finished.Single(c=>c.Role==Role.Karla);
        string press=karla.Orders.Any(o=>o.Scene=="print" && o.Choice=="issue")?"printed":"circular";
        return [Excerpt(life.Letter),Excerpt(press),.._pack.Book.Afterword];
    }
}
