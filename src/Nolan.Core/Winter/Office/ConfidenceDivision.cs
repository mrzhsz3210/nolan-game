using System.Collections.Immutable;
using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public sealed partial class ConfidenceCrisis
{
    private bool _sparse;
    private bool _belowQuorum;

    // 到会为独立的历史输入。出示材料不能让原本缺席的议员出现在会场。
    public bool AttendanceSample(bool sparse, bool belowQuorum = false)
    {
        if (Phase is not (ConfidencePhase.Negotiating or ConfidencePhase.Caretaker)) return false;
        _sparse = sparse;
        _belowQuorum = belowQuorum;
        return true;
    }

    private bool Backing => Taken.Contains(Defense.Bargain) || Taken.Contains(Defense.PublishExtract) ||
        Taken.Contains(Defense.Explanation) && HouseTrust >= 45 || CrownReply == CourtPosition.Endorse ||
        CrownReply == CourtPosition.Conditional && Taken.Contains(Defense.PublishExtract);

    private OfficeRoll Count(HouseQuestion question)
    {
        bool final = question == HouseQuestion.RestoreGovernment;
        bool pledged = final ? Promise != null && !Taken.Contains(Defense.Bargain) : Taken.Contains(Defense.Bargain);
        var roll = OfficeRoll.Winter(question, Roster, final ? pledged : Backing, _sparse,
            pledged ? final ? OfficeRoll.AuditDeputy : OfficeRoll.IndependentDeputy : null);
        if (!_belowQuorum) return roll;
        return new(question, Roster, roll.Votes.Select((v, i) => i < 20 ? v : v with { Actual = Division.Absent }));
    }

    private void FirstDivision()
    {
        var ballot = Count(Motion == Scrutiny.Minister ? HouseQuestion.RemoveMinister : HouseQuestion.RemoveGovernment);
        Negative = ballot;
        Note("不信任案。" + ballot.Result);
        _sparse = _belowQuorum = false;
        if (ballot.Decision == CentralDecision.NoQuorum) Phase = ConfidencePhase.NoQuorum;
        else if (ballot.Decision == CentralDecision.Rejected) Phase = ConfidencePhase.MotionDefeated;
        else if (Motion == Scrutiny.Minister)
        {
            Require(Office.VacateFinance(AppointmentCause.NoConfidence));
            Phase = ConfidencePhase.MinisterGone;
            Note("财政大臣即时免职。");
        }
        else
        {
            Phase = ConfidencePhase.Caretaker;
            Office.Post!.Spirit.Restrict(Minute, GovernmentRestraint.Caretaker);
            LastAt = Minute + 14L * Day;
            Note("内阁看守，保留日常政务，开放一次改组。");
        }
    }

    private void LastDivision()
    {
        var ballot = Count(HouseQuestion.RestoreGovernment);
        Positive = ballot;
        Note("改组后政府信任案。" + ballot.Result);
        if (ballot.Decision == CentralDecision.NoQuorum) Phase = ConfidencePhase.NoQuorum;
        else if (ballot.Decision == CentralDecision.Passed)
        {
            Phase = ConfidencePhase.Restored;
            Office.Post!.Spirit.Restrict(Minute, GovernmentRestraint.None);
            if (Restructuring == CoalitionChange.ReplaceFinance)
                Require(Office.FillFinance(true, true, false, true));
            Note("政府恢复正常施政。");
        }
        else
        {
            Phase = ConfidencePhase.RemovalPending;
            Note("未获信任，须依任职条款办理。");
        }
    }

    public bool Retain()
    {
        if (Phase != ConfidencePhase.RemovalPending) return false;
        Phase = ConfidencePhase.Deadlock;
        Office.Post!.Spirit.Restrict(Minute, GovernmentRestraint.Deadlock);
        Note("御前坚持留任，宪政僵局。");
        return true;
    }

    public ImmutableHashSet<Executive> CrisisFiles { get; private set; } = [];
    public bool OpenCrisisFile(Executive actor)
    {
        if (Phase != ConfidencePhase.Deadlock || actor is not (Executive.Emperor or Executive.Princess) ||
            CrisisFiles.Contains(actor)) return false;
        CrisisFiles = CrisisFiles.Add(actor);
        Note(actor == Executive.Emperor ? "危机国策树收取议院表决簿。" : "危机行政树登记暂缓清册。");
        return true;
    }

    public bool Propose()
    {
        if (Phase != ConfidencePhase.RemovalPending || !Office.Post!.ProposeDismissal(true)) return false;
        Phase = Office.Post.Terms.Removal == RemovalClause.Crown ? ConfidencePhase.Approved : ConfidencePhase.Proposed;
        Note("御前正式提出罢免，宰相仍在职。");
        return true;
    }

    public bool VerifyRemoval(bool confirmVote, bool explained, bool handedOver)
    {
        if (Phase != ConfidencePhase.Proposed) return false;
        var term = Office.Post!;
        bool permitted = term.Terms.Removal switch
        {
            RemovalClause.Confirm => term.Confirm(confirmVote),
            RemovalClause.Report => term.Report(explained, handedOver),
            _ => false
        };
        if (!permitted) return false;
        Phase = ConfidencePhase.Approved;
        Note(term.Confirmed.HasValue ? "中央议会确认罢免。" : "呈告议会并完成说明、交接手续。");
        return true;
    }

    public bool Order()
    {
        if (Phase != ConfidencePhase.Approved || !Office.Post!.OrderDismissal(Minute + 2L * Day)) return false;
        Phase = ConfidencePhase.Ordered;
        Note("罢免令签发，两日后生效。");
        return true;
    }

    public void AdvanceTo(long target)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(target, Minute);
        if (AtStake is { Roll: null } && target >= FirstAt)
            throw new InvalidOperationException("先完成已列入议程的续拨表决。");
        while (true)
        {
            long? decision = Phase switch
            {
                ConfidencePhase.Negotiating => FirstAt,
                ConfidencePhase.Caretaker => LastAt,
                ConfidencePhase.Ordered => Office.Post!.DismissalAt,
                _ => null
            };
            if (Promise is { Settled: null } p && p.Due <= target && (decision == null || p.Due <= decision))
            {
                Office.AdvanceTo(p.Due);
                Promise = p with { Settled = Minute, Broken = true };
                Office.Court.Trust.Learn(Observer.House, "promise-expired", Minute, -p.Penalty);
                Note("核款表逾期，记入失约。");
                continue;
            }
            if (decision is not long at || at > target) break;
            Office.AdvanceTo(at);
            switch (Phase)
            {
                case ConfidencePhase.Negotiating: FirstDivision(); break;
                case ConfidencePhase.Caretaker: LastDivision(); break;
                case ConfidencePhase.Ordered:
                    Require(!Office.Post!.Incumbent && Office.Court.LostAt == Minute);
                    Phase = ConfidencePhase.Dismissed;
                    Office.Post.Spirit.Restrict(Minute, GovernmentRestraint.None);
                    Note("罢免正式生效，锁定失权。");
                    break;
            }
        }
        Office.AdvanceTo(target);
    }
}
