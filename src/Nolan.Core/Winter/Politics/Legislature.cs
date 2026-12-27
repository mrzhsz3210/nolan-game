using System.Collections.Immutable;
using Nolan.Core.Assembly;
using Nolan.Core.Statuses;

namespace Nolan.Core.Winter.Politics;

public enum Motion { Ordinary, Supplement, AnnualBudget, Tax, DebtLimit, Oversight, Institutional, Constitution, Founding, Franchise }
public enum ActStage
{
    Filed, Scheduled, Tie, FoundingEvent, FoundingDecision, LocalConsent, Assent, Returned, Enacted, Defeated,
    Adjourned, BudgetPending, NeedsDocuments
}
public sealed record Reading(DateOnly Date, Division Division, bool Amendment = false);
public sealed record TaxReference(string LawId, string Version);
public sealed record Act(string Id, string TextVersion, Motion Motion, DateOnly Filed)
{
    public bool EstablishesExecutive { get; internal init; }
    public TaxReference? PairedTax { get; internal init; }
    public ActStage Stage { get; internal init; } = ActStage.Filed;
    public ImmutableArray<Reading> Record { get; internal init; } = [];
    public ImmutableArray<DateOnly> Returns { get; internal init; } = [];
    public ImmutableDictionary<string, bool> Cities { get; internal init; } = ImmutableDictionary<string, bool>.Empty;
    public int ApprovedCities => Cities.Values.Count(consent => consent);
    public DateOnly? ResubmitFrom { get; internal init; }
    public DateOnly? Signed { get; internal init; }
    public DateOnly? Effective { get; internal init; }
    public bool Applies(DateOnly date) => Effective <= date;

    public int AgendaPoints => Stage == ActStage.Returned ? 1 : Motion switch
    {
        Motion.AnnualBudget or Motion.Oversight => 3,
        Motion.Supplement or Motion.Tax or Motion.DebtLimit => 2,
        Motion.Institutional or Motion.Constitution => 5,
        _ => 1
    };

    public AssemblyMatter Matter => Motion switch
    {
        Motion.Constitution => AssemblyMatter.ConstitutionalAmendment,
        Motion.Institutional => AssemblyMatter.MajorInstitutionalReform,
        _ => AssemblyMatter.Ordinary
    };
}

public sealed record ReturnTerms(decimal FirstPrice, decimal FirstPenalty, decimal Multiplier, int DurationDays);
public sealed record Sitting(DateOnly Opened, bool Regular, int Left, ImmutableArray<string> Order)
{
    public bool Emergency { get; internal init; }
}

/// <summary>
/// 逐案记录收件、排程、修正、中央表决、地方批准、退回和最终签署。收件号在同案改稿时不变。
/// 不把某项授权的法律效力当作实际拨款、到货或履约。返回值持有当次不可变名册和议事录。
/// </summary>
public sealed partial record Legislature
{
    public const int RequiredApprovals = 14;
    private const string Penalty = "return-penalty", NegotiationFee = "talk-fee", Scope = "national";
    private DateOnly Origin { get; init; }
    private ReturnTerms Terms { get; init; }
    private StatusSnapshot Spirits { get; init; }
    private ImmutableHashSet<string> Cities { get; init; }
    private DateOnly? LastRegular { get; init; }
    public Chamber House { get; private init; }
    public DateOnly Today { get; private init; }
    public ImmutableArray<Sitting> Sittings { get; private init; } = [];
    public Sitting? Session => !Sittings.IsEmpty && SameMonth(Sittings[^1].Opened, Today) ? Sittings[^1] : null;
    public decimal Prestige { get; private init; }
    public ImmutableHashSet<string> Honours { get; private init; } = [];
    public ImmutableDictionary<string, Act> Bills { get; private init; } = ImmutableDictionary<string, Act>.Empty;
    public ImmutableArray<Act> PastAttempts { get; private init; } = [];
    public ImmutableArray<StatusEffect> ActivePenalties => StatusSession.Restore(Spirits).Query(Scope);
    public decimal PriceOfTalk(decimal baseCost) => ModifierCalculator.Calculate(NegotiationFee, baseCost,
        ActivePenalties.SelectMany(x => x.Modifiers)).Value;

