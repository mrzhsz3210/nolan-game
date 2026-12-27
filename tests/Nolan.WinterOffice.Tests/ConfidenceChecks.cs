using Nolan.Core.Assembly;
using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

internal static partial class Program
{
    private static ConfidenceCrisis Hearing(GoverningBasis law = GoverningBasis.Cabinet,
        bool report = false, CourtPosition? prior = null)
    {
        var government = new WinterGovernment(law, report);
        Check(government.HoldBalance());
        government.AdvanceTo(government.Order!.DueAt!.Value);
        Check(government.Investigate(true));
        return new(government, prior);
    }

    private static ConfidenceCrisis FirstMotion(bool report = false)
    {
        var c = Hearing(report: report);
        Check(c.Open(Scrutiny.Government, DisputeTrigger.Compulsory));
        Check(c.FirstAt == c.Minute + Days(30));
        c.AdvanceTo(c.FirstAt!.Value - 1);
        Check(c.Negative == null && !c.ReformAvailable && !c.Propose());
        c.AdvanceTo(c.Minute + 1);
        Check(c.LastAt == c.Minute + Days(14) && c.ReformAvailable);
        return c;
    }

    private static void MotionLaws()
    {
        foreach (var law in Enum.GetValues<GoverningBasis>())
        foreach (var subject in Enum.GetValues<Scrutiny>())
        {
            var duty = Hearing(law);
            duty.Office.Court.Trust.Learn(Observer.House, "high-support", duty.Minute, 45);
            bool legal = subject switch
            {
                Scrutiny.Answer => true,
                Scrutiny.Censure => law != GoverningBasis.Decree,
                Scrutiny.Minister => law is GoverningBasis.Executive or GoverningBasis.Cabinet,
                _ => law == GoverningBasis.Cabinet
            };
            Check(duty.Open(subject, DisputeTrigger.Compulsory) == legal);
            Check(duty.Office.BrandtInOffice && duty.Office.Basis == law);
            Check(!duty.Open(subject, DisputeTrigger.Compulsory));
        }
        var absent = new ConfidenceCrisis(new WinterGovernment(GoverningBasis.Cabinet));
        Check(!absent.Open(Scrutiny.Government, DisputeTrigger.Compulsory));
        var risk = Hearing();
        risk.Office.Court.Trust.Learn(Observer.House, "low-support", risk.Minute, -45);
        Check(!risk.Open(Scrutiny.Government, DisputeTrigger.Unscripted, 5, true, true));
        Check(!risk.Open(Scrutiny.Government, DisputeTrigger.OrdinaryBudgetLoss, 5, true, true));
        Check(!risk.Open(Scrutiny.Government, DisputeTrigger.Escalation, 1, true, true));
        Check(!risk.Open(Scrutiny.Government, DisputeTrigger.Escalation, 3));
        Check(risk.Open(Scrutiny.Government, DisputeTrigger.Escalation, 3, priorDelay: true));
        Check(risk.Negotiate(Defense.Explanation));
        risk.AdvanceTo(risk.FirstAt!.Value);
        Check(risk.Negative!.Yes == 24 && !risk.Office.Court.BadEndingLocked);
        var warmer = Hearing();
        Check(!warmer.Open(Scrutiny.Government, DisputeTrigger.Escalation, 3, priorDelay: true));
        Check(warmer.Open(Scrutiny.Government, DisputeTrigger.Escalation, 3, true, true));
    }

    private static void CountingMembers()
    {
        var no = OfficeRoll.Winter(HouseQuestion.RemoveGovernment, House, true);
        Check(no is { Yes: 23, No: 23, Absent: 0, Abstained: 0, Threshold: 24, Decision: CentralDecision.Rejected });
        Check(!no.DecideTie(true) && !no.CastingVote.HasValue);
        Check(no.Votes.Count(v => v.Declared == Division.Yes) == 12 && no.Votes.All(v => v.Promised == null));
        var sparse = OfficeRoll.Winter(HouseQuestion.RemoveGovernment, House, true, true);
        Check(sparse is { Yes: 23, No: 6, Absent: 16, Abstained: 1, Threshold: 24, Decision: CentralDecision.Rejected });
        Check(!sparse.DecideTie(false));
        var ordinary = OfficeRoll.Winter(HouseQuestion.Ordinary, House);
        Check(ordinary is { Yes: 23, No: 23, Decision: CentralDecision.Tie });
        Check(ordinary.DecideTie(true) && ordinary.Decision == CentralDecision.Passed);
        Check(!ordinary.DecideTie(false));
        var silent = new OfficeRoll(HouseQuestion.Ordinary, House, ordinary.Votes.Select(v =>
            v with { Actual = Division.Abstain }));
        Check(silent.Decision == CentralDecision.Abstention && !silent.DecideTie(true));
        var missed = OfficeRoll.Winter(HouseQuestion.RestoreGovernment, House, true,
            guarantee: "member-17", skipPromisor: true);
        Check(missed is { Yes: 23, Absent: 1, Threshold: 24, Decision: CentralDecision.Rejected });
        Check(missed.Votes.Single(v => v.Member == "member-17") is { Promised: Division.Yes, Actual: Division.Absent });
        var changed = House.Register([new SeatRegistration("seat-17", "next-member")]);
        var next = OfficeRoll.Winter(HouseQuestion.RestoreGovernment, changed, guarantee: "member-17");
        Check(next.Votes.Single(v => v.Member == "next-member") is { Promised: null, Actual: Division.Abstain });
        Throws<ArgumentException>(() => new OfficeRoll(no.Question, House, no.Votes.RemoveAt(0)));
        Throws<ArgumentException>(() => new OfficeRoll(no.Question, House, no.Votes.SetItem(0, no.Votes[1])));
        Throws<ArgumentException>(() => new OfficeRoll(no.Question, changed, no.Votes));
        Throws<ArgumentException>(() => new OfficeRoll(no.Question, House,
            no.Votes.SetItem(0, no.Votes[0] with { Promised = Division.No })));
    }

