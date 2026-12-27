using System.Collections.Immutable;

namespace Nolan.Core.Winter.Office;

public enum Sitting { Standing, Council, Enlarged }
public enum Agenda { Routine, Relief, AdditionalBudget, PreserveRoll, AppointOfficial, NationalReform }
public enum Proposal { CollectReports, AidFirst, LedgerFirst, MoreFunding, PreserveRecords, Appointment, NationalPolicy }
public enum OrderState { Unknown, AwaitingDecision, AwaitingSignature, InForce, Completed, Rejected }
public enum Referral { None, Crown, Budget, Appointment, Legislation }

/// <summary>议题和方案均由剧本提供。中央政务会议没有议会议程限额，不投部委票。</summary>
public sealed record CabinetMotion(Agenda Agenda, Proposal Proposal, Ministry Lead, long Minutes,
    bool Confirm = false, Referral Escalation = Referral.None, bool PoliticalEvidence = false)
{
    public long ScriptedDelay { get; init; }
    public string? DelayNotice { get; init; }
    public string? FromNode { get; init; }
    public string? Project { get; init; }
}

public sealed record CabinetItem(CabinetMotion Motion, OrderState State, long? SignedAt,
    long? DueAt, ImmutableArray<Ministry> Dissent)
{
    public bool Transferred { get; init; }
}

public sealed record SittingRecord(Sitting Kind, long Minute, ImmutableArray<string> Invited);
public sealed record Presentation(long Minute, ImmutableArray<Agenda> Topics, Agenda? Recommended,
    ImmutableArray<Ministry> Dissent, ImmutableArray<string> Attachments);

/// <summary>签署不会重扣前置费用。AdvanceTo 只发回此次刚完成的指令，实际转账另查批复、账款与到期日。</summary>
public sealed class Cabinet
{
    private readonly ImmutableDictionary<Proposal, CabinetMotion> _motions;
    private readonly ImmutableArray<string> _guests;
    private ImmutableDictionary<Agenda, CabinetItem> _agenda = ImmutableDictionary<Agenda, CabinetItem>.Empty;
    private ImmutableArray<SittingRecord> _sittings = [];
    private ImmutableArray<Presentation> _presentations = [];
    private ImmutableHashSet<Proposal> _advice = ImmutableHashSet<Proposal>.Empty;
    private IrenaMandate? _current;
    private ImmutableHashSet<Agenda> _reported = [];

    public Cabinet(IEnumerable<CabinetMotion> motions, IEnumerable<string> enlargedGuests)
    {
        _motions = motions.ToImmutableDictionary(x => x.Proposal);
        foreach (var m in _motions.Values)
            if (!Enum.IsDefined(m.Agenda) || !Enum.IsDefined(m.Proposal) || !Enum.IsDefined(m.Lead) ||
                !Enum.IsDefined(m.Escalation) || m.Minutes <= 0 || m.ScriptedDelay < 0 ||
                (m.ScriptedDelay > 0) == string.IsNullOrWhiteSpace(m.DelayNotice) ||
                m.FromNode != null && string.IsNullOrWhiteSpace(m.FromNode) ||
                m.Project != null && string.IsNullOrWhiteSpace(m.Project) ||
                m.Agenda == Agenda.AdditionalBudget && m.Escalation != Referral.Budget ||
                m.Agenda == Agenda.AppointOfficial && m.Escalation != Referral.Appointment ||
                m.Agenda == Agenda.NationalReform && m.Escalation != Referral.Legislation)
                throw new ArgumentException("Invalid motion.", nameof(motions));
        _guests = enlargedGuests.ToImmutableArray();
        if (_guests.Any(string.IsNullOrWhiteSpace) || _guests.Distinct().Count() != _guests.Length)
            throw new ArgumentException("Invalid delegates.", nameof(enlargedGuests));
    }

    public long Minute { get; private set; }
    public Cabinet Fork() => (Cabinet)MemberwiseClone();
    public IReadOnlyList<SittingRecord> Sittings => _sittings;
    public IReadOnlyList<Presentation> Presentations => _presentations;
    public bool Advised(Proposal proposal) => _advice.Contains(proposal);
    public CabinetItem? Item(Agenda topic) => _agenda.GetValueOrDefault(topic);
    public OrderState State(Agenda topic) => Item(topic)?.State ?? OrderState.Unknown;
    public bool ImperialCopy(Agenda topic) => _reported.Contains(topic);

    public void HandOver(IrenaMandate source)
    {
        _current = source;
        foreach (var (topic, item) in _agenda)
            if (item.State is OrderState.AwaitingDecision or OrderState.AwaitingSignature &&
                !source.CanSign(item.Motion.Project))
                _agenda = _agenda.SetItem(topic, item with { Transferred = true });
    }

    public bool Convene(Sitting kind, bool chair, bool scripted = false)
    {
        if (!Enum.IsDefined(kind) || kind != Sitting.Standing && (!chair || _current?.Holds(Power.Chair) == false) ||
            (kind == Sitting.Enlarged && !scripted)) return false;
        if (_sittings.Any(x => x.Kind == kind && x.Minute == Minute)) return false;
        _sittings = _sittings.Add(new(kind, Minute, kind == Sitting.Enlarged ? _guests : []));
        return true;
    }

    // 首次正式敕令以前，可以受托给出意见。意见既不启动会议，也不等于御前正式批复。
    public bool Advise(Proposal proposal, bool commissioned)
    {
        if (!commissioned || !_motions.ContainsKey(proposal) || Advised(proposal)) return false;
        _advice = _advice.Add(proposal);
        return true;
    }