    public Legislature(Chamber house, DateOnly day, decimal prestige, ReturnTerms terms, IEnumerable<string>? cities = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(prestige);
        if (terms.FirstPrice <= 0 || terms.FirstPenalty <= 0 || terms.Multiplier <= 1 || terms.DurationDays <= 0)
            throw new ArgumentException("A return needs a positive, growing political cost.");
        House = house;
        Today = Origin = day;
        Prestige = prestige;
        Terms = terms;
        Cities = (cities ?? []).ToImmutableHashSet(StringComparer.Ordinal);
        if (Cities.Count is not (0 or 20) || Cities.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Constitutional consent needs the twenty cities.");
        Spirits = new StatusSession([new(Penalty, "politics", StatusStacking.Strongest)]).Capture();
    }

    public Legislature Advance(DateOnly date)
    {
        if (date < Today)
            throw new ArgumentOutOfRangeException(nameof(date));
        var status = StatusSession.Restore(Spirits);
        status.AdvanceTo((date.DayNumber - Origin.DayNumber) * PolicyProgram.Day);
        return (this with { Today = date, Spirits = status.Capture() }).SettleOffers();
    }

    /// <summary>调用方对同一名册办理换届、分党和交涉，已结束的表决不受更新影响。</summary>
    public Legislature WithChamber(Chamber house) => this with { House = house };

    public bool HasStanding(decimal required)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(required);
        return Prestige >= required;
    }

    /// <summary>由内容层给定零点、每点修正及上下限。余额变化后即时重算，查询不消耗威望。</summary>
    public decimal StandingEffect(decimal neutral, decimal perPoint, decimal minimum, decimal maximum) =>
        Math.Clamp((Prestige - neutral) * perPoint, minimum, maximum);

