using System.Collections.Immutable;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

public enum CrewOwner { Private, Municipal, Imperial, Engineers }
public enum WorksKind { Rail, Housing, Irrigation }
public enum SitePhase { Underway, AwaitingInspection, Accepted }
public sealed record Contractor(string Id, string District, CrewOwner Owner, WorksKind Specialty,
    decimal DailyCapacity, decimal PrivateUse = 0);
public readonly record struct ContractBill(decimal Central, decimal Local)
{
    public decimal Total => Central + Local;
    public static ContractBill operator +(ContractBill a, ContractBill b) => new(a.Central + b.Central, a.Local + b.Local);
}
public sealed record WorksBid(string Id, WorksKind Kind, string District, string Unit, decimal Reserved,
    decimal Work, ContractBill Start, ContractBill Delivery, ContractBill Acceptance,
    decimal DailyHolding, bool IndependentUse, bool UnionTerms = false);

/// <summary>资源都是这一段能投入的实际工作量，只有施工能力受适用的科技提速。</summary>
public readonly record struct SiteInputs(decimal Labor, decimal Materials, decimal Transport,
    bool Permit = true, bool Funding = true)
{
    public decimal Limit => Permit && Funding
        ? Math.Min(Nonnegative(Labor), Math.Min(Nonnegative(Materials), Nonnegative(Transport))) : 0;
}

public sealed record WorkSection(WorksBid Terms, SitePhase Phase = SitePhase.Underway, decimal CompletedNumerator = 0,
    decimal RepairNumerator = 0, decimal Paid = 0, decimal Holding = 0, decimal HeldMinutes = 0)
{
    // 工作量用“单位 × 每日分钟数”累计，避免逐分钟推进因循环小数而少做最后一步。
    public decimal Completed => CompletedNumerator / Academy.DayMinutes;
    public decimal Repair => RepairNumerator / Academy.DayMinutes;
    // 已修复的工程量用于核算工日。待修量和新建量仍单独决定交付进度。
    public decimal RepairedNumerator { get; init; }
    public decimal Repaired => RepairedNumerator / Academy.DayMinutes;
    public decimal Remaining => RemainingNumerator / Academy.DayMinutes;
    internal decimal RemainingNumerator => Terms.Work * Academy.DayMinutes - CompletedNumerator + RepairNumerator;
    public bool Available => Phase == SitePhase.Accepted && Terms.IndependentUse;
    public decimal Reserved => Phase == SitePhase.Accepted ? 0 : Terms.Reserved;
}

/// <summary>国家工程按工段占用同一份名录和两级资金。普通地方工程沿用 OperationSession。</summary>
public sealed record WorksOffice
{
    public ImmutableDictionary<string, Contractor> Units { get; private init; }
    public ImmutableDictionary<string, WorkSection> Sections { get; private init; }
    public JointFunding Funding { get; private init; }

    public WorksOffice(IEnumerable<Contractor> units, JointFunding funding)
    {
        Units = units.ToImmutableDictionary(x => x.Id);
        foreach (var unit in Units.Values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(unit.Id);
            if (unit.DailyCapacity <= 0 || unit.PrivateUse < 0 || unit.PrivateUse > unit.DailyCapacity)
                throw new ArgumentException("Invalid construction capacity.");
        }
        Funding = funding;
        Sections = ImmutableDictionary<string, WorkSection>.Empty;
    }

    public decimal Free(string id) => Units[id].DailyCapacity - Units[id].PrivateUse
        - Sections.Values.Where(site => site.Terms.Unit == id).Sum(site => site.Reserved);

    /// <summary>按新建和实际修复的累计工作量折算整班。工会条款须已谈成才改变按日工资。</summary>
    public (string OrderCity, WorkRoll Roll) AllocateWork(string id, int workers, int eligible, decimal daysPerUnit,
        decimal dailyPay, decimal negotiatedPay, bool agreement)
    {
        var site = Sections[id];
        var crew = Units[site.Terms.Unit];
        var rate = site.Terms.UnionTerms && agreement ? negotiatedPay : dailyPay;
        var worked = site.CompletedNumerator + site.RepairedNumerator;
        var days = checked((int)decimal.Floor(worked * Nonnegative(daysPerUnit) / Academy.DayMinutes));
        return (crew.District, WorkRoll.Assign(workers, 0, days, eligible, rate));
    }

