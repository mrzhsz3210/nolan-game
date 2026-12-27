using System.Collections.Immutable;
using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public enum GoverningBasis { Decree, Limited, Executive, Cabinet }
public enum MinistryTask
{
    Routine, Process, Coordination, NationalStandard, DomesticProgramme, Procurement, CourtRecords,
    RewriteLaw, Appropriate, Takeover, CommandArmy, DecideCase
}
public enum BillKind { Ordinary, Treasury, DesignatedReform, Constitution }
public enum Filing { None, Crown, ByLeave, Government }
public enum AppointmentRoute { None, Recommend, FormalRecommendation, Nominate, Organize }
public enum AppointmentCause { Departure, NoConfidence, Reshuffle }

public sealed partial class AdministrativeDesk
{
    internal bool SpendOnDebate(int amount) => amount > 0 && Pay(amount);
}

/// <summary>1035 年冬赈复核的独立历史。任职权限取办理日，临时状态只限制能做的行动。</summary>
public sealed class WinterGovernment
{
    public static long Start => DecreeSession.At(new(1035, 12, 1)) + 9 * 60;
    public WinterGovernment(GoverningBasis basis, bool reportClause = false)
    {
        if (reportClause && basis != GoverningBasis.Cabinet) throw new ArgumentException("本对照只为责任内阁另备呈告案。");
        ChancellorTerms? terms = basis switch
        {
            GoverningBasis.Decree => null,
            GoverningBasis.Limited => Usual with { Authority = AuthorityClause.Limited },
            GoverningBasis.Executive => Usual,
            GoverningBasis.Cabinet => reportClause
                ? new(SelectionClause.Crown, AuthorityClause.Responsible, RemovalClause.Report, SuccessionClause.Interim)
                : Usual with { Authority = AuthorityClause.Responsible },
            _ => throw new ArgumentOutOfRangeException(nameof(basis))
        };
        Post = terms == null ? null : Seated(terms);
        Court = Post?.Court ?? Administration(Start, true);
        AdvanceTo(Start);
    }

    public ChancellorTenure? Post { get; }
    public DecreeSession Court { get; }
    public long Minute => Court.Minute;
    public bool Restricted => Post?.Spirit.Restraint is GovernmentRestraint.Caretaker or GovernmentRestraint.Deadlock;
    public GoverningBasis? Basis => Court.Desk.Mandate.Reigned ? null : Post is { Incumbent: true }
        ? Post.Terms.Authority switch
        {
            AuthorityClause.Limited => GoverningBasis.Limited,
            AuthorityClause.Executive => GoverningBasis.Executive,
            _ => GoverningBasis.Cabinet
        }
        : Court.Desk.Mandate.Decree ? GoverningBasis.Decree : null;

    public string Role => Basis switch
    {
        GoverningBasis.Decree => "奉敕主持",
        GoverningBasis.Limited => "有限行政宰相",
        GoverningBasis.Executive => "实权行政宰相",
        GoverningBasis.Cabinet => "责任内阁宰相",
        _ => "已经交接"
    };

    public bool Can(MinistryTask task) => Basis != null && task switch
    {
        MinistryTask.Routine => true,
        MinistryTask.Procurement or MinistryTask.CourtRecords => !Restricted,
        MinistryTask.Coordination => !Restricted && Court.Desk.Mandate.CanCoordinate("winter-review"),
        MinistryTask.Process => !Restricted && Basis != GoverningBasis.Decree,
        MinistryTask.NationalStandard => !Restricted && Basis is GoverningBasis.Executive or GoverningBasis.Cabinet,
        MinistryTask.DomesticProgramme => !Restricted && Basis == GoverningBasis.Cabinet,
        _ => false
    };

    public Filing Route(BillKind bill) => !Enum.IsDefined(bill) || Restricted || bill == BillKind.Constitution ?
        Filing.None : Basis switch
        {
            GoverningBasis.Decree or GoverningBasis.Limited => Filing.Crown,
            GoverningBasis.Executive when bill == BillKind.DesignatedReform => Filing.ByLeave,
            GoverningBasis.Executive or GoverningBasis.Cabinet => Filing.Government,
            _ => Filing.None
        };

    public AppointmentRoute Personnel => Basis switch
    {
        GoverningBasis.Decree => AppointmentRoute.Recommend,
        GoverningBasis.Limited => AppointmentRoute.FormalRecommendation,
        GoverningBasis.Executive => AppointmentRoute.Nominate,
        GoverningBasis.Cabinet => AppointmentRoute.Organize,
        _ => AppointmentRoute.None
    };

    // 上一期按 800 户各 10 洛朗实付。暂缓的是另外 200 户，原拨款和合同保留原日期。
    public ReliefAccount Paid { get; } = new ReliefAccount().Transfer(8000).Distribute(8000, 0);
    public long ContractAt { get; } = Start - 15L * Day;
    public long? OpenedInquiry { get; private set; }
    public long? LeftAt { get; private set; }
    public long? AppointedAt { get; private set; }
    public AppointmentCause? Departure { get; private set; }
    public bool BrandtInOffice => LeftAt == null;
    public bool MayAskBrandt => BrandtInOffice && Can(MinistryTask.Coordination);
    public int AuditDays => BrandtInOffice ? 4 : 6;
    public CabinetItem? Order => Court.Cabinet.Item(Agenda.Relief);

    public bool HoldBalance()
    {
        var cabinet = Court.Cabinet;
        if (!Can(MinistryTask.Coordination) || !BrandtInOffice || Order != null ||
            !cabinet.Convene(Sitting.Council, Court.Desk.Chair) ||
            !cabinet.Adopt(Proposal.LedgerFirst, true, true, true)) return false;
        // 有限版试案列明可安排核查，暂缓款项的正式署发仍须交御前。
        return Order!.Transferred ? cabinet.SignAtCourt(Agenda.Relief) : cabinet.Confirm(Agenda.Relief, true);
    }

    public bool Investigate(bool received)
    {
        if (OpenedInquiry != null || !Court.Cabinet.MayCite(Agenda.Relief, received)) return false;
        OpenedInquiry = Minute;
        return true;
    }

    internal bool VacateFinance(AppointmentCause cause)
    {
        if (!BrandtInOffice || !Enum.IsDefined(cause)) return false;
        LeftAt = Minute;
        Departure = cause;
        return true;
    }

    public bool ResignByEvent() => !Restricted && OpenedInquiry.HasValue && Order?.State == OrderState.Completed &&
        VacateFinance(AppointmentCause.Departure);

    public bool FillFinance(bool selected, bool crownAct, bool countersigned, bool confidence)
    {
        if (LeftAt == null || AppointedAt != null || !crownAct || Personnel == AppointmentRoute.None || Restricted)
            return false;
        if (Personnel == AppointmentRoute.Nominate && (!selected ||
            Post!.NeedsSignature(Instrument.FinanceMinister) && !countersigned)) return false;
        if (Personnel == AppointmentRoute.Organize && (!selected || !confidence)) return false;
        AppointedAt = Minute;
        return true;
    }

    public void AdvanceTo(long target)
    {
        if (Post == null) Court.AdvanceTo(target);
        else Post.AdvanceTo(target);
    }
}