    public Legislature Recognize(string achievement, decimal amount, decimal cap)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(achievement);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentOutOfRangeException.ThrowIfNegative(cap);
        return Honours.Contains(achievement) ? this : this with
        {
            Prestige = Prestige + Math.Min(amount, Math.Max(0m, cap - Prestige)),
            Honours = Honours.Add(achievement)
        };
    }

    internal Legislature PayPrestige(decimal cost)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cost);
        return cost <= Prestige ? this with { Prestige = Prestige - cost }
            : throw new InvalidOperationException("Prestige cannot be overdrawn.");
    }

    public Legislature File(string id, string version, Motion category, bool establishesExecutive = false)
    {
        CheckFiling(id, version, category, establishesExecutive);
        if (Drafts.TryGetValue(id, out var draft) && (draft.Ready > Today || draft.Plan.Version != version ||
            draft.Plan.Category != category || draft.Plan.EstablishesExecutive != establishesExecutive))
            throw new InvalidOperationException("This proposal is still being prepared or differs from the text ordered.");
        var archive = Bills.TryGetValue(id, out var old) ? PastAttempts.Add(old) : PastAttempts;
        var proposal = new Act(id, version, category, Today) { EstablishesExecutive = establishesExecutive };
        return this with { Bills = Bills.SetItem(id, proposal), PastAttempts = archive, Drafts = Drafts.Remove(id) };
    }

    public Legislature Edit(string id, string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        var act = Bills[id];
        if (act.Stage is not (ActStage.Filed or ActStage.Returned or ActStage.Scheduled) || act.TextVersion == version)
            throw new InvalidOperationException("Cannot revise this text.");
        return Update(act with { TextVersion = version });
    }

    public Legislature OpenRegular()
    {
        if (LastRegular is { } last && SameMonth(last, Today))
            throw new InvalidOperationException("Ordinary meeting already opened this month.");
        var result = this with { Sittings = Sittings.Add(new(Today, true, 5, [])), LastRegular = Today };
        foreach (var item in Bills.Values.Where(a => a.Stage == ActStage.Returned && !SameMonth(a.Returns[^1], Today))
                     .OrderBy(a => a.Returns[^1]).ThenBy(a => a.Id, StringComparer.Ordinal))
            result = result.PutOnAgenda(item.Id, ActStage.Returned);
        // 未通过的年度预算要每月补议。临时经费和已付款项由财政程序处理。
        foreach (var budget in Bills.Values.Where(a => a.Stage == ActStage.BudgetPending &&
                     !SameMonth(a.Record[^1].Date, Today)).OrderBy(a => a.Id, StringComparer.Ordinal))
            result = result.PutOnAgenda(budget.Id, ActStage.BudgetPending);
        return result;
    }

    public (Legislature Meeting, PolicyProgram Policies) OpenExtra(PolicyProgram policies, decimal points, int seats)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seats);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(points);
        return (this with { Sittings = Sittings.Add(new(Today, false, seats, [])) }, policies.Spend(points));
    }

    public Legislature OpenEmergency(bool storyEvent, int seats)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seats);
        if (!storyEvent)
            throw new InvalidOperationException("No event has convened this sitting.");
        return this with { Sittings = Sittings.Add(new(Today, false, seats, []) { Emergency = true }) };
    }

    public Legislature Schedule(string id) => PutOnAgenda(id, ActStage.Filed);

    private Legislature PutOnAgenda(string id, ActStage expected)
    {
        var act = Bills[id];
        if (Session is not { } current || act.Stage != expected || act.AgendaPoints > current.Left)
            throw new InvalidOperationException("No room or not eligible for this meeting.");
        var session = current with { Left = current.Left - act.AgendaPoints, Order = current.Order.Add(id) };
        return Update(act with { Stage = ActStage.Scheduled }) with { Sittings = Sittings.SetItem(Sittings.Length - 1, session) };
    }

    /// <summary>同案保证票用于整案。正式修正案各自唱票，整套监察法不允许逐条拼装。</summary>
    public Legislature Vote(string id, IEnumerable<string> present, IReadOnlyDictionary<Speaker, Ballot> instructions,
        string? amendment = null)
    {
        var act = AtStage(id, ActStage.Scheduled);
        // 临时会议不会抹掉本月常会已预留的议程。各次会议分别扣点。
        if (!Sittings.Any(s => SameMonth(s.Opened, Today) && s.Order.Contains(id)))
            throw new InvalidOperationException("This motion is not on this sitting's agenda.");
        if (amendment != null && (act.Motion == Motion.Oversight || amendment == act.TextVersion))
            throw new InvalidOperationException("No such amendment.");
        var division = House.Divide(id, amendment ?? act.TextVersion, act.Matter, present, instructions,
            act.Motion == Motion.Founding, usePledges: amendment == null);
        var reading = new Reading(Today, division, amendment != null);
        return Resolve(act with { Record = act.Record.Add(reading) }, reading);
    }

    public Legislature BreakTie(string id, bool support)
    {
        var act = AtStage(id, ActStage.Tie);
        var reading = act.Record[^1] with { Division = act.Record[^1].Division.DecideTie(support) };
        return Resolve(act with { Record = act.Record.SetItem(act.Record.Length - 1, reading) }, reading);
    }

    /// <summary>试演回避则暂搁，坚持则另记皇帝赞成的决胜票。议员的唱票记录原样保留。</summary>
    internal Legislature SettleFoundingTie(string id, bool insist)
    {
        var act = AtStage(id, ActStage.FoundingEvent);
        var last = act.Record[^1];
        if (act.Motion != Motion.Founding || last.Amendment || last.Division.Result != DivisionResult.FoundingDispute)
            throw new InvalidOperationException("Only a tied founding proposal can be settled here.");
        if (!insist)
            return Update(act with { Stage = ActStage.Adjourned }) with { House = House.CloseCase(id) };
        var decision = last with
        {
            Division = last.Division with { CastingVote = true, Result = DivisionResult.Accepted }
        };
        return Resolve(act with { Record = act.Record.SetItem(act.Record.Length - 1, decision) }, decision);
    }

    private Legislature Resolve(Act act, Reading reading)
    {
        var outcome = reading.Division.Result;
        if (reading.Amendment && outcome is DivisionResult.Accepted or DivisionResult.Defeated)
            return Update(act with
            {
                Stage = ActStage.Scheduled,
                TextVersion = outcome == DivisionResult.Accepted ? reading.Division.Version : act.TextVersion
            });
        if (act.Motion == Motion.AnnualBudget &&
            outcome is DivisionResult.Defeated or DivisionResult.NoQuorum or DivisionResult.AllAbstained)
            return Update(act with { Stage = ActStage.BudgetPending });
        var next = outcome switch
        {
            DivisionResult.Accepted when act.Motion == Motion.Founding => ActStage.FoundingDecision,
            DivisionResult.Accepted => act.Motion == Motion.Constitution ? ActStage.LocalConsent : ActStage.Assent,
            DivisionResult.Defeated => ActStage.Defeated,
            DivisionResult.FoundingDispute => ActStage.FoundingEvent,
            DivisionResult.Tie => ActStage.Tie,
            _ => ActStage.Adjourned
        };
        if (next == ActStage.FoundingDecision)
            return Update(act with { Stage = next }) with { House = House.CloseCase(act.Id) };
        if (next == ActStage.Defeated)
            return Update(act with { Stage = next, ResubmitFrom = Today.AddMonths(3) }) with { House = House.CloseCase(act.Id) };
        return Update(act with { Stage = next });
    }

    public Legislature ReceiveConsent(string id, string city, bool consent)
    {
        var act = AtStage(id, ActStage.LocalConsent);
        if (!Cities.Contains(city) || act.Cities.ContainsKey(city))
            throw new ArgumentException("Unknown city or duplicate consent.");
        var voted = act with { Cities = act.Cities.Add(city, consent) };
        return Update(voted.ApprovedCities >= RequiredApprovals ? voted with { Stage = ActStage.Assent } : voted);
    }

    public decimal NextReturnCost(string id) => Escalate(Terms.FirstPrice, Bills[id].Returns.Length);

    /// <summary>无力退回时直接签署。法案各自计次，惩罚分别到期，只取最强来源。</summary>
    public Legislature Assent(string id, bool sendBack = false, DateOnly? effective = null)
    {
        var act = AtStage(id, ActStage.Assent);
        if (sendBack && NextReturnCost(id) <= Prestige)
        {
            decimal fee = NextReturnCost(id);
            decimal rate = Escalate(Terms.FirstPenalty, act.Returns.Length);
            var statuses = StatusSession.Restore(Spirits);
            statuses.Apply(new(new(Scope, Penalty, id),
                [new($"level-{act.Returns.Length + 1}", Terms.DurationDays * PolicyProgram.Day, rate)
                    { Modifiers = [new(NegotiationFee, ModifierKind.Rate, rate)] }]));
            return Update(act with { Stage = ActStage.Returned, Returns = act.Returns.Add(Today), Cities = act.Cities.Clear() })
                with { Prestige = Prestige - fee, Spirits = statuses.Capture() };
        }
        if (effective < Today)
            throw new ArgumentOutOfRangeException(nameof(effective));
        return Update(act with { Stage = ActStage.Enacted, Signed = Today, Effective = effective ?? Today })
            with { House = House.CloseCase(id) };
    }

    private decimal Escalate(decimal basis, int count)
    {
        for (int n = 0; n < count; n++)
            basis *= Terms.Multiplier;
        return basis;
    }

    private static bool SameMonth(DateOnly x, DateOnly y) => x.Year == y.Year && x.Month == y.Month;

    private Act AtStage(string id, ActStage stage) => Bills[id].Stage == stage
        ? Bills[id] : throw new InvalidOperationException($"Case is not at {stage}.");

    private Legislature Update(Act act) => this with { Bills = Bills.SetItem(act.Id, act) };
}
