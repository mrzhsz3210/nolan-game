using System.Collections.Immutable;
using Nolan.Core.Decisions;
using Nolan.Core.Rules;

namespace Nolan.Core.Winter.Office;

public enum Ministry { Interior, Finance, Commerce, Agriculture, Education, Justice, Relief, Foreign, Army, Works }
public enum OfficeAction { Expedite, CheckContract, InspectMinistry, RequestCooperation, ImperialReview, Mediate }
public enum OfficeBlock { None, Authority, Unknown, Done, Active, Prerequisite, Slots, Points, CoolingDown, Incompatible, Expenses }

/// <summary>主持、部门与其地方协办是三种不同的条件。一个节点只占一类槽。</summary>
public sealed record OfficeNode(string Id, long Minutes, ImmutableArray<Ministry> Departments,
    ImmutableArray<string> Requires, bool Local = false, decimal Cost = 0, bool Review = false,
    bool CrownInquiry = false)
{
    public bool Hosted => Departments.Length == 0;
    public string City { get; init; } = "baiyu";
    public string Branch { get; init; } = "ordinary";
    public string? ExclusiveGroup { get; init; }
    public bool Preexisting { get; init; }
    public bool Cancellable { get; init; } = true;
    public decimal Expense { get; init; }
    public string? Project { get; init; }
}

/// <summary>独立行政时钟。仅模拟端读进度与限额，角色入口使用定性查询。</summary>
public sealed partial class AdministrativeDesk
{
    public const int Day = 1440;
    private const string Points = "political";
    private readonly ImmutableDictionary<string, OfficeNode> _tree;
    private readonly int _chairSlots;
    private ImmutableDictionary<Ministry, int> _slots;
    private ImmutableDictionary<Ministry, decimal> _speeds;
    private ImmutableDictionary<string, decimal> _active = ImmutableDictionary<string, decimal>.Empty;
    private ImmutableDictionary<string, long> _finished = ImmutableDictionary<string, long>.Empty;
    private ImmutableHashSet<string> _transferred = [];
    private ImmutableHashSet<string> _storyPayments = ImmutableHashSet<string>.Empty;
    private RuleSnapshot _resources;
    private DecisionSnapshot _decisions;
    private int _sequence;
    private ImmutableDictionary<string, decimal> _local =
        ImmutableDictionary<string, decimal>.Empty.Add("baiyu", 100);
    private string _regularBranch = "ordinary";
    private string? _incident;
    private decimal _reviewBonus;

    // 同案试价。催办与单查合同都是单次即时决议，重大部门清查的行政工作另走任务槽。
    private static readonly ImmutableDictionary<OfficeAction, int> Fees =
        new Dictionary<OfficeAction, int>
        {
            [OfficeAction.Expedite] = 3, [OfficeAction.CheckContract] = 4,
            [OfficeAction.InspectMinistry] = 8, [OfficeAction.RequestCooperation] = 2,
            [OfficeAction.ImperialReview] = 4, [OfficeAction.Mediate] = 3
        }.ToImmutableDictionary();

