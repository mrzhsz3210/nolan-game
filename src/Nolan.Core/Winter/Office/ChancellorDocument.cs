using System.Collections.Immutable;
using Nolan.Core.Chance;
using static Nolan.Core.Winter.Office.AdministrativeDesk;

namespace Nolan.Core.Winter.Office;

public enum ReliefText { CentralRuling, LocalRuling }
public enum ResponseMode { Automatic, Contested, Personal }
public enum Disposition { NotRequired, Signed, Refused, Imposed }
public enum DocumentStep { Direction, Presented, Evidence, Revision, Objection, Authorized }
public sealed record Endorsement(long At, int Edition, ReliefText Text, Disposition Result, Executive Actor,
    bool Player, int PrestigeSpent);

/// <summary>
/// 财政部拟发一份冬赈复核令。政策研究、法令生效、政务指令到期、真实支付分开。
/// 文本有版次，拒绝与强制颁行在同一版上并存。这里只处理这一件争议。
/// </summary>
public sealed class ChancellorDocument
{
    public const int ImpositionCost = 40;
    public const decimal Grant = 2000;
    public const string Project = "winter-pact";
    private ChanceSession _draw;
    private Cabinet _execution;
    private bool _necessary;
    private readonly bool _joint;
    private readonly long _start;
    public ChancellorTenure Tenure { get; private set; }
    public long Minute => Tenure.Minute;
    public long CompletedAt => _start + 70L * Day;
    public long LegalDate => CompletedAt + 3L * Day;
    public bool Completed => Minute >= CompletedAt;
    public decimal SecondaryDays => Math.Clamp(Minute - (_start + 30L * Day), 0, 40L * Day) / (2m * Day)
        + Math.Clamp(Minute - CompletedAt, 0L, 20L * Day) / (decimal)Day;
    public decimal FocusCost =>
        Math.Min(Minute - _start, 90L * Day) / Day * ChancellorDraft.PrimaryCost +
        Math.Clamp(Minute - (_start + 30L * Day), 0, 40L * Day) / Day * ChancellorDraft.SecondaryCost;
    public int ActiveSlots => (Completed ? 0 : 1) + (Minute >= _start + 30L * Day && SecondaryDays < 40 ? 1 : 0);

    public int Edition { get; private set; } = 1;
    public ReliefText Text { get; private set; } = ReliefText.CentralRuling;
    public DocumentStep Stage { get; private set; }
    public ImmutableArray<Endorsement> Stamps { get; private set; } = [];
    public long? PresentedAt { get; private set; }
    public long? MeetingAt { get; private set; }
    public long? ExplainedAt { get; private set; }
    public long? RequestedAt { get; private set; }
    public long? ReceivedAt { get; private set; }
    public long? RevisedAt { get; private set; }
    public long? HeldAt { get; private set; }
    public long? AuthorityAt { get; private set; }
    public long? BudgetAt { get; private set; }
    public long? EffectiveAt { get; private set; }
    public long? DueAt => _execution.Item(Agenda.Routine)?.DueAt;
    public long? PaidAt { get; private set; }
    public ImmutableArray<(long At, decimal Amount)> Transfers { get; private set; } = [];
    public bool? BrokenPromise { get; private set; }
    public bool EligibilityChanged => EffectiveAt.HasValue && Text == ReliefText.CentralRuling;
    public bool NeedsConference { get; private set; }
    public long? ReassignedAt { get; private set; }
    public int Rolls => _draw.Capture().Results.Count;
    public int Prestige => Tenure.Court.Prestige;
    public decimal Cash { get; private set; }
    public decimal Payable => DueAt <= Minute ? Grant - Relief.Transferred : 0;
    public ReliefAccount Relief { get; private set; } = new();
    public bool CanForce => Stage == DocumentStep.Objection && Prestige >= ImpositionCost &&
        Tenure.Incumbent && !Tenure.Reigned;
    public bool CanAct => Stage == DocumentStep.Presented && Tenure.Incumbent && _necessary;
    public bool NeedsSignature => _necessary;
    public OfficeTrust Trust => Tenure.Court.Trust;
    public AdministrativeDependence Dependence => Tenure.Court.Desk.Dependence;