    public bool Adopt(Proposal proposal, bool chair, bool approvedScope, bool budgetAvailable)
    {
        if (_sittings.IsEmpty || _sittings[^1].Minute != Minute ||
            !_motions.TryGetValue(proposal, out var motion) || _agenda.ContainsKey(motion.Agenda)) return false;
        bool routine = motion.Agenda == Agenda.Routine;
        if (routine != (_sittings[^1].Kind == Sitting.Standing) ||
            !routine && (!chair || _current?.CanCoordinate(motion.Project) == false)) return false;
        return Decide(motion, approvedScope, budgetAvailable);
    }

    public bool IssueFromNode(Proposal proposal, AdministrativeDesk desk, bool approvedScope, bool budgetAvailable)
    {
        if (!_motions.TryGetValue(proposal, out var motion) || _agenda.ContainsKey(motion.Agenda) ||
            motion.FromNode == null || !desk.Mandate.CanSign(motion.Project) || desk.Minute != Minute ||
            !desk.CompletedAt(motion.FromNode).HasValue) return false;
        return Decide(motion, approvedScope, budgetAvailable);
    }

    private bool Decide(CabinetMotion motion, bool approvedScope, bool budgetAvailable)
    {
        var dissent = _motions.Values.Where(m => m.Agenda == motion.Agenda && m.Lead != motion.Lead)
            .Select(m => m.Lead).Distinct().Order().ToImmutableArray();
        var needApproval = motion.Escalation != Referral.None || !approvedScope || !budgetAvailable;
        var item = new CabinetItem(motion, needApproval ? OrderState.AwaitingDecision : OrderState.AwaitingSignature,
            null, null, dissent);
        if (_current?.CanSign(motion.Project) == false && motion.Agenda != Agenda.Routine)
            item = item with { Transferred = true };
        if (!needApproval && !motion.Confirm && !item.Transferred) item = Sign(item);
        _agenda = _agenda.Add(motion.Agenda, item);
        return true;
    }

    // 玩家可以安排先后、合并呈件和推荐重点。不同意见随卷自动附送，不是可取消勾选的附件。
    public bool Present(IrenaMandate source, IEnumerable<Agenda> ordered, Agenda? recommended = null,
        OfficeDossier? supplemental = null)
    {
        var topics = ordered.ToImmutableArray();
        if (!source.Holds(Power.Petition) || _current?.Holds(Power.Petition) == false ||
            topics.IsEmpty || topics.Distinct().Count() != topics.Length ||
            recommended is { } key && !topics.Contains(key) ||
            topics.Any(t => State(t) != OrderState.AwaitingDecision || Presented(t))) return false;
        var objections = topics.SelectMany(t => _agenda[t].Dissent).Distinct().ToImmutableArray();
        _presentations = _presentations.Add(new(Minute, topics, recommended,
            objections, supplemental?.Attachments(_current ?? source, Minute) ?? []));
        return true;
    }

    private bool Presented(Agenda topic) => _presentations.Any(p => p.Topics.Contains(topic));

    // 审批、议会、拨款等外部流程返回已定结果。提出方案本身从不授予这些权限。
    public bool ResolveReferral(Agenda topic, bool approved, bool legalProcessCompleted)
    {
        if (Item(topic) is not { State: OrderState.AwaitingDecision } item ||
            !Presented(topic) && !item.Transferred || approved && !legalProcessCompleted) return false;
        var next = item with { State = approved ? OrderState.AwaitingSignature : OrderState.Rejected };
        if (approved && !item.Motion.Confirm && !item.Transferred) next = Sign(next);
        _agenda = _agenda.SetItem(topic, next);
        return true;
    }

    public bool Confirm(Agenda topic, bool chair)
    {
        if (!chair || Item(topic) is not { State: OrderState.AwaitingSignature, Transferred: false } item ||
            _current?.CanSign(item.Motion.Project) == false) return false;
        _agenda = _agenda.SetItem(topic, Sign(item));
        return true;
    }

    public bool SignAtCourt(Agenda topic)
    {
        if (Item(topic) is not { State: OrderState.AwaitingSignature, Transferred: true } item) return false;
        _agenda = _agenda.SetItem(topic, Sign(item));
        return true;
    }

    private CabinetItem Sign(CabinetItem item)
    {
        var signed = item with
        {
            State = OrderState.InForce, SignedAt = Minute,
            DueAt = checked(Minute + item.Motion.Minutes + item.Motion.ScriptedDelay)
        };
        if (!item.Transferred && _current?.ImperialReports == true)
            _reported = _reported.Add(item.Motion.Agenda);
        return signed;
    }

    public string? DelayNotice(Agenda topic) => Item(topic) is { SignedAt: long signed, Motion: var motion }
        && motion.ScriptedDelay > 0 && Minute >= signed + motion.Minutes ? motion.DelayNotice : null;

    public bool MayCite(Agenda topic, bool received) => received && Item(topic) is
        { SignedAt: not null, Motion.PoliticalEvidence: true };

    public ImmutableArray<CabinetItem> AdvanceTo(long minute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minute, Minute);
        var ready = _agenda.Values.Where(x => x.State == OrderState.InForce && x.DueAt <= minute)
            .OrderBy(x => x.DueAt).ThenBy(x => x.Motion.Agenda)
            .Select(x => x with { State = OrderState.Completed }).ToImmutableArray();
        foreach (var item in ready) _agenda = _agenda.SetItem(item.Motion.Agenda, item);
        Minute = minute;
        return ready;
    }
}
