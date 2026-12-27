using Nolan.Core.Winter.Office;

internal static partial class Program
{
    private static void TwoBallots()
    {
        var c = FirstMotion();
        var court = c.Office.Court;
        var post = c.Office.Post!;
        Check(c.Negative is { Yes: 24, No: 22, Decision: CentralDecision.Passed } && c.Office.Restricted);
        Check(c.Office.Can(MinistryTask.Routine) && !c.Office.Can(MinistryTask.DomesticProgramme));
        Check(post.Spirit is { Count: 2, Restraint: GovernmentRestraint.Caretaker } && !court.BadEndingLocked);
        Check(!c.Open(Scrutiny.Government, DisputeTrigger.Compulsory) && !c.PledgeReform() && !c.Order());
        Check(c.Restructure(CoalitionChange.ReplaceFinance) && !c.ReformAvailable && !c.Office.BrandtInOffice);
        Check(!c.Restructure(CoalitionChange.Policy) && !c.Office.FillFinance(true, true, true, true));
        Check(c.PledgeReform() && !c.PledgeReform() && c.Promise!.Recipient == "审计派第十七席议员");
        c.AdvanceTo(c.LastAt!.Value - 1);
        Check(c.Positive == null && c.Office.Restricted && !c.Office.AppointedAt.HasValue);
        c.AdvanceTo(c.Minute + 1);
        Check(c.Phase == ConfidencePhase.Restored && c.Office.Can(MinistryTask.DomesticProgramme));
        Check(c.Positive is { Yes: 24, No: 22, Decision: CentralDecision.Passed, Question: HouseQuestion.RestoreGovernment });
        Check(c.Positive!.Votes.Single(v => v.Member == "member-17").Promised == Division.Yes);
        Check(c.Negative!.Question == HouseQuestion.RemoveGovernment && c.Office.LeftAt == c.FirstAt);
        Check(c.Office.AppointedAt == c.LastAt && c.Office.Paid.Delivered == 8000 && !c.Office.MayAskBrandt);
        Check(post.Spirit.Count == 1 && post.Spirit.Coordination == post.Spirit.Version.Coordination);
        Check(court.Desk.PoliticalPoints == 15 && c.Archive.Length >= 6 && post.PromiseAt.HasValue);
        c.AdvanceTo(c.Promise!.Due - 1);
        Check(c.Reminder && !c.Promise.Broken);
        c.AdvanceTo(c.Minute + 1);
        Check(!c.Reminder && c.Promise.Broken && c.HouseTrust == 46 && !c.KeepPromise(true));
        c.AdvanceTo(c.Minute + Days(4));
        Check(c.HouseTrust == 46 && c.Phase == ConfidencePhase.Restored && post.Incumbent);
        var vacant = FirstMotion();
        Check(vacant.Restructure(CoalitionChange.Policy) && vacant.RegisterVacancy() && !vacant.RegisterVacancy());
        vacant.AdvanceTo(vacant.LastAt!.Value);
        Check(vacant.Positive is { Yes: 23, No: 22, Threshold: 23, Decision: CentralDecision.Passed });
        Check(vacant.Positive!.Sitting.Roster is { IncumbentCount: 45, StatutorySeatCount: 46 });
        Check(vacant.Negative!.Votes.Length == 46 && vacant.Negative.Threshold == 24);
        Check(!vacant.Office.Restricted && vacant.Office.BrandtInOffice && vacant.Office.Post!.Spirit.Count == 1);
    }

    private static ConfidenceCrisis FailedReform(bool report = false)
    {
        var c = FirstMotion(report);
        Check(c.Restructure(CoalitionChange.Policy));
        c.AdvanceTo(c.LastAt!.Value);
        Check(c.Positive is { Yes: 23, No: 23, Threshold: 24, Decision: CentralDecision.Rejected });
        Check(!c.Positive!.DecideTie(true) && !c.Positive.CastingVote.HasValue);
        Check(c.Phase == ConfidencePhase.RemovalPending && c.Office.Post!.Incumbent);
        Check(!c.Office.Court.BadEndingLocked && !c.Restructure(CoalitionChange.ReplaceFinance));
        return c;
    }

    private static void RetentionCrisis()
    {
        var c = FailedReform();
        var law = c.Office.Post!.Terms;
        int prestige = c.Office.Court.Prestige;
        Check(c.Retain() && !c.Retain() && !c.Propose() && !c.Order());
        Check(c.Office.Restricted && c.Office.Post.Spirit is { Count: 2, Restraint: GovernmentRestraint.Deadlock });
        Check(c.OpenCrisisFile(Executive.Emperor) && c.OpenCrisisFile(Executive.Princess));
        Check(!c.OpenCrisisFile(Executive.Emperor) && !c.Office.Court.Take(CrisisPath.ConveneCouncil));
        var first = c.Negative;
        var last = c.Positive;
        c.AdvanceTo(c.Minute + Days(30));
        Check(c.Office.Post.Terms == law && c.Office.Post.Incumbent && c.Office.Court.Prestige == prestige);
        Check(!c.Office.Court.BadEndingLocked && !c.ReformAvailable && !c.Restructure(CoalitionChange.Policy));
        Check(!c.Open(Scrutiny.Government, DisputeTrigger.Compulsory) && first == c.Negative && c.Positive == last);
    }

