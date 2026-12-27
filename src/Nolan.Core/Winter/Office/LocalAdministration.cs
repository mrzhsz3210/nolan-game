using Nolan.Core.Finance;
using Nolan.Core.Rules;

namespace Nolan.Core.Winter.Office;

[Flags]
public enum LocalDomain { None = 0, Finance = 1, Civil = 2, Works = 4, All = Finance | Civil | Works }
public enum LocalCouncil { Sitting, Suspended, Dissolved }
public enum TakeoverKind { Limited, Emergency, LongTerm }
public enum Executive { Emperor, Princess }
public enum TaxFinding { Paid, WithinTerm, UnderReview, Unable, Unexplained, Defiance }

/// <summary>法定领域和国策领域取交集。特殊路线另给全面接管、暂停、解散等不同授权。</summary>
public sealed record LocalRights(LocalDomain Statute = LocalDomain.None, LocalDomain Focus = LocalDomain.None,
    bool Emergency = false, bool Suspend = false, bool LongTerm = false, bool Dissolve = false);

public sealed record LocalTenure(TakeoverKind Kind, LocalDomain Areas, long From, long? Until);

/// <summary>一城一份管理记录，接管不复制本城财力、工程或议席。临时接管区间含起点不含终点。</summary>
public sealed class LocalAdministration
{
    private const string Maintenance = "continuation";
    private readonly HashSet<string> _events = [];
    private int _month = -1;
    private RuleSnapshot _support;

    public LocalAdministration(string id, int loyalty, decimal maintenanceBudget = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfNegative(loyalty);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(loyalty, 100);
        Id = id;
        Loyalty = loyalty;
        _support = new RuleSession([new(Maintenance, maintenanceBudget)]).Capture();
    }

    public string Id { get; }
    public int Loyalty { get; private set; }
    public LocalRights Rights { get; private set; } = new();
    public LocalCouncil Council { get; private set; } = LocalCouncil.Sitting;
    public LocalTenure? Tenure { get; private set; }
    public long Minute => _support.CurrentMinute;
    public decimal MaintenanceLeft => _support.Balances[Maintenance];

    public void SetRights(LocalRights rights)
    {
        ArgumentNullException.ThrowIfNull(rights);
        if ((rights.Statute & ~LocalDomain.All) != 0 || (rights.Focus & ~LocalDomain.All) != 0)
            throw new ArgumentOutOfRangeException(nameof(rights));
        Rights = rights;
    }

