using System.Collections.Immutable;
using Nolan.Core.Statuses;

namespace Nolan.Core.Winter.Office;

public enum IntegrityWeight { People, Production, PublicFunds }
public sealed record OfficeExposure(decimal People = 0, decimal Production = 0, decimal PublicFunds = 0)
{
    internal decimal Value(IntegrityWeight basis) => basis switch
    {
        IntegrityWeight.People => People,
        IntegrityWeight.Production => Production,
        IntegrityWeight.PublicFunds => PublicFunds,
        _ => throw new ArgumentOutOfRangeException(nameof(basis))
    };
}

public sealed record WorkingConditions(bool SalariesPaid = true, bool EffectiveChecks = true,
    bool ConcentratedAuthority = false, bool Monopoly = false, bool Disorder = false, bool ProcurementReformed = false);

/// <summary>
/// 部门或城市的长期条件。实际腐败、积习与查处记录分开。
/// 这里的效率损失是上限内的一项速度修正，不代表又发生一笔财政损失。
/// </summary>
public sealed class IntegrityRecord
{
    private readonly HashSet<string> _events = [];
    private readonly HashSet<string> _knownCases = [];
    private int _lastMonth = -1;
    private int _trend;

    public IntegrityRecord(string id, int current, int practice, OfficeExposure exposure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(exposure);
        if (current is < 0 or > 100 || practice is < 0 or > 100 ||
            exposure.People < 0 || exposure.Production < 0 || exposure.PublicFunds < 0)
            throw new ArgumentException("Invalid integrity record.");
        Id = id;
        Current = current;
        Practice = practice;
        Exposure = exposure;
    }

    public string Id { get; }
    public int Current { get; private set; }
    public int Practice { get; private set; }
    public int KnownCases => _knownCases.Count;
    public OfficeExposure Exposure { get; }
    public decimal ServicePenalty => Math.Min(20m, Current * 0.3m);

    public bool Event(string id, int actualChange)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (!_events.Add(id)) return false;
        Current = (int)Math.Clamp((long)Current + actualChange, 0, 100);
        return true;
    }

    public bool Discover(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        return _knownCases.Add(caseId);
    }

    public bool MonthEnd(int calendarMonth, WorkingConditions conditions, IntegrityCampaign campaign)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(calendarMonth);
        ArgumentNullException.ThrowIfNull(conditions);
        ArgumentNullException.ThrowIfNull(campaign);
        if (calendarMonth <= _lastMonth) return false;
        if (calendarMonth != _lastMonth + 1) _trend = 0;

        // 日常条件正常可长期归零。旧采购关系尚在时，临时清查之后仍有复发机会。
        int risk = (conditions.SalariesPaid ? 0 : 2) + (conditions.EffectiveChecks ? -1 : 1) +
            (conditions.ConcentratedAuthority ? 1 : 0) + (conditions.Disorder ? 1 : 0) +
            (conditions.ProcurementReformed ? -2 : (conditions.Monopoly ? 2 : 0) + (Practice >= 60 ? 2 : 0));
        Current = Math.Clamp(Current + risk + campaign.MonthlyAdjustment, 0, 100);

        int signal = risk > 0 ? 1 : conditions.ProcurementReformed || risk < 0 ? -1 : 0;
        _trend = Math.Sign(_trend) == signal ? _trend + signal : signal;
        if (Math.Abs(_trend) >= 3)
        {
            Practice = Math.Clamp(Practice + 2 * signal, 0, 100);
            _trend = 0;
        }
        _lastMonth = calendarMonth;
        return true;
    }

    // 公众对腐败的评价直接取实际程度。按问题分母加权，无可用口径时不把缺报算零。
    public static decimal? WeightedLevel(IEnumerable<IntegrityRecord> records, IntegrityWeight basis)
    {
        decimal weighted = 0, weights = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in records)
        {
            if (!seen.Add(item.Id)) throw new ArgumentException("Duplicate office.", nameof(records));
            decimal weight = item.Exposure.Value(basis);
            weighted += weight * item.Current;
            weights += weight;
        }
        return weights == 0 ? null : weighted / weights;
    }
}

/// <summary>国策开启限时整顿。自然积习的变更不返回剧情通知，首次国策可独立演出。</summary>
public sealed class IntegrityCampaign
{
    private const string Nation = "nolan";
    private const string Review = "office-review";
    private const string Habit = "office-habit";
    private static readonly StatusKey Campaign = new(Nation, Review, "reform-focus");
    private static readonly StatusKey Practice = new(Nation, Habit, "continued-practice");
    private readonly StatusSession _status = new([
        new StatusDefinition(Review, "national") { Suppresses = [Habit] },
        new StatusDefinition(Habit, "national")
    ]);
    private int _lastMonth = -1;
    private int _worsening;
    private int _improving;

    public int Count { get; private set; }
    public bool InForce => !_status.EffectiveSources(Nation, Review).IsEmpty;
    public int MonthlyAdjustment => (int)Metric("corruption", 0);
    public ImmutableArray<StatusEffect> Active => _status.Query(Nation);
    public decimal ServiceRate(decimal normal, IntegrityRecord unit) =>
        decimal.Clamp(Metric("efficiency", normal - unit.ServicePenalty), 25, 175);

    private decimal Metric(string metric, decimal baseline) => ModifierCalculator.Calculate(metric,
        baseline, Active.SelectMany(item => item.Modifiers)).Value;

    public bool Start(bool focusComplete, bool conditionsMet, int durationDays, out bool first)
    {
        first = false;
        if (!focusComplete || !conditionsMet || durationDays < 1 || InForce) return false;
        var stage = new StatusStage("inspection", (long)durationDays * AdministrativeDesk.Day)
        {
            Modifiers =
            [
                new("corruption", ModifierKind.Flat, -3),
                new("efficiency", ModifierKind.Rate, Count == 0 ? -0.1m : -0.15m)
            ]
        };
        first = _status.Apply(new(Campaign, [stage])).Any(change => change.IsFirstAcquisition);
        Count++;
        return true;
    }

    public void AdvanceTo(long minute) => _status.AdvanceTo(minute);

    public void ObserveMonth(int calendarMonth, IEnumerable<IntegrityRecord> records)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(calendarMonth);
        if (calendarMonth <= _lastMonth) return;
        var units = records.ToArray();
        if (units.DistinctBy(x => x.Id).Count() != units.Length)
            throw new ArgumentException("Duplicate office.", nameof(records));
        decimal weight = units.Sum(x => x.Exposure.PublicFunds);
        decimal? score = weight == 0 ? null : units.Sum(x => x.Practice * x.Exposure.PublicFunds) / weight;
        if (calendarMonth != _lastMonth + 1) _worsening = _improving = 0;
        _worsening = score >= 70 && units.Count(x => x.Practice >= 70 && x.Exposure.PublicFunds > 0) >= 2
            ? _worsening + 1 : 0;
        _improving = score < 40 ? _improving + 1 : 0;
        if (_worsening == 3)
            _status.Apply(new(Practice, [new StatusStage("established")
                { Modifiers = [new("efficiency", ModifierKind.Rate, -0.05m)] }], Preexisting: true));
        if (_improving == 3) _status.Remove(Practice);
        _lastMonth = calendarMonth;
    }
}
