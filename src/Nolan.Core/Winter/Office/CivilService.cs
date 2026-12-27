using System.Collections.Immutable;
using Nolan.Core.Statuses;

namespace Nolan.Core.Winter.Office;

public enum ReformBasis { DirectionOnly, LawCompleted, EnactedByFocus }
public sealed record CivilRule(string Id, DateOnly Effective, bool RecognizePractice);
public sealed record CivilCandidate(string Id, string City, DateOnly AdultOn, DateOnly? EducatedOn,
    bool Experienced, bool InExtendedElectorate = false);
public sealed record Appointment(DateOnly Enters, DateOnly Trained, bool Acting);
public sealed record CivilRoll(string City, DateOnly Poll, ImmutableArray<string> Officials,
    ImmutableArray<string> Electors)
{
    public decimal? OfficialShare => Electors.IsEmpty ? null : (decimal)Officials.Length / Electors.Length;
    public DateOnly NextElection => Poll.AddYears(4);
}

/// <summary>
/// 维廷根小样本。全国资格条款共用一个国家精神。各城自行核验、录用与登记选民。
/// 已经过立法的国策和单独立法都只登记施行日期，这里不再创设表决与收费。
/// </summary>
public sealed class CivilService
{
    private static readonly StatusKey Spirit = new("nolan", "civil-service", "current-law");
    private readonly StatusSession _status = new([new StatusDefinition(Spirit.StatusId, "national")]);
    private readonly SortedDictionary<DateOnly, CivilRule> _laws = [];
    private readonly Dictionary<string, CivilCandidate> _people;
    private readonly HashSet<string> _passed = [];
    private readonly Dictionary<string, Appointment> _posts = [];
    private readonly Dictionary<string, decimal> _income = [];
    private readonly Dictionary<string, CivilRoll> _lastRoll = [];
    private DateOnly? _franchise;

    public CivilService(DateOnly start, IEnumerable<CivilCandidate> people)
    {
        Today = start;
        _people = people.ToDictionary(p => p.Id, StringComparer.Ordinal);
        if (_people.Values.Any(p => string.IsNullOrWhiteSpace(p.Id) || string.IsNullOrWhiteSpace(p.City)))
            throw new ArgumentException("Invalid candidate.", nameof(people));
        Current = new("examination", start, false);
        _status.Apply(new(Spirit, [new StatusStage(Current.Id)], Preexisting: true));
    }

    public DateOnly Today { get; private set; }
    public CivilRule Current { get; private set; }
    public ImmutableArray<StatusEffect> Spirits => _status.Query(Spirit.TargetId);
    public decimal AdministrativeExpense { get; private set; }
    public decimal FamilyIncome(string id) => _income.GetValueOrDefault(id);

    public bool Enact(CivilRule law, ReformBasis basis)
    {
        if (basis is not (ReformBasis.LawCompleted or ReformBasis.EnactedByFocus) ||
            string.IsNullOrWhiteSpace(law.Id) || law.Effective < Today || _laws.Values.Any(l => l.Id == law.Id)
            || Current.Id == law.Id || !_laws.TryAdd(law.Effective, law)) return false;
        if (law.Effective == Today) Commence(law);
        return true;
    }

    public bool ExtendFranchise(DateOnly effective, bool enacted)
    {
        if (!enacted || _franchise.HasValue || effective < Today) return false;
        _franchise = effective;
        return true;
    }

    private void Commence(CivilRule law)
    {
        Current = law;
        _status.Apply(new(Spirit, [new StatusStage(law.Id)]));
    }

    public void AdvanceTo(DateOnly date)
    {
        if (date < Today) throw new ArgumentOutOfRangeException(nameof(date));
        // 本例按月初实际在岗者自动发放固定试薪。跨过几次月界就只记几次收支。
        while (Today < date)
        {
            Today = Today.AddDays(1);
            if (_laws.TryGetValue(Today, out var law)) Commence(law);
            if (Today.Day != 1) continue;
            foreach (string id in _posts.Keys.Where(InOffice))
            {
                const decimal trialPay = 10m;
                AdministrativeExpense += trialPay;
                _income[id] = FamilyIncome(id) + trialPay;
            }
        }
    }

    public bool CanSit(string id, string city) => _people.TryGetValue(id, out var person) &&
        person.City == city && Today >= person.AdultOn && !_passed.Contains(id) &&
        (Today >= person.EducatedOn || Current.RecognizePractice && person.Experienced);

    public bool Examine(string id, string city, bool nationalStandardMet) =>
        nationalStandardMet && CanSit(id, city) && _passed.Add(id);

    public bool Appoint(string id, string city, bool lawful, Appointment post)
    {
        if (!lawful || !_passed.Contains(id) || _people[id].City != city ||
            post.Enters < Today || post.Trained < post.Enters) return false;
        return _posts.TryAdd(id, post);
    }

    public bool Leave(string id) => _posts.Remove(id);
    public bool InOffice(string id) => _posts.TryGetValue(id, out var post) && Today >= post.Enters;
    public bool IsElectingOfficial(string id) => InOffice(id) && _passed.Contains(id) && !_posts[id].Acting;
    public int Staff(string city, bool trainedOnly = false) => _posts.Count(p =>
        _people[p.Key].City == city && Today >= (trainedOnly ? p.Value.Trained : p.Value.Enters));

    // 用实际补齐的岗位影响本城事务。以外部提供的基线重算，重复查阅不会叠加效果。
    public void ApplyStaff(AdministrativeDesk desk, string city, decimal baseline)
        => desk.SetCityEfficiency(city, baseline + 2 * Staff(city) + 3 * Staff(city, true));

    public CivilRoll? RegisterElection(string city)
    {
        if (_lastRoll.TryGetValue(city, out var old))
        {
            if (Today == old.Poll) return old;
            if (Today < old.NextElection) return null;
        }
        var local = _people.Values.Where(x => x.City == city).OrderBy(p => p.Id, StringComparer.Ordinal).ToArray();
        var officials = local.Where(p => IsElectingOfficial(p.Id)).Select(p => p.Id).ToImmutableArray();
        var voters = local.Where(p => IsElectingOfficial(p.Id) ||
            _franchise <= Today && p.InExtendedElectorate && p.AdultOn <= Today)
            .Select(p => p.Id).ToImmutableArray();
        return _lastRoll[city] = new(city, Today, officials, voters);
    }
}
