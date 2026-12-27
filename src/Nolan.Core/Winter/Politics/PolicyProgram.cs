using System.Collections.Immutable;
using Nolan.Core.Rules;

namespace Nolan.Core.Winter.Politics;

/// <summary>切片中的国策标识。工期和排表由调用方分别给出。</summary>
public static class PolicyIds
{
    public const string Mandate = "mandate", Works = "public-works", Bank = "bank", Academy = "academy",
        Prosperity = "golden-age", Inspector = "inspectorate", Suffrage = "suffrage", BanPowers = "party-act",
        Abdication = "abdication", Horizon = "horizon";
}

public sealed record Focus(string Id, string Name, long WorkMinutes, bool EventOnly = false)
{
    public ImmutableArray<string> Requires { get; init; } = [];
    public ImmutableArray<string> Excludes { get; init; } = [];

    internal void Check()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(Name);
        if (WorkMinutes <= 0 || WorkMinutes > long.MaxValue / 2 || Requires.IsDefault || Excludes.IsDefault ||
            Requires.Concat(Excludes).Any(string.IsNullOrWhiteSpace) || Requires.Contains(Id) || Excludes.Contains(Id))
            throw new ArgumentException("Invalid focus definition.");
    }
}

/// <summary>进度以半分钟计。升位、暂停和跨日恢复保留最后半分钟。</summary>
public sealed record FocusWork(Focus Focus, long HalfMinutes = 0)
{
    public long Remaining => checked(2 * Focus.WorkMinutes - HalfMinutes);
    public decimal CompletedDays => HalfMinutes / (2m * PolicyProgram.Day);
    internal long MinutesUntilDone(bool primary) => primary ? (Remaining + 1) / 2 : Remaining;
    internal FocusWork Work(long minutes, bool primary) => this with
    {
        HalfMinutes = HalfMinutes + Math.Min(Remaining, checked(minutes * (primary ? 2 : 1)))
    };
}

public enum Urgency { LockedEnding, RequiredStory, DatedStory, EssentialSupply, Other }
public sealed record Intervention(FocusWork Work, Urgency Urgency, long StartMinute, long? Deadline);
public sealed record PoliticalRates(decimal InitialPoints, decimal Cap, decimal Growth, decimal PrimaryCost,
    decimal SecondaryCost, int InitialStress, int MandateRelief, int DelegationRelief);
public sealed record StressChange(string Source, long Minute, int Before, int After);

/// <summary>
/// 公开指令返回新状态。外部保存原值即可回退，完整进度不直接交给人物查询。
/// 政治点由通用账本按日结算，试算采用午夜结清经过区间、先增长后扣当时在办槽的费用。
/// </summary>
public sealed record PolicyProgram
{
    public const long Day = 1440;
    private const string PointsAccount = "political";
    private PoliticalRates Rates { get; init; }
    private RuleSnapshot Ledger { get; init; }
    public long Minute => Ledger.CurrentMinute;
    public decimal Points => Ledger.Balances[PointsAccount];
    public int Stress { get; private init; }
    // 1028 年这组持续责任在首次授权及每次实际交办后重核。撤回一项签批权不能倒推开局积案。
    public PressureLimit PressureLimit => Abdicated ? WinterPressure.Released :
        _responsibility ?? WinterPressure.Opening(Completed.ContainsKey(PolicyIds.Mandate), Delegated.Count);
    private PressureLimit? _responsibility { get; init; }
    public ImmutableArray<StressChange> StressHistory { get; private init; } = [];
    public bool Mandated { get; private init; }
    public bool Abdicated => Completed.ContainsKey(PolicyIds.Abdication);
    public bool CanGovern => !Abdicated && !Terminal;
    public bool Terminal { get; private init; }
    public ImmutableArray<Focus> EndingChain { get; private init; } = [];
    public bool ReformBranch { get; private init; }
    public bool AbdicationAvailable { get; private init; }
    public bool Authorized => CanGovern && Mandated;
    public FocusWork? Primary { get; private init; }
    public FocusWork? Secondary { get; private init; }
    public FocusWork? Forced { get; private init; }
    public ImmutableArray<Intervention> Crises { get; private init; } = [];
    public Intervention? ActiveCrisis => Crises.IsEmpty ? null : Crises[0];
    public ImmutableHashSet<string> Suspended { get; private init; } = [];
    public FocusWork? RunningFirst => ActiveCrisis?.Work ?? (CanGovern ? Forced ?? Active(Primary) : null);
    public FocusWork? RunningSecond => ActiveCrisis == null && Authorized ? Active(Secondary) : null;
    public ImmutableDictionary<string, long> Completed { get; private init; } = ImmutableDictionary<string, long>.Empty;
    public ImmutableHashSet<string> Closed { get; private init; } = [];
    public ImmutableHashSet<string> Reminders { get; private init; } = [];
    public ImmutableHashSet<string> Delegated { get; private init; } = [];
    private FocusWork? Active(FocusWork? slot) => slot == null || Suspended.Contains(slot.Focus.Id) ? null : slot;