    public ChancellorDocument(ChancellorTenure prior, long start, bool joint = false, decimal cash = Grant,
        ulong seed = 0, int priorExpenditure = 0)
    {
        ArgumentNullException.ThrowIfNull(prior);
        ArgumentOutOfRangeException.ThrowIfLessThan(start, prior.Minute);
        ArgumentOutOfRangeException.ThrowIfNegative(cash);
        ArgumentOutOfRangeException.ThrowIfNegative(priorExpenditure);
        if (decimal.Round(cash, 2) != cash) throw new ArgumentOutOfRangeException(nameof(cash));
        Tenure = prior.Fork();
        Tenure.AdvanceTo(start);
        if (!Tenure.Incumbent || priorExpenditure != 0 && !Tenure.Court.SpendPrestige(priorExpenditure))
            throw new ArgumentException("本试案须由在任宰相办理，既有支出不许透支。");
        _start = start;
        Cash = cash;
        _joint = joint;
        _draw = new(seed);
        _execution = new Cabinet([new(Agenda.Routine, Proposal.CollectReports, Ministry.Finance, 10L * Day)], []);
        _execution.AdvanceTo(start);
        if (_joint)
        {
            Dependence.Open(Project, Ministry.Finance);
            int month = MonthIndex(start);
            for (int i = 0; i < 4; i++)
                Dependence.Record($"pact-{i}", month, Ministry.Finance, true, true, Project);
        }
    }

    private static int MonthIndex(long at)
    {
        var date = DecreeSession.DateAt(at);
        return (date.Year - 1028) * 12 + date.Month;
    }

    public ChancellorDocument Fork(ulong? newSeed = null)
    {
        var copy = (ChancellorDocument)MemberwiseClone();
        copy.Tenure = Tenure.Fork();
        copy._execution = _execution.Fork();
        copy._draw = newSeed is ulong seed ? ChanceSession.RestoreForPlayer(_draw.Capture(), seed)
            : ChanceSession.RestoreForReplay(_draw.Capture());
        return copy;
    }

    public bool Present()
    {
        if (!Completed || Stage != DocumentStep.Direction || !Tenure.Incumbent) return false;
        PresentedAt = Minute;
        Stage = DocumentStep.Presented;
        _necessary = Tenure.NeedsSignature(Instrument.ReliefReview);
        if (!_necessary) Stamp(Disposition.NotRequired, Executive.Emperor, false);
        return true;
    }

    public bool SystemReview(ResponseMode mode)
    {
        if (!CanAct || mode is not (ResponseMode.Automatic or ResponseMode.Contested)) return false;
        bool approve = true;
        if (mode == ResponseMode.Contested)
        {
            _draw.TryResolve(new($"winter-order-{Edition}", "countersign"), 55, out var decision);
            approve = decision.Succeeded;
        }
        Stamp(approve ? Disposition.Signed : Disposition.Refused, Executive.Princess, false);
        return true;
    }

    public bool Decide(bool approve)
    {
        if (!CanAct) return false;
        Stamp(approve ? Disposition.Signed : Disposition.Refused, Executive.Princess, true);
        return true;
    }

    public bool RequestEvidence()
    {
        if (!CanAct || RequestedAt.HasValue) return false;
        RequestedAt = Minute;
        Stage = DocumentStep.Evidence;
        return true;
    }

    public bool ReceiveEvidence(bool authentic)
    {
        if (Stage != DocumentStep.Evidence || !authentic || !(RequestedAt < Minute)) return false;
        ReceivedAt = Minute;
        Stage = DocumentStep.Presented;
        return true;
    }

    public bool Convene()
    {
        if (!CanAct || MeetingAt.HasValue || !Tenure.Court.Cabinet.Convene(Sitting.Council, Tenure.Court.Desk.Chair))
            return false;
        MeetingAt = Minute;
        return true;
    }

    public bool Explain()
    {
        if (!CanAct || ExplainedAt.HasValue) return false;
        ExplainedAt = Minute;
        Trust.Learn(Observer.House, "opposition", Minute, Tenure.PromiseAt != null ? 2 : -1);
        return true;
    }

    public bool RequestRevision()
    {
        if (!CanAct || Text == ReliefText.LocalRuling) return false;
        Stage = DocumentStep.Revision;
        return true;
    }

    public bool Revise(bool agreed)
    {
        if (Text == ReliefText.LocalRuling || !agreed ||
            Stage is not (DocumentStep.Revision or DocumentStep.Objection)) return false;
        Text = ReliefText.LocalRuling;
        Edition++;
        RevisedAt = Minute;
        Stage = DocumentStep.Direction;
        return Present();
    }