    public bool RecordEvent(string id, int change)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (!_events.Add(id)) return false;
        Loyalty = (int)Math.Clamp((long)Loyalty + change, 0, 100);
        return true;
    }

    public bool MonthEnd(int calendarMonth, int standingChange)
    {
        if (calendarMonth <= _month) return false;
        Loyalty = Math.Clamp(Loyalty + Math.Sign(standingChange), 0, 100);
        _month = calendarMonth;
        return true;
    }

    public bool WillCooperate(bool requiredByLaw, bool documentedRefusal, int friction) =>
        !documentedRefusal && (requiredByLaw || Loyalty >= Math.Clamp(friction, 0, 100));

    public bool Begin(Executive actor, TakeoverKind kind, LocalDomain areas, long? until,
        bool suspend = false, IrenaMandate? mandate = null)
    {
        if (!CanOrder(actor, mandate) || Tenure != null || !Valid(areas)) return false;
        if (suspend && (kind != TakeoverKind.Emergency || !Rights.Suspend || Council != LocalCouncil.Sitting))
            return false;
        bool allowed = kind switch
        {
            TakeoverKind.Limited => areas != LocalDomain.All && until > Minute &&
                (Rights.Statute & Rights.Focus).HasFlag(areas),
            TakeoverKind.Emergency => Rights.Emergency && until > Minute,
            TakeoverKind.LongTerm => Rights.LongTerm && !until.HasValue && MaintenanceLeft >= 1,
            _ => false
        };
        if (!allowed) return false;
        Tenure = new(kind, areas, Minute, until);
        if (suspend) Council = LocalCouncil.Suspended;
        return true;
    }

    public bool CanAdminister(Executive actor, LocalDomain domain, bool chair = false, IrenaMandate? mandate = null) =>
        (CanOrder(actor, mandate) || actor == Executive.Princess && (mandate?.Holds(Power.Issue) ?? chair)) &&
        Valid(domain) && Tenure is { } control && control.Areas.HasFlag(domain);

    private static bool CanOrder(Executive actor, IrenaMandate? mandate) => actor switch
    {
        Executive.Emperor => mandate?.Reigned != true,
        Executive.Princess => mandate?.Holds(Power.Takeover) == true,
        _ => false
    };

    public bool Extend(Executive actor, long newExpiry, bool applicationApproved, IrenaMandate? mandate = null)
    {
        if (!CanOrder(actor, mandate) || !applicationApproved ||
            Tenure is not { Until: long old } active || newExpiry <= old) return false;
        if (active.Kind == TakeoverKind.Limited && !(Rights.Statute & Rights.Focus).HasFlag(active.Areas) ||
            active.Kind == TakeoverKind.Emergency && !Rights.Emergency) return false;
        Tenure = active with { Until = newExpiry };
        return true;
    }

    public bool DissolveCouncil(Executive actor, IrenaMandate? mandate = null)
    {
        if (!CanOrder(actor, mandate) || !Rights.Dissolve || Tenure?.Kind != TakeoverKind.LongTerm ||
            Council == LocalCouncil.Dissolved) return false;
        Council = LocalCouncil.Dissolved;
        return true;
    }

    public void AdvanceTo(long minute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minute, Minute);
        var support = RuleSession.Restore(_support);
        if (Tenure is { Kind: TakeoverKind.LongTerm } control)
        {
            // 试演维护费每三十日一点。付不起时只交还权限，不得撤销已发生的支出。
            var cost = new ActiveCost(new(Maintenance, Upkeep: 1, PeriodMinutes: 30 * AdministrativeDesk.Day), control.From);
            var charge = support.AdvanceTo(minute, [cost], SettlementOrder.GrowthFirst);
            if (charge.Failure == RuleFailure.InsufficientBalance && charge.Minute is long due)
            {
                if (!support.AdvanceTo(due - 1, [cost], SettlementOrder.GrowthFirst).Success)
                    throw new InvalidOperationException("Invalid maintenance history.");
                End();
            }
            else if (!charge.Success)
                throw new InvalidOperationException("Invalid maintenance charge.");
        }
        if (Tenure?.Until <= minute) End();
        if (!support.AdvanceTo(minute).Success) throw new InvalidOperationException("Invalid control clock.");
        _support = support.Capture();
    }

    private void End()
    {
        Tenure = null;
        if (Council == LocalCouncil.Suspended) Council = LocalCouncil.Sitting;
    }

    private static bool Valid(LocalDomain value) => value != LocalDomain.None && (value & ~LocalDomain.All) == 0;

    public static TaxFinding CheckTax(decimal due, decimal paid, long minute, long deadline,
        bool lawfulDispute = false, bool cashShort = false, bool provenRefusal = false)
    {
        Money.Require(due, nameof(due));
        Money.Require(paid, nameof(paid));
        ArgumentOutOfRangeException.ThrowIfNegative(minute);
        ArgumentOutOfRangeException.ThrowIfNegative(deadline);
        if (paid >= due) return TaxFinding.Paid;
        if (lawfulDispute) return TaxFinding.UnderReview;
        if (provenRefusal) return TaxFinding.Defiance;
        if (minute <= deadline) return TaxFinding.WithinTerm;
        return cashShort ? TaxFinding.Unable : TaxFinding.Unexplained;
    }
}