    public AdministrativeDesk(IEnumerable<OfficeNode> tree, decimal politicalPoints, int chairSlots = 1,
        decimal appropriation = 0, long minute = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minute);
        ArgumentOutOfRangeException.ThrowIfNegative(politicalPoints);
        ArgumentOutOfRangeException.ThrowIfLessThan(chairSlots, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(appropriation);
        _tree = tree.ToImmutableDictionary(x => x.Id, StringComparer.Ordinal);
        foreach (var node in _tree.Values)
        {
            if (string.IsNullOrWhiteSpace(node.Id) || node.Minutes <= 0 || node.Cost < 0 || node.Expense < 0 ||
                node.Departments.IsDefault || node.Requires.IsDefault || node.Departments.Any(x => !Enum.IsDefined(x)) ||
                node.Departments.Distinct().Count() != node.Departments.Length || node.Hosted && node.Local ||
                node.Requires.Any(r => !_tree.ContainsKey(r)) || node.CrownInquiry && (!node.Hosted || node.Preexisting)
                || string.IsNullOrWhiteSpace(node.Branch) || node.Local && string.IsNullOrWhiteSpace(node.City)
                || node.ExclusiveGroup != null && string.IsNullOrWhiteSpace(node.ExclusiveGroup)
                || node.Project != null && string.IsNullOrWhiteSpace(node.Project))
                throw new ArgumentException($"Invalid office task {node.Id}.", nameof(tree));
            if (node.Preexisting)
            {
                if (node.Requires.Any(id => !_tree[id].Preexisting) || Conflicts(node))
                    throw new ArgumentException($"Incompatible prehistory {node.Id}.", nameof(tree));
                _finished = _finished.Add(node.Id, minute);
            }
        }
        var pending = _tree.Keys.ToHashSet();
        while (pending.Count != 0)
        {
            if (pending.RemoveWhere(id => !_tree[id].Requires.Any(pending.Contains)) == 0)
                throw new ArgumentException("Office task cycle.", nameof(tree));
        }

        _chairSlots = chairSlots;
        _slots = Enum.GetValues<Ministry>().Where(x => x != Ministry.Works)
            .ToImmutableDictionary(x => x, x => Establishment(x).Opening);
        _speeds = _slots.Keys.ToImmutableDictionary(x => x, _ => 100m);
        _resources = new RuleSession([new(Points, politicalPoints), new(Funding, appropriation)], minute).Capture();
        _decisions = new DecisionSession(Fees.Keys.Select(action => new DecisionDefinition(
            action.ToString(), 0, DecisionOutcome.Success, [], Cooldown: new DecisionCooldown(3 * Day))),
            CheckAction, minute).Capture();
    }

    public long Minute => _resources.CurrentMinute;
    public decimal PoliticalPoints => _resources.Balances[Points];
    public IrenaMandate Mandate { get; private set; } = new();
    public bool Chair => Mandate.Holds(Power.Chair);
    public string Branch => _incident ?? _regularBranch;
    public bool FormalBreak { get; private set; }
    public bool InquiryMandate { get; private set; }
    public int OpenMinistries => _slots.Count;
    public int ChairVacancies => _chairSlots - _active.Keys.Count(id => _tree[id].Hosted && !Transferred(id));
    public bool Transferred(string id) => _transferred.Contains(id);
    public int Vacancies(Ministry department) =>
        _slots.GetValueOrDefault(department) - _active.Keys.Count(id => _tree[id].Departments.Contains(department));
    public bool Running(string id) => _active.ContainsKey(id);
    public bool IsCompletedCrownInquiry(string id) => _finished.ContainsKey(id) && _tree[id].CrownInquiry;
    public long? CompletedAt(string id) => _finished.TryGetValue(id, out var date) ? date : null;
    public decimal WorkMinutes(string id) => _finished.ContainsKey(id) ? _tree[id].Minutes :
        _active.TryGetValue(id, out var work) ? work / WorkScale(_tree[id]) : 0;
    public string DepartmentStatus(Ministry department) =>
        _speeds.ContainsKey(department) ? Describe(Speed(department)) : "尚未设立";
    public string CityStatus => LocalStatus("baiyu");
    public string LocalStatus(string city) => _local.TryGetValue(city, out var rate) ? Describe(rate) : "尚无资料";

    // 可共享的字段都是不可变集合或不可变快照。副本中的权限、进度和普通决议冷却独立变化。
    public AdministrativeDependence Dependence { get; private set; } = new();

    public AdministrativeDesk Fork()
    {
        var copy = (AdministrativeDesk)MemberwiseClone();
        copy.Dependence = Dependence.Fork();
        return copy;
    }

    private static string Describe(decimal efficiency) => efficiency switch
    {
        < 70 => "运转迟缓", < 95 => "积件待理", < 115 => "运转有序", _ => "政令畅通"
    };

    public void SetAuthority(bool chair, bool formalBreak = false, bool inquiryMandate = false)
        => SetMandate(Mandate.ChangeDecree(chair), formalBreak, inquiryMandate);