    public bool Negotiate(bool playerConsent = false)
    {
        if (Stage != DocumentStep.Objection || !Tenure.Incumbent ||
            Stamps[^1].Player && !playerConsent) return false;
        AdvanceTo(Minute + Day);
        if (!Tenure.Incumbent) return false;
        // 新一轮协商不重抽原件。仍用同一版正文，保留曾经拒签的事实。
        Stamp(Disposition.Signed, Executive.Princess, playerConsent);
        return true;
    }

    public bool Shelve()
    {
        if (Stage != DocumentStep.Objection || HeldAt != null) return false;
        HeldAt = Minute;
        return true;
    }

    public bool Impose()
    {
        if (!CanForce || !Tenure.Court.SpendPrestige(ImpositionCost)) return false;
        NeedsConference = _joint && Dependence.Assignment(Project) > 10;
        Stamp(Disposition.Imposed, Executive.Emperor, true, ImpositionCost);
        return true;
    }

    public bool Coordinate(bool replace)
    {
        if (!NeedsConference || !replace && !Tenure.Incumbent) return false;
        AdvanceTo(Minute + (replace ? 3L : 1L) * Day);
        if (replace)
        {
            ReassignedAt = Minute;
            Dependence.Record("transfer-pact", MonthIndex(Minute), Ministry.Finance, false, true, Project);
        }
        NeedsConference = false;
        AdvanceTo(Minute);
        return true;
    }

    private void Stamp(Disposition result, Executive actor, bool player, int cost = 0)
    {
        Stamps = Stamps.Add(new(Minute, Edition, Text, result, actor, player, cost));
        Stage = result == Disposition.Refused ? DocumentStep.Objection : DocumentStep.Authorized;
        if (result == Disposition.Refused)
            Trust.Learn(Observer.Crown, $"opposition-{Edition}", Minute, -2);
        AdvanceTo(Minute);
    }

    public bool Approve(bool legalBasis, bool grant)
    {
        if (!(legalBasis && AuthorityAt == null || grant && BudgetAt == null)) return false;
        if (legalBasis) AuthorityAt ??= Minute;
        if (grant) BudgetAt ??= Minute;
        AdvanceTo(Minute);
        return true;
    }

    public bool ReceiveCash(decimal amount)
    {
        if (amount <= 0 || decimal.Round(amount, 2) != amount || PaidAt != null ||
            amount > Grant - Cash - Relief.Transferred)
            return false;
        Cash += amount;
        AdvanceTo(Minute);
        return true;
    }

    public void AdvanceTo(long target)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(target, Minute);
        // 法定范围在送签后收窄时，新法施行前不能提前放行。已拒签等既有记录不回写。
        if (Stage == DocumentStep.Presented && _necessary &&
            Tenure.Changes.FirstOrDefault(c => c.Subject == Instrument.ReliefReview &&
                c.At >= Minute && c.At <= target && !c.RequiresSignature) is { } change)
        {
            Tenure.AdvanceTo(change.At);
            _execution.AdvanceTo(change.At);
            _necessary = false;
            Stamp(Disposition.NotRequired, Executive.Emperor, false);
        }
        if (Stage == DocumentStep.Authorized && AuthorityAt != null && BudgetAt != null && !NeedsConference &&
            EffectiveAt == null && target >= LegalDate)
        {
            long issue = Math.Max(Minute, LegalDate);
            Tenure.AdvanceTo(issue);
            _execution.AdvanceTo(issue);
            ChancellorTrialData.Require(_execution.Convene(Sitting.Standing, true) &&
                _execution.Adopt(Proposal.CollectReports, true, true, true));
            EffectiveAt = issue;
            if (Tenure.PromiseAt.HasValue) BrokenPromise = Text != ReliefText.LocalRuling;
            Trust.Learn(Observer.Ministries, "enacted", issue, BrokenPromise == true ? -1 : 1);
        }
        long before = Minute;
        Tenure.AdvanceTo(target);
        _execution.AdvanceTo(target);
        if (DueAt is long due && due <= target && Cash > 0 && PaidAt == null)
        {
            long booked = Math.Max(due, before);
            decimal amount = Math.Min(Cash, Grant - Relief.Transferred);
            Cash -= amount;
            Transfers = Transfers.Add((booked, amount));
            Relief = new ReliefAccount().Transfer(Transfers.Sum(t => t.Amount));
            if (Relief.Transferred == Grant) PaidAt = booked;
        }
    }
}
