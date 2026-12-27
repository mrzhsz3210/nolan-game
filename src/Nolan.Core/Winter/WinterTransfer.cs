using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter;

/// <summary>同一份退位书。时间为本地历从年首起的模拟分钟。核验包括文书真伪和继承顺位。</summary>
public sealed record RoyalDeed(long Stated, long? Signed=null, long? Sealed=null, long? Checked=null,
    long? Registered=null, bool Personal=true, bool OrderVerified=true)
{
    public long? Binding => Personal && OrderVerified && Stated>=0 && Signed is >=0 && Sealed>=Signed &&
        Checked>=Sealed && Registered>=Checked ? Registered : null;
    public long? Effective => Binding is {} filed ? Math.Max(Stated,filed) : null;

    public RoyalDeed At(long minute)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minute);
        return this with { Signed=Signed<=minute?Signed:null,Sealed=Sealed<=minute?Sealed:null,
            Checked=Checked<=minute?Checked:null,Registered=Registered<=minute?Registered:null };
    }
}

public enum PreviousPower { Mandate, Limited, Withdrawn, Leave, Interim, Retain, Dismissed, Caretaker }
public enum SignaturePath { Free, Settlement, Pressured, Delegated }
public sealed record SuspendedWork(long TakenOver,long FirstMinutes,long SecondMinutes);
public sealed record Transition(PreviousPower Prior, SignaturePath By, bool Imperial, bool Late)
{
    public long? WithdrawnAt {get;init;}
    public SuspendedWork? Frozen {get;init;}
    public FinalBalance? Balance {get;init;}
    public bool? Offered {get;init;}
    public bool? DocumentedVoluntary {get;init;}
    public bool Voluntary => DocumentedVoluntary ?? Balance?.Voluntary(Offered) ?? By!=SignaturePath.Pressured;
    public bool AwaitingOffer => Balance?.Close == true && !Offered.HasValue && !DocumentedVoluntary.HasValue &&
        By!=SignaturePath.Delegated;
}
public sealed record TransferView(RoyalDeed Deed, long Minute, bool OswinActs, bool IlenaActs,
    bool PersonalRetirement, bool LostEarlier, bool InNameOnly, bool KeepsPost, bool Acting,
    string Ruling, string Consequence, string[] TrustCaptions)
{
    public bool HandedOver => Deed.Effective<=Minute;
    public bool RetainsEligibility => HandedOver && !LostEarlier && !InNameOnly;
    public bool LockedAfterSignature => Deed.Personal && Deed.Signed.HasValue;
    public bool Voluntary {get;init;}
    public bool PressureEnded => HandedOver;
    public int Pressure => Burden.Value;
    public int PressureFloor => Burden.Limit.Floor;
    public required RoyalPressure Burden {get;init;}
}

public static class WinterTransfer
{
    public static readonly Transition Original = new(PreviousPower.Mandate,SignaturePath.Free,true,false);
    public static readonly DateOnly TransferDay = new(1036,12,12);
    public static readonly long Midnight=DecreeSession.At(TransferDay);
    public static long Time(int hour,int minute=0)=>Midnight+hour*60L+minute;
    public static string Clock(long when)=>TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(when%1440)).ToString("HH:mm");
    public static RoyalDeed Sample(bool late=false) =>
        new(Time(21),Time(20,30),Time(20,30),Time(20,40),late?Time(21,10):Time(20,50));

    // 当日只记实际发生的文件。主动和被迫共用法定程序，是否谈过条件、是否本人游玩另查。
    public static TransferView Read(Transition input,long minute,RoyalDeed? document=null)
    {
        if(!input.Imperial || !Enum.IsDefined(input.Prior)||!Enum.IsDefined(input.By) || minute<Midnight || minute>=Midnight+1440 ||
            input.WithdrawnAt.HasValue && input.Prior!=PreviousPower.Withdrawn ||
            input.Frozen is {} old && (old.TakenOver<0 || old.TakenOver>=Midnight || old.FirstMinutes is <0 or >=172800 || old.SecondMinutes is <0 or >=129600))
            throw new ArgumentException("应在试演的交接日中选择有效情景。");
        var deed=(document??Sample(input.Late)).At(minute);
        bool done=deed.Effective<=minute;
        long asOf=done?deed.Effective!.Value:minute;
        bool minister=input.Prior>=PreviousPower.Leave;
        ChancellorTenure? post=null;
        DecreeSession court;
        if(minister)
        {
            var succession=input.Prior switch {
                PreviousPower.Interim=>SuccessionClause.Interim,PreviousPower.Retain=>SuccessionClause.Both,
                _=>SuccessionClause.Leave
            };
            post=Seated(Usual with {Succession=succession,
                Authority=input.Prior==PreviousPower.Caretaker?AuthorityClause.Responsible:AuthorityClause.Executive});
            court=post.Court;
            if(input.Prior==PreviousPower.Dismissed)
            {
                post.AdvanceTo(Midnight-1440);
                if(!post.ProposeDismissal(true)||!post.Confirm(true)||!post.OrderDismissal(Midnight-180))
                    throw new InvalidOperationException("未能完成罢免手续。");
            }
            post.AdvanceTo(asOf);
            if(done && !post.Succeed(true,input.Imperial))
                throw new InvalidOperationException("相位交接被阻止。");
        }
        else
        {
            court=WinterOffice.EveOfTransfer(input.Prior,Midnight,input.WithdrawnAt);
            court.AdvanceTo(asOf);
            if(done)court.Accede(Power.All);
        }
        bool dismissed=court.LostAt.HasValue;
        bool canAct=!done && (!deed.Personal || deed.Signed==null);
        string ruling=done?$"{Clock(asOf)}  奥斯温卸任，伊蕾娜同时继位。两篇均只读。":
            deed.Binding!=null?"已登记，有拘束力。仍须等到文书所载时刻。":
            !deed.Personal || deed.Signed==null?"退位书尚缺奥斯温亲署。":
            deed.Sealed==null?"已有签字，尚未用玺。":
            !deed.OrderVerified || deed.Checked==null?"等待帝国法院核实文书和继承顺位。":
            "尚缺中央议会登记。即使文书时刻已到，仍未交接。";
        string prior=input.Prior switch
        {
            PreviousPower.Mandate=>"敕令授权一直有效。",
            PreviousPower.Limited=>"部分限权，主持权保留。",
            PreviousPower.Withdrawn when input.WithdrawnAt.HasValue=>"听证前已全撤敕令，失权记录保留。",
            PreviousPower.Withdrawn=>"前夜全撤敕令，失权记录保留。",
            PreviousPower.Dismissed=>"罢免已于前夜生效，失权记录保留。",
            PreviousPower.Caretaker=>"政府处于看守期，尚无罢免令。",
            _=>"宰相仍在任。"
        };
        string next=post==null?"未设相。":dismissed?"先前解职不撤销。":
            !post.Incumbent?"即位卸任宰相，属正常交接。":
            post.TransferAt!=null?"过渡兼任。期满交接在幕后继续。":"依法继续兼相。";
        string result=!done?prior:prior+next+"新君握有实权。";
        return new(deed,minute,canAct,canAct,done&&input.By!=SignaturePath.Delegated,dismissed,false,
            post?.Incumbent==true,!done&&input.Prior==PreviousPower.Caretaker,ruling,result,
            done?["中央议会    忠诚","中央行政部门    忠诚"]:[])
        {
            Voluntary=input.Voluntary,
            Burden=WinterPressure.BeforeSignature(input).AdvanceTo(asOf).Settle(deed)
        };
    }
}