    public PolicyProgram(PoliticalRates rates)
    {
        ArgumentNullException.ThrowIfNull(rates);
        if (rates.PrimaryCost < 0 || rates.SecondaryCost < 0 || rates.InitialStress < 0 ||
            rates.MandateRelief < 0 || rates.DelegationRelief < 0)
            throw new ArgumentOutOfRangeException(nameof(rates));
        Ledger = new RuleSession([new(PointsAccount, rates.InitialPoints, rates.Cap, rates.Growth, Day)]).Capture();
        Rates = rates;
        Stress = rates.InitialStress;
    }

    public PolicyProgram Spend(decimal cost)
    {
        RequireGovernance();
        ArgumentOutOfRangeException.ThrowIfNegative(cost);
        var account = RuleSession.Restore(Ledger);
        if (!account.Apply(new() { Costs = [new(PointsAccount, cost)] }).Success)
            throw new InvalidOperationException("Not enough political points.");
        return this with { Ledger = account.Capture() };
    }

    /// <summary>国家精神、法律等已经合并的有效上限及自然增量。改变上限不发收入。</summary>
    public PolicyProgram AdjustGrowth(decimal growth, decimal cap)
    {
        RequireGovernance();
        ArgumentOutOfRangeException.ThrowIfNegative(growth);
        ArgumentOutOfRangeException.ThrowIfNegative(cap);
        return this with { Rates = Rates with { Growth = growth, Cap = cap } };
    }