    public void SetMandate(IrenaMandate source, bool formalBreak = false, bool inquiryMandate = false)
    {
        Mandate = source ?? throw new ArgumentNullException(nameof(source));
        _returns = Deliver(_returns, Minute);
        FormalBreak = formalBreak;
        InquiryMandate = inquiryMandate;
        foreach (var id in _active.Keys)
            if (_tree[id].Hosted && !Mandate.CanCoordinate(_tree[id].Project))
                _transferred = _transferred.Add(id);
    }

    public bool ChangeBranch(string branch, bool temporary)
    {
        if (branch == Branch || !_tree.Values.Any(n => n.Branch == branch)) return false;
        if (temporary)
        {
            if (_incident != null) return false;
            _incident = branch;
        }
        else _regularBranch = branch;
        return true;
    }

    public bool CloseIncident(string branch)
    {
        if (_incident == null || branch != _incident) return false;
        _incident = null;
        return true;
    }

    public bool EstablishWorks()
    {
        if (_slots.ContainsKey(Ministry.Works)) return false;
        Dependence.FoundWorks();
        _slots = _slots.Add(Ministry.Works, Establishment(Ministry.Works).Opening);
        _speeds = _speeds.Add(Ministry.Works, 100);
        return true;
    }

    public void SetEfficiency(Ministry department, decimal value)
    {
        if (!_slots.ContainsKey(department)) throw new ArgumentOutOfRangeException(nameof(department));
        _speeds = _speeds.SetItem(department, decimal.Clamp(value, 25, 175));
    }

    public void SetCityEfficiency(decimal value) => SetCityEfficiency("baiyu", value);

    public void SetCityEfficiency(string city, decimal value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(city);
        _local = _local.SetItem(city, decimal.Clamp(value, 25, 175));
    }

