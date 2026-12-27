using Nolan.Core.Winter.Office;

internal static partial class Program
{
    private const string ElmArrival = "seal sign first second";
    private const string PetitionCourt = ElmArrival + " contest guard finish";
    private const string LocalReplies = PetitionCourt + " reserve keep finish";
    private const string ElmEmergency = LocalReplies + " consult decline finish";
    private const string LastMinute = ElmEmergency + " stand consent finish";
    private const string ElmSettlementPath = ElmArrival + " accord list finish";
    private const string ElmPay = " transfer investigate publish propose vote budget claim";
    private static readonly ElmConflictInput HouseTrial = new(false);
    private static ElmConflictView Elm(string path, ElmConflictInput? sample = null) =>
        WinterOffice.ElmConflict(sample ?? HouseTrial, path.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static void ElmOrders()
    {
        long start = DecreeSession.At(new(1035, 11, 6)) + 1080;
        foreach (bool reverse in new[] { false, true })
        foreach (int office in new[] { 0, 1, 2 })
        foreach (bool risk in new[] { false, true })
        {
            var input = new ElmConflictInput(false, reverse, Mandate: office, Risk: risk);
            var initial = Elm("", input);
            var draft = Elm("seal", input);
            var signed = Elm("seal sign", input);
            var once = Elm("seal sign first", input);
            var both = Elm(ElmArrival, input);
            Check(initial.Stage == "reply" && initial.Minute == start);
            Check(initial.Choices.Select(x => x.Id).SequenceEqual(["direct", "permit", "seal"]));
            Check(draft.Drafted && !draft.Signed && draft.DraftAt == start + 20);
            Check(signed.Signed && signed.SignedAt == start + 60 && signed.DemandAt == null && signed.SealAt == null);
            Check(once.SealAt == (reverse ? start + 90 : null) && once.DemandAt == (reverse ? null : start + 90));
            Check(!once.Frozen && !once.Ruptured && once.CrisisSlots == 0);
            Check(both.DemandAt == (reverse ? start + 120 : start + 90));
            Check(both.SealAt == (reverse ? start + 90 : start + 120));
            Check(both.Frozen && both.Ruptured && !both.Transferred && both.TakeoverAt == start + 120);
            Check(both is { Stage: "direction", Phase: 1, CrisisSlots: 1, ActiveSlots: 0 });
            Check(both.PrimaryDays > once.PrimaryDays && both.OrdinaryRolls == 0 && !both.Objected);
            Check(both.CrisisCosts == 0 && both.OriginalCosts == (office == 2 ? .02m : .03m));
            Check(both.Routine == OrderState.AwaitingSignature && both.LostPower == (office == 2));
            Check(both.MustCountersign == (office == 1));
            Check(both.Choices.All(x => x.Id is not ("refuse" or "approve" or "force")));
        }
    }

    private static void ElmDirectRoutes()
    {
        foreach (var (input, path) in new (ElmConflictInput, string)[]
        {
            (new(true), "file"), (HouseTrial, "direct"), (HouseTrial, "permit")
        })
        {
            var page = Elm(path, input);
            Check(page.Stage == "transfer" && !page.Transferred && !page.Ruptured && !page.Frozen);
            Check(page.Direct == (path == "direct") && page.SpecialPermit == (path == "permit"));
            Check(page.Prestige == (path == "direct" ? 70 : 75));
            Check(page.CourtAccepted == input.CourtWin && (page.DemandAt == null) == input.CourtWin);
            Check(page.SealAt == null && !page.Signed && page.RulingAt == null);
            var received = Elm(path + " transfer", input);
            Check(received.Transferred && received.Recipient == (input.CourtWin ? "帝国法院" : "中央议会"));
            Check(!received.Investigated && !received.PublicFindings && !received.Budgeted &&
                !received.Proposed && received.Paid == 0);
            var report = Elm(path + " transfer investigate", input);
            Check(report.Investigated && (report.RulingAt != null) == input.CourtWin && !report.PublicFindings);
            Check(report.Choices.Any(x => x.Id == "limit") != input.CourtWin);
            var closed = Elm(path + ElmPay, input);
            Check(closed.Closed && closed.PublicFindings && closed.Paid == 2000 && closed.ActiveSlots == 2);
            Check(!closed.PowerStruggle && !closed.Settled && !closed.Ruptured && closed.TakeoverAt == null);
        }
        var passed = Elm("", new(true));
        Check(passed.Choices.Single().Id == "file");
        Throws<ArgumentException>(() => Elm("seal", new(true)));
        Throws<ArgumentException>(() => Elm("file"));
        Throws<ArgumentException>(() => Elm("file transfer investigate limit", new(true)));
        var confidential = Elm("permit transfer investigate limit propose vote defer");
        Check(confidential.Closed && confidential.BillPassed && !confidential.PublicFindings && !confidential.Budgeted);
    }

    private static void ElmSeparation()
    {
        const string known = "direct transfer investigate publish";
        Check(Elm(known) is { PublicFindings: true, Proposed: false });
        Check(Elm(known + " propose") is { Proposed: true, BillPassed: false });
        Check(Elm(known + " propose vote") is { BillPassed: true, Budgeted: false, Paid: 0 });
        var authorized = Elm(known + " propose vote budget");
        Check(authorized is { Budgeted: true, Paid: 0 });
        var held = Elm(known + " propose vote budget wait");
        Check(held is { Closed: true, Paid: 0 } && held.Cash == authorized.Cash);
        var paid = Elm(known + " propose vote budget claim");
        Check(paid.Cash == authorized.Cash + 3 * 8 - 2000);
        Check(paid.Paid == 2000 && paid.Cash == 12000 + paid.Production * 2 - paid.Salaries - paid.RailwayPaid - paid.Paid);
        Throws<ArgumentException>(() => Elm(known + " budget"));
        Throws<ArgumentException>(() => Elm(known + " propose vote claim"));
        Throws<ArgumentException>(() => Elm("direct" + ElmPay + " claim"));
    }

    private static void ElmWorkingClock()
    {
        var at = Elm(ElmArrival);
        var mid = Elm(ElmArrival + " contest");
        Check(mid.Stage == "terms" && mid.Direction == "contest" && mid.Phase == 1);
        Check(mid.Minute - at.Minute == 1440 && mid.CrisisDays == 1 && mid.ActiveSlots == 1);
        Check(mid.Routine == OrderState.InForce);
        var pending = Elm(ElmArrival + " contest guard");
        Check(pending.Minute == mid.Minute && pending.CrisisCosts == mid.CrisisCosts);
        Check(pending.Choices.Single().Id == "finish" && pending.CrisisSlots == 1);
        var hearing = Elm(PetitionCourt);
        Check(hearing.Phase == 2 && hearing.Direction == "" && hearing.CourtAccepted && hearing.RulingAt == null);
        Check(hearing.Routine == OrderState.Completed && hearing.CrisisCosts == .28m && hearing.CrisisDays == 14);
        Check(hearing.OriginalCosts == at.OriginalCosts && at.PrimaryDays == hearing.PrimaryDays &&
            at.SecondaryDays == hearing.SecondaryDays && hearing.TakeoverAt == at.TakeoverAt);
        Check(hearing.RailwayDays == at.RailwayDays + 14 && hearing.RailwayPaid == 168 &&
            hearing.Salaries == 560 && hearing.Production == 420 && hearing.Cash == 12000 + 8 * 14);
        Check(hearing.Points == 30 + 14 * .25m - .03m - .28m);
        Check(Elm(LocalReplies) is { Phase: 3, CrisisDays: 28, CrisisCosts: .56m });
        Check(Elm(ElmEmergency) is { Phase: 4, CrisisDays: 56, CrisisCosts: 1.12m });
        Throws<ArgumentException>(() => Elm(ElmArrival + " contest accord"));
        Throws<ArgumentException>(() => Elm(ElmArrival + " contest finish"));
        Throws<ArgumentException>(() => Elm(ElmArrival + " contest guard judicial"));
        Throws<ArgumentException>(() => Elm(PetitionCourt + " second"));
    }

    private static void ElmAdministration()
    {
        foreach (var (office, action, handover) in new[] { (0, "chair", "report"), (1, "cabinet", "statute"), (2, "local", "preserve") })
        foreach (bool risk in new[] { false, true })
        {
            var sample = new ElmConflictInput(false, Mandate: office, Risk: risk);
            var start = Elm(ElmArrival, sample);
            Check(start.CanChair == (office != 2) && start.CanIssue == (office != 2));
            Check(start.RequiredRole(action) == "Ilena" && start.RequiredRole("contest") == "Oswin");
            Check(start.Choices.Where(x => x.Id is "chair" or "cabinet" or "local").Single().Id == action);
            var next = Elm(ElmArrival + " " + action, sample);
            Check(next.AdministrativeAction == action && next.Minute == start.Minute);
            Throws<ArgumentException>(() => Elm(ElmArrival + $" {action} {action}", sample));
            var trial = Elm(PetitionCourt, sample);
            Check(trial.OrdinaryRolls == (office == 1 && risk ? 1 : 0));
            Check(trial.Objected == (office == 1 && risk));
            Check(trial.Routine == OrderState.Completed && trial.TakeoverAt == start.TakeoverAt);
            var settled = Elm(ElmSettlementPath + " " + handover + ElmPay, sample);
            Check(settled.Partial == (office == 0) && settled.LostPower == (office == 2));
            Check(settled.CanIssue == start.CanIssue && settled.CanChair == start.CanChair);
            Check(settled.OrdinaryRolls == trial.OrdinaryRolls && settled.Paid == 2000);
            if (office != 0) Throws<ArgumentException>(() => Elm(ElmSettlementPath + " report", sample));
        }
    }
}