    private static void LossOfOffice()
    {
        foreach (bool report in new[] { false, true })
        {
            var c = FailedReform(report);
            var post = c.Office.Post!;
            var court = c.Office.Court;
            Check(c.Propose() && !c.Retain() && !c.Order());
            Check(!c.VerifyRemoval(report, true, false));
            Check(c.VerifyRemoval(!report, report, report) && !c.VerifyRemoval(true, true, true));
            Check(c.Order() && !c.Order());
            c.AdvanceTo(post.DismissalAt!.Value - 1);
            Check(post.Incumbent && c.Office.Restricted && !court.BadEndingLocked);
            Check(c.Office.Can(MinistryTask.Routine) && !court.Take(CrisisPath.ConveneCouncil));
            c.AdvanceTo(c.Minute + 1);
            Check(c.Phase == ConfidencePhase.Dismissed && !post.Incumbent && court.LostAt == c.Minute);
            Check(post.OfficeExists && post.Spirit.Count == 1 && !c.Office.Can(MinistryTask.Routine));
            Check(court.LostBy == OfficeLoss.Dismissal && court.BadEndingLocked && court.Papers.ReturnOriginal("register"));
            Check(court.Take(CrisisPath.ConveneCouncil) && court.Take(CrisisPath.CityStatement));
            Check(court.BadEndingLocked && !c.OpenCrisisFile(Executive.Princess));
            Check(!c.Restructure(CoalitionChange.Policy) && !c.Retain() && c.Office.Paid.Delivered == 8000);
        }
    }

    private static void DistinctMotions()
    {
        foreach (bool billPassed in new[] { false, true })
        foreach (bool backGovernment in new[] { false, true })
        {
            var c = Hearing();
            var draft = new MinistryBill(c.Office, BillKind.Treasury);
            Check(!c.Open(Scrutiny.Government, DisputeTrigger.Stake, bill: draft));
            Check(draft.FileNeeds(true) && draft.Prepare(true) && draft.Submit(Filing.Government));
            Check(draft.Agenda.Open() && draft.Schedule());
            Check(!Hearing().Open(Scrutiny.Government, DisputeTrigger.Stake, bill: draft));
            Check(c.Open(Scrutiny.Government, DisputeTrigger.Stake, bill: draft));
            Throws<InvalidOperationException>(() => c.AdvanceTo(c.FirstAt!.Value));
            Check(c.DecideBill(billPassed) && !c.DecideBill(!billPassed));
            if (backGovernment) Check(c.Negotiate(Defense.Explanation));
            c.AdvanceTo(c.FirstAt!.Value);
            Check(draft.Effective == billPassed && (draft.Authorized == 2000) == billPassed);
            Check(c.Office.Restricted != backGovernment && c.Negative!.IsConfidence);
            Check(c.Negative!.CastingVote == null && draft.Roll!.CastingVote == (billPassed ? null : false));
        }
    }

    private static void ConfidencePlay()
    {
        int ends = Traverse(WinterOffice.Confidence);
        Console.WriteLine($"Confidence endings {ends}");
        Check(ends > 65);
        static ReformView Read(string suffix) =>
            WinterOffice.Confidence(("cabinet government motion " + suffix).Split(' '));
        Check(Read("explain vote").Detail.Contains("23 赞成"));
        Check(Read("disclose vote").Detail.Contains("16 缺席"));
        const string defeat = "wait vote reform tie final";
        Check(Read(defeat).Title.Contains("未能恢复"));
        Check(Read(defeat + " propose confirm order").Detail.Contains("尚未锁定"));
        Check(Read(defeat + " propose confirm order effect").Title.Contains("锁定"));
        Throws<ArgumentException>(() => Read("wait vote vote"));
        Throws<ArgumentException>(() => Read("wait vote replace reform"));
        Throws<ArgumentException>(() => Read(defeat + " insist reform"));
        Throws<ArgumentException>(() => Read(defeat + " insist final"));
        Throws<ArgumentException>(() => Read(defeat + " insist prestige"));
        Throws<ArgumentException>(() => Read(defeat + " propose confirm order effect insist"));
        Throws<ArgumentException>(() => WinterOffice.Confidence("limited", "minister"));
        Throws<ArgumentException>(() => WinterOffice.Confidence("executive", "government"));
        Throws<ArgumentException>(() => WinterOffice.Confidence("decree", "censure"));
    }
}