    public bool Eligible(WorksBid bid, bool localConsent, bool militaryOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bid.Id);
        Amounts(bid.Start.Central, bid.Start.Local, bid.Delivery.Central, bid.Delivery.Local,
            bid.Acceptance.Central, bid.Acceptance.Local, bid.DailyHolding);
        if (bid.Work <= 0 || bid.Reserved <= 0 || Sections.ContainsKey(bid.Id) ||
            !Units.TryGetValue(bid.Unit, out var unit) || bid.Reserved > Free(bid.Unit) ||
            unit.Specialty != bid.Kind || unit.Owner == CrewOwner.Engineers && !militaryOrder)
            return false;
        var total = bid.Start + bid.Delivery + bid.Acceptance;
        return (localConsent || total.Local == 0) && total.Central <= Funding.Central.Budget &&
            total.Local <= Funding.Local.Budget && Funding.TryStart(bid.Start.Central, bid.Start.Local, localConsent, out _);
    }

    public WorksOffice Award(WorksBid bid, bool authorized, bool localConsent, bool militaryOrder = false)
    {
        if (!authorized || !Eligible(bid, localConsent, militaryOrder)
            || !Funding.TryStart(bid.Start.Central, bid.Start.Local, localConsent, out var paid))
            throw new InvalidOperationException("Contract not ready.");
        var site = new WorkSection(bid, Paid: bid.Start.Total);
        // 后续里程碑占住预算授权，现金仍由两级账户各自保管。
        var reserve = bid.Delivery + bid.Acceptance;
        return this with
        {
            Sections = Sections.Add(bid.Id, site),
            Funding = new(paid.Central with { Budget = paid.Central.Budget - reserve.Central },
                          paid.Local with { Budget = paid.Local.Budget - reserve.Local })
        };
    }

    public WorksOffice Damage(string id, decimal amount)
    {
        var site = Sections[id];
        if (site.Phase != SitePhase.Underway || amount <= 0 || site.Repair + amount > site.Completed)
            throw new InvalidOperationException("Invalid additional repair.");
        return this with { Sections = Sections.SetItem(id, site with
            { RepairNumerator = site.RepairNumerator + amount * Academy.DayMinutes }) };
    }

    public WorksOffice Work(string id, long minutes, SiteInputs inputs, Discovery research = default)
    {
        var site = Sections[id];
        if (site.Phase != SitePhase.Underway) throw new InvalidOperationException("Section already delivered.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minutes);
        var capacity = site.Reserved * minutes * (1 + research.Validate().Construction);
        var work = Math.Min(site.RemainingNumerator, Math.Min(capacity, inputs.Limit * Academy.DayMinutes));
        if (work == 0)
        {
            var elapsed = site.HeldMinutes + minutes;
            var expense = Post(elapsed * site.Terms.DailyHolding / Academy.DayMinutes);
            var due = expense - site.Holding;
            var retained = Funding.Central.Due(due);
            site = site with { Holding = expense, HeldMinutes = elapsed, Paid = site.Paid + due - (retained.Payable - Funding.Central.Payable) };
            return this with { Sections = Sections.SetItem(id, site), Funding = Funding with { Central = retained } };
        }

        var fixedWork = Math.Min(work, site.RepairNumerator);
        site = site with
        {
            RepairNumerator = site.RepairNumerator - fixedWork,
            RepairedNumerator = site.RepairedNumerator + fixedWork,
            CompletedNumerator = site.CompletedNumerator + work - fixedWork
        };
        var state = this with { Sections = Sections.SetItem(id, site) };
        return site.Remaining > 0 ? state : state.PayMilestone(id, SitePhase.AwaitingInspection, site.Terms.Delivery);
    }

    public WorksOffice Inspect(string id, bool passed)
    {
        var site = Sections[id];
        if (site.Phase != SitePhase.AwaitingInspection) throw new InvalidOperationException("Inspection unavailable.");
        return passed ? PayMilestone(id, SitePhase.Accepted, site.Terms.Acceptance) : this;
    }

    public bool UsableRoute(IEnumerable<string> required)
    {
        string[] ids = [.. required.Distinct()];
        return ids.Length > 0 && ids.All(id => Sections.TryGetValue(id, out var part) && part.Phase == SitePhase.Accepted);
    }

    private WorksOffice PayMilestone(string id, SitePhase phase, ContractBill bill)
    {
        var site = Sections[id];
        var national = (Funding.Central with { Budget = Funding.Central.Budget + bill.Central }).Due(bill.Central);
        var local = (Funding.Local with { Budget = Funding.Local.Budget + bill.Local }).Due(bill.Local);
        decimal unpaid = national.Payable - Funding.Central.Payable + local.Payable - Funding.Local.Payable;
        return this with
        {
            Sections = Sections.SetItem(id, site with { Phase = phase, Paid = site.Paid + bill.Total - unpaid }),
            Funding = new(national, local)
        };
    }
}