    public PolicyProgram Delegate(string caseId, bool transferable)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        if (!Authorized || !transferable)
            throw new InvalidOperationException("This matter cannot be delegated.");
        return Delegated.Contains(caseId) ? this :
            (this with { Delegated = Delegated.Add(caseId) }).ChangeStress("delegation/" + caseId, -Rates.DelegationRelief);
    }

    public PolicyProgram StressEvent(string eventId, int amount)
    {
        RequireGovernance();
        ArgumentException.ThrowIfNullOrWhiteSpace(eventId);
        return ChangeStress("event/" + eventId, amount);
    }

    public PolicyProgram ReassignWork(string id, CrownDuties duties)
    {
        RequireGovernance();
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        string key = "responsibility/" + id;
        if (StressHistory.Any(e => e.Source == key)) return this;
        return (this with { _responsibility = duties.Limit }).ChangeStress(key, 0);
    }

    private PolicyProgram ChangeStress(string source, int amount)
    {
        if (StressHistory.Any(e => e.Source == source))
            return this;
        int floor = _responsibility == null ? Math.Min(Rates.InitialStress, PressureLimit.Floor) : PressureLimit.Floor;
        int value = Abdicated ? 0 : (int)Math.Clamp((long)Stress + amount, floor, 100L);
        return this with
        {
            Stress = value, StressHistory = StressHistory.Add(new(source, Minute, Stress, value))
        };
    }

    /// <summary>当前连续高压的分钟数。低于阈值即中断，单次触顶没有持续时长，也不替代后续剧情。</summary>
    public long TimeUnderPressure(int threshold)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(threshold);
        if (Stress < threshold)
            return 0;
        for (int i = StressHistory.Length - 1; i >= 0; i--)
            if (StressHistory[i].Before < threshold)
                return Minute - StressHistory[i].Minute;
        return Minute;
    }

    public PolicyProgram OpenReform()
    {
        RequireGovernance();
        if (!Completed.ContainsKey(PolicyIds.Prosperity))
            throw new InvalidOperationException("Reforms need the prosperity event.");
        return this with { ReformBranch = true };
    }

    /// <summary>
    /// 只接收另一层核准并到达生效时刻的完全收权或恢复命令。
    /// 部分限权不影响第二槽。交接本身不重复发放授权收益。
    /// </summary>
    public PolicyProgram ChangeMandate(bool granted, bool politicalEvent)
    {
        RequireGovernance();
        if (!politicalEvent || !Completed.ContainsKey(PolicyIds.Mandate))
            throw new InvalidOperationException("No political event allows changing the decree.");
        return (this with { Mandated = granted }).Promote();
    }

    public PolicyProgram Start(Focus node, bool byEvent = false)
    {
        ValidateNode(node);
        if (ActiveCrisis != null || (node.EventOnly && !byEvent) || node.Id == PolicyIds.Abdication)
            throw new InvalidOperationException("Not selectable from the current tree.");
        if (Primary == null && Forced == null)
            return this with { Primary = new(node) };
        if (Authorized && Secondary == null)
            return this with { Secondary = new(node) };
        throw new InvalidOperationException("No open slot.");
    }

    public PolicyProgram Cancel(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        RequireGovernance();
        if (ActiveCrisis != null || id == PolicyIds.Mandate)
            throw new InvalidOperationException("A required policy or a frozen slot cannot be cancelled.");
        if (Primary?.Focus.Id == id && Forced == null)
            return (this with { Primary = null, Suspended = Suspended.Remove(id) }).Promote();
        if (Authorized && Secondary?.Focus.Id == id)
            return this with { Secondary = null, Suspended = Suspended.Remove(id) };
        throw new InvalidOperationException("No cancellable policy.");
    }

    /// <summary>剧本暂停占着原槽并保存进度。普通国策主动换掉时走 Cancel。</summary>
    public PolicyProgram PauseByEvent(string id, bool paused)
    {
        RequireGovernance();
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (Primary?.Focus.Id != id && Secondary?.Focus.Id != id)
            throw new InvalidOperationException("No ordinary policy in that slot.");
        return this with { Suspended = paused ? Suspended.Add(id) : Suspended.Remove(id) };
    }

    public PolicyProgram ChangeWorkByEvent(string id, long minutes)
    {
        RequireGovernance();
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (ActiveCrisis != null || (Primary?.Focus.Id != id && Secondary?.Focus.Id != id))
            throw new InvalidOperationException("The requested regular policy is not on the current tree.");
        bool primary = Primary?.Focus.Id == id;
        var slot = primary ? Primary! : Secondary!;
        long next = (long)Math.Clamp(slot.HalfMinutes + 2m * minutes, 0m, 2m * slot.Focus.WorkMinutes);
        FocusWork? changed = next == 2 * slot.Focus.WorkMinutes ? null : slot with { HalfMinutes = next };
        var state = primary ? this with { Primary = changed } : this with { Secondary = changed };
        return changed == null ? state.Complete(slot.Focus).Promote() : state;
    }

    public PolicyProgram CompleteByEvent(Focus node)
    {
        if (Completed.ContainsKey(node.Id))
            return this;
        RequireGovernance();
        if (ActiveCrisis != null || node.Id == PolicyIds.Abdication)
            throw new InvalidOperationException("Cannot grant a regular focus during a takeover or grant an ending.");
        if (Forced?.Focus.Id == node.Id)
            return (this with { Forced = null }).Complete(Forced.Focus).Promote();
        if (Primary?.Focus.Id == node.Id || Secondary?.Focus.Id == node.Id)
            return ChangeWorkByEvent(node.Id, long.MaxValue);
        ValidateNode(node);
        return Complete(node);
    }

    public PolicyProgram Insert(Focus node)
    {
        ValidateNode(node);
        if (Forced != null || ActiveCrisis != null || node.Id == PolicyIds.Abdication)
            throw new InvalidOperationException("The primary slot is already reserved.");
        return this with { Forced = new(node) };
    }

    public PolicyProgram Miss(Focus node)
    {
        ValidateNode(node);
        if (!node.EventOnly)
            throw new InvalidOperationException("Only a limited event can expire.");
        return this with { Closed = Closed.Add(node.Id) };
    }

    public PolicyProgram EnsureCore(Focus node, bool immediate = false)
    {
        if (node.Id is not (PolicyIds.Works or PolicyIds.Bank or PolicyIds.Academy))
            throw new InvalidOperationException("Only core facilities have this safeguard.");
        if (immediate)
            return CompleteByEvent(node);
        if (Completed.ContainsKey(node.Id) || InProgress(node.Id))
            return this;
        ValidateNode(node);
        return Reminders.Contains(node.Id)
            ? Insert(node)
            : this with { Reminders = Reminders.Add(node.Id) };
    }

    /// <summary>只接收已经按来源和严重度判定应接管的事项。被打断的国策本身保留，无需重建原树。</summary>
    public PolicyProgram TakeOver(Focus node, Urgency urgency, long? deadline = null)
    {
        ValidateNode(node);
        if (!Enum.IsDefined(urgency) || deadline < Minute || node.Id == PolicyIds.Abdication && urgency != Urgency.LockedEnding)
            throw new ArgumentException("Invalid intervention.");
        var added = new Intervention(new(node), urgency, Minute, deadline);
        // 已开始的必经剧情不被同级事项打断。其他事项按期限、发生时点和固定标识排序。
        var prior = ActiveCrisis;
        var all = Crises.Add(added).OrderBy(item => item.Urgency)
            .ThenBy(item => item.Urgency == Urgency.RequiredStory && item == prior ? 0 : 1)
            .ThenBy(item => item.Deadline ?? long.MaxValue)
            .ThenBy(item => item.StartMinute).ThenBy(item => item.Work.Focus.Id, StringComparer.Ordinal)
            .ToImmutableArray();
        return this with { Crises = all, Terminal = urgency == Urgency.LockedEnding };
    }

    public PolicyProgram WithdrawResolvedCrisis(string id)
    {
        RequireGovernance();
        var item = Crises.Single(c => c.Work.Focus.Id == id);
        if (item.Urgency is Urgency.RequiredStory or Urgency.DatedStory)
            throw new InvalidOperationException("Required story must really occur.");
        return this with { Crises = Crises.Remove(item) };
    }

    /// <summary>只供已锁定的政治终局排入整条强制路线。原树不复工。</summary>
    internal PolicyProgram ChainEnding(ImmutableArray<Focus> nodes)
    {
        if (!Terminal || Abdicated || !Crises.IsEmpty || nodes.IsDefaultOrEmpty ||
            nodes.Select(n => n.Id).Distinct().Count() != nodes.Length)
            throw new InvalidOperationException("Not awaiting a forced ending sequence.");
        foreach (var item in nodes)
        {
            item.Check();
            if (Completed.ContainsKey(item.Id) || InProgress(item.Id) || !item.EventOnly)
                throw new InvalidOperationException("Ineligible ending focus.");
        }
        return this with
        {
            Crises = [new(new(nodes[0]), Urgency.LockedEnding, Minute, null)],
            EndingChain = nodes.RemoveAt(0)
        };
    }

    public PolicyProgram OpenAbdication(bool finalEvent)
    {
        RequireGovernance();
        return finalEvent && Completed.ContainsKey(PolicyIds.Mandate)
            ? this with { AbdicationAvailable = true }
            : throw new InvalidOperationException("The final event has not occurred.");
    }

    public PolicyProgram AdvanceTo(long target)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(target, Minute);
        var state = this;
        while (state.Minute < target)
        {
            var a = state.RunningFirst;
            var b = state.RunningSecond;
            var span = Math.Min(target - state.Minute, Math.Min(a?.MinutesUntilDone(true) ?? long.MaxValue,
                b?.MinutesUntilDone(false) ?? long.MaxValue));
            var ledger = RuleSession.Restore(state.Ledger);
            List<ActiveCost> charges = [];
            if (a != null)
                charges.Add(new(new(PointsAccount, Upkeep: Rates.PrimaryCost, PeriodMinutes: Day), 0));
            if (b != null)
                charges.Add(new(new(PointsAccount, Upkeep: Rates.SecondaryCost, PeriodMinutes: Day), 0));
            var effects = new RuleContext(resources: [new(PointsAccount, Rates.Growth, Rates.Cap)]);
            if (!ledger.AdvanceTo(state.Minute + span, [.. charges], SettlementOrder.GrowthFirst, effects).Success)
                throw new InvalidOperationException("Daily policy cost is not covered.");
            state = state with { Ledger = ledger.Capture() };
            state = state.AdvanceSlots(a?.Work(span, true), b?.Work(span, false));
        }
        return state;
    }

    private PolicyProgram AdvanceSlots(FocusWork? first, FocusWork? second)
    {
        var next = this;
        if (ActiveCrisis is { } crisis)
        {
            if (first!.Remaining > 0)
                return this with { Crises = Crises.SetItem(0, crisis with { Work = first }) };
            // 终局只保留原树供回看。排队的其他危机不能在结局之后重启治理。
            next = this with { Crises = Terminal ? [] : Crises.RemoveAt(0) };
            next = next.Complete(first.Focus);
            return next.EndingChain.IsEmpty ? next.Promote() : next.ChainEnding(next.EndingChain);
        }
        if (first != null)
        {
            var work = first.Remaining == 0 ? null : first;
            next = Forced == null ? next with { Primary = work } : next with { Forced = work };
            if (work == null)
                next = next.Complete(first.Focus);
        }
        if (second != null)
        {
            next = next with { Secondary = second.Remaining == 0 ? null : second };
            if (second.Remaining == 0)
                next = next.Complete(second.Focus);
        }
        return next.Promote();
    }

    // 完全收权只关闭第二槽。首槽正常空出后，等待中的那一份工作仍须升位。
    private PolicyProgram Promote() =>
        CanGovern && ActiveCrisis == null && Primary == null && Forced == null && Secondary != null
            ? this with { Primary = Secondary, Secondary = null }
            : this;

    private PolicyProgram Complete(Focus node)
    {
        var result = this with
        {
            Completed = Completed.Add(node.Id, Minute), Closed = Closed.Union(node.Excludes),
            Suspended = Suspended.Remove(node.Id)
        };
        if (node.Id == PolicyIds.Abdication) return result.ChangeStress("abdication", 0);
        return node.Id == PolicyIds.Mandate
            ? (result with { Mandated = true }).ChangeStress("decree", -Rates.MandateRelief)
            : result;
    }

    private void ValidateNode(Focus node)
    {
        RequireGovernance();
        node.Check();
        if (Completed.ContainsKey(node.Id) || Closed.Contains(node.Id) || InProgress(node.Id) ||
            !node.Requires.All(Completed.ContainsKey) || node.Excludes.Any(id => Completed.ContainsKey(id) || InProgress(id)) ||
            new[] { Primary, Secondary, Forced }.Any(work => work?.Focus.Excludes.Contains(node.Id) == true) ||
            Crises.Any(c => c.Work.Focus.Excludes.Contains(node.Id)))
            throw new InvalidOperationException("Already taken, excluded, expired or missing a prerequisite.");
        bool available = node.Id switch
        {
            PolicyIds.Prosperity => Completed.ContainsKey(PolicyIds.Bank),
            PolicyIds.Inspector => Completed.ContainsKey(PolicyIds.Prosperity),
            PolicyIds.Suffrage => ReformBranch,
            PolicyIds.Horizon => false,
            PolicyIds.Abdication => AbdicationAvailable,
            _ => true
        };
        if (!available)
            throw new InvalidOperationException("This story milestone is not available.");
    }

    private bool InProgress(string id) => Primary?.Focus.Id == id || Secondary?.Focus.Id == id ||
        Forced?.Focus.Id == id || Crises.Any(c => c.Work.Focus.Id == id);

    private void RequireGovernance()
    {
        if (!CanGovern)
            throw new InvalidOperationException("The development tree is read-only.");
    }
}