    public void ApplyAuditResearch(decimal percent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100m);
        _reviewBonus = Math.Max(_reviewBonus, percent);
    }

    public OfficeBlock Inspect(string id)
    {
        if (!_tree.TryGetValue(id, out var node)) return OfficeBlock.Unknown;
        if (_finished.ContainsKey(id)) return OfficeBlock.Done;
        if (_active.ContainsKey(id)) return OfficeBlock.Active;
        if (!Allowed(node)) return OfficeBlock.Authority;
        if (node.Branch != Branch || Conflicts(node)) return OfficeBlock.Incompatible;
        if (node.Local && !_local.ContainsKey(node.City)) return OfficeBlock.Prerequisite;
        if (!node.Requires.All(_finished.ContainsKey) || !node.Departments.All(_slots.ContainsKey))
            return OfficeBlock.Prerequisite;
        if (node.Hosted ? ChairVacancies == 0 : node.Departments.Any(d => Vacancies(d) == 0))
            return OfficeBlock.Slots;
        return PoliticalPoints < node.Cost ? OfficeBlock.Points :
            Appropriation < node.Expense ? OfficeBlock.Expenses : OfficeBlock.None;
    }

    private bool Conflicts(OfficeNode node) => node.ExclusiveGroup != null &&
        _tree.Values.Any(n => n.Id != node.Id && n.ExclusiveGroup == node.ExclusiveGroup &&
            (_finished.ContainsKey(n.Id) || _active.ContainsKey(n.Id)));

    private bool Allowed(OfficeNode node) =>
        (node.Hosted ? Mandate.CanCoordinate(node.Project) : Mandate.CanSign(node.Project)) &&
        (!node.CrownInquiry || FormalBreak && InquiryMandate && Mandate.Holds(Power.Peruse));

    public OfficeBlock Start(string id)
    {
        var reason = Inspect(id);
        if (reason != OfficeBlock.None) return reason;
        if (!Pay(_tree[id].Cost, _tree[id].Expense)) return OfficeBlock.Points;
        _active = _active.Add(id, 0);
        return OfficeBlock.None;
    }

    public bool Cancel(string id)
    {
        if (!_active.ContainsKey(id) || Transferred(id) || !Allowed(_tree[id]) || !_tree[id].Cancellable) return false;
        _active = _active.Remove(id);
        return true;
    }

    private bool MayRequest(OfficeAction action) => action switch
    {
        OfficeAction.Expedite => Mandate.Holds(Power.Issue),
        OfficeAction.RequestCooperation => Mandate.Holds(Power.Petition),
        OfficeAction.CheckContract or OfficeAction.InspectMinistry => Mandate.Holds(Power.Peruse),
        OfficeAction.ImperialReview => Mandate.Decree && !Mandate.Reigned,
        OfficeAction.Mediate => Chair && Mandate.Holds(Power.Peruse),
        _ => false
    };

    private DecisionCheck CheckAction(DecisionKey key, long minute)
    {
        bool allowed = Enum.TryParse(key.DefinitionId, out OfficeAction action) && MayRequest(action);
        return new(action == OfficeAction.ImperialReview ? "oswin" : "irena", allowed, allowed);
    }

    public OfficeBlock Request(OfficeAction action, string target)
    {
        if (action is OfficeAction.ImperialReview or OfficeAction.Mediate) return OfficeBlock.Incompatible;
        return RunDecision(action, target);
    }

    private OfficeBlock RunDecision(OfficeAction action, string target)
    {
        if (!Fees.TryGetValue(action, out int fee) || string.IsNullOrWhiteSpace(target))
            return OfficeBlock.Unknown;
        if (!MayRequest(action)) return OfficeBlock.Authority;
        var session = DecisionSession.Restore(_decisions, CheckAction);
        int serial = checked(_sequence + 1);
        var result = session.Start(new DecisionKey(action.ToString(), target),
            FormattableString.Invariant($"office-{serial}"), DecisionStart.Manual);
        if (result.Block == DecisionBlock.CoolingDown) return OfficeBlock.CoolingDown;
        if (result.Block != DecisionBlock.None) return OfficeBlock.Prerequisite;
        if (!Pay(fee)) return OfficeBlock.Points;
        _sequence = serial;
        _decisions = session.Capture();
        return OfficeBlock.None;
    }

    internal bool SpendForStory(string id, int amount)
    {
        if (amount <= 0 || _storyPayments.Contains(id) || !Pay(amount)) return false;
        _storyPayments = _storyPayments.Add(id);
        return true;
    }

    private bool Pay(decimal amount, decimal expense = 0)
    {
        var ledger = RuleSession.Restore(_resources);
        if (!ledger.Apply(new RuleBatch { Costs = [new(Points, amount), new(Funding, expense)] }).Success) return false;
        _resources = ledger.Capture();
        return true;
    }

    public void AdvanceTo(long minute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minute, Minute);
        if (minute == Minute) return;
        var active = _active;
        var finished = _finished;
        foreach (var (id, work) in _active)
        {
            var node = _tree[id];
            // 主持工作交御前继续，专查皇帝的个案交剧情另行处理，不能替公主查完并自动送回。
            if (node.Hosted && (Transferred(id) ? node.CrownInquiry : !Allowed(node))) continue;
            var step = WorkPerMinute(node);
            var goal = node.Minutes * WorkScale(node);
            if (work + step * (minute - Minute) < goal)
            {
                active = active.SetItem(id, work + step * (minute - Minute));
                continue;
            }
            var due = checked(Minute + (long)decimal.Ceiling((goal - work) / step));
            active = active.Remove(id);
            finished = finished.Add(id, due);
        }
        var ledger = RuleSession.Restore(_resources);
        if (!ledger.AdvanceTo(minute).Success) throw new InvalidOperationException("Office clock rejected.");
        var decisions = DecisionSession.Restore(_decisions, CheckAction);
        decisions.AdvanceTo(minute);
        _returns = AdvanceReturns(minute);
        _active = active;
        _finished = finished;
        _resources = ledger.Capture();
        _decisions = decisions.Capture();
    }
}