    private static void MinisterBallot()
    {
        var c = Hearing(GoverningBasis.Executive);
        var post = c.Office.Post!;
        var old = c.Office.Paid;
        Check(c.Open(Scrutiny.Minister, DisputeTrigger.Compulsory) && c.Office.BrandtInOffice);
        Check(!c.Negotiate(Defense.PublishExtract) && c.Taken.IsEmpty);
        c.AdvanceTo(c.FirstAt!.Value - 1);
        Check(c.Office.BrandtInOffice && !c.Office.FillFinance(true, true, true, true));
        c.AdvanceTo(c.Minute + 1);
        Check(c.Phase == ConfidencePhase.MinisterGone && c.Office.LeftAt == c.FirstAt && !c.Office.BrandtInOffice);
        Check(c.Negative is { Yes: 24, No: 22, Threshold: 24, Question: HouseQuestion.RemoveMinister });
        Check(!c.Negotiate(Defense.SeekCrown) && !c.Retain() && !c.Restructure(CoalitionChange.Policy));
        Check(post.Incumbent && !post.Court.BadEndingLocked && c.Office.Paid == old && !c.Office.Restricted);
        Check(!c.Office.FillFinance(true, true, false, true) && c.Office.FillFinance(true, true, true, true));
        Check(c.Office.OpenedInquiry != null && c.Office.ContractAt < c.Office.LeftAt);
    }

    private static void DefenseAndPromises()
    {
        var c = Hearing(prior: CourtPosition.Decline);
        Check(c.Open(Scrutiny.Government, DisputeTrigger.Compulsory));
        Check(c.Negotiate(Defense.SeekCrown, answer: CourtPosition.Endorse));
        Check(c.CrownReply == CourtPosition.Decline && !c.Negotiate(Defense.SeekCrown));
        c.AdvanceTo(c.FirstAt!.Value);
        Check(c.Negative!.Yes == 24 && !c.Negotiate(Defense.Explanation));
        var blocked = Hearing();
        blocked.Office.Court.Trust.Learn(Observer.Crown, "dispute", blocked.Minute, -30);
        Check(blocked.Open(Scrutiny.Government, DisputeTrigger.Compulsory) && !blocked.CanRequestCrown);
        Check(!blocked.Negotiate(Defense.SeekCrown, answer: CourtPosition.Endorse));
        var press = Hearing();
        Check(press.Open(Scrutiny.Government, DisputeTrigger.Compulsory) && !press.Negotiate(Defense.PublishExtract));
        Check(press.Negotiate(Defense.PublishExtract, true) && press.AttendanceSample(true));
        press.AdvanceTo(press.FirstAt!.Value);
        Check(press.Phase == ConfidencePhase.MotionDefeated && press.Negative is { Yes: 23, No: 6, Absent: 16 });
        var pledge = Hearing();
        Check(pledge.Open(Scrutiny.Minister, DisputeTrigger.Compulsory) && pledge.Negotiate(Defense.Bargain));
        Check(!pledge.Negotiate(Defense.Bargain) && !pledge.KeepPromise(true));
        pledge.AdvanceTo(pledge.FirstAt!.Value);
        Check(pledge.Office.BrandtInOffice && pledge.Negative!.Yes == 23 && pledge.Promise!.Recipient == "第三十席独立议员");
        Check(pledge.Negative!.Votes.Single(v => v.Member == "member-30") is { Promised: Division.No, Actual: Division.No });
        Check(!pledge.KeepPromise(false) && pledge.KeepPromise(true) && !pledge.KeepPromise(true));
        pledge.AdvanceTo(pledge.Promise!.Due);
        Check(!pledge.Promise.Broken && !pledge.Reminder && pledge.HouseTrust == 50);
        var quorum = Hearing();
        Check(quorum.Open(Scrutiny.Government, DisputeTrigger.Compulsory) && quorum.AttendanceSample(false, true));
        quorum.AdvanceTo(quorum.FirstAt!.Value);
        Check(quorum.Phase == ConfidencePhase.NoQuorum && quorum.Negative!.Decision == CentralDecision.NoQuorum);
        Check(quorum.Office.Post!.Incumbent && !quorum.Office.Court.BadEndingLocked && !quorum.ReformAvailable);
    }
}
