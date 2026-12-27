using Nolan.Core.Chance;
using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.Ministry;

internal static partial class Program
{
    private static AdministrativeDesk Admin(decimal points = 30)
    {
        var desk = new AdministrativeDesk([
            new("meet", Days(1), [], []),
            new("old", Days(1), [], []),
            new("roll", Days(20), [Interior], ["meet"], Local: true, Cost: 5, Review: true),
            new("cash", Days(6), [Finance], ["meet"], Cost: 3),
            new("budget", Days(18), [Finance], []),
            new("joint", Days(10), [Interior, Finance], [], Cost: 8),
            new("works", Days(5), [Works], []),
            new("summary", Days(2), [], ["cash", "roll"]),
            new("personal", Days(7), [], [], CrownInquiry: true)
        ], points, appropriation: 500);
        desk.SetAuthority(true);
        return desk;
    }

    private static void OriginalNine()
    {
        var desk = Admin();
        Check(desk.OpenMinistries == 9 && desk.ChairVacancies == 1);
        Check(desk.Start("works") == OfficeBlock.Prerequisite && desk.Vacancies(Works) == 0);
        Check(desk.EstablishWorks() && !desk.EstablishWorks());
        Check(desk.OpenMinistries == 10 && desk.Vacancies(Works) == 1);
        Check(desk.Start("works") == OfficeBlock.None);
        Check(desk.Expand(Works, true) && desk.Expand(Works, true) && desk.Expand(Works, true) && !desk.Expand(Works, true));
        Check(desk.Vacancies(Works) == 3 && desk.Vacancies(Agriculture) == 1);
        Check(desk.Start("old") == OfficeBlock.None && desk.ChairVacancies == 0 && desk.Vacancies(Works) == 3);
        Check(desk.Start("meet") == OfficeBlock.Slots);
    }

    private static void TaskGraph()
    {
        var desk = Admin(10);
        Check(desk.Start("roll") == OfficeBlock.Prerequisite);
        Check(desk.Start("meet") == OfficeBlock.None);
        Check(desk.Start("meet") == OfficeBlock.Active);
        desk.AdvanceTo(Days(1));
        Check(desk.Start("meet") == OfficeBlock.Done);
        Check(desk.Start("roll") == OfficeBlock.None && desk.Start("cash") == OfficeBlock.None);
        Check(desk.PoliticalPoints == 2 && desk.ChairVacancies == 1);
        Check(desk.Start("summary") == OfficeBlock.Prerequisite);
        desk.AdvanceTo(Days(7));
        Check(desk.CompletedAt("cash") == Days(7) && desk.Running("roll"));
        Check(desk.Start("summary") == OfficeBlock.Prerequisite);
        desk.AdvanceTo(Days(22));
        Check(desk.CompletedAt("roll") == Days(21));
        Check(desk.Start("summary") == OfficeBlock.None && desk.ChairVacancies == 0);
        Check(desk.Start("joint") == OfficeBlock.Points && desk.PoliticalPoints == 2);
        Check(desk.Request(OfficeAction.Expedite, "baiyu") == OfficeBlock.Points);
        Check(desk.PoliticalPoints == 2 && desk.Vacancies(Interior) == 2);
        Throws<ArgumentException>(() => new AdministrativeDesk([new("a", 1, [], ["b"])], 1));
        Throws<ArgumentException>(() => new AdministrativeDesk([new("a", 1, [], ["b"]), new("b", 2, [], ["a"])], 1));
        Throws<ArgumentException>(() => new AdministrativeDesk([new("a", 1, [Finance, Finance], [])], 1));
        Throws<ArgumentException>(() => new AdministrativeDesk([new("a", 1, [], [], Local: true)], 1));
    }

    private static void MultipleSlots()
    {
        var desk = Admin();
        desk.Start("meet");
        desk.AdvanceTo(Days(1));
        desk.Start("cash");
        Check(desk.Start("budget") == OfficeBlock.None);
        Check(desk.Start("joint") == OfficeBlock.Slots);
        Check(desk.PoliticalPoints == 27 && desk.Vacancies(Interior) == 2 && desk.Vacancies(Finance) == 0);
        Check(desk.Cancel("cash") && !desk.Cancel("cash") && desk.PoliticalPoints == 27);
        Check(desk.Start("joint") == OfficeBlock.None);
        Check(desk.Vacancies(Interior) == 1 && desk.Vacancies(Finance) == 0);
        desk.AdvanceTo(Days(4));
        Check(desk.Request(OfficeAction.Expedite, "baiyu") == OfficeBlock.None);
        Check(desk.Request(OfficeAction.Expedite, "baiyu") == OfficeBlock.CoolingDown);
        Check(desk.Request(OfficeAction.Expedite, "capital") == OfficeBlock.None);
        Check(desk.WorkMinutes("joint") == Days(3) && desk.PoliticalPoints == 13);
        Check(!desk.Cancel("Expedite"));
        Check(desk.Cancel("joint") && desk.Vacancies(Interior) == 2 && desk.Vacancies(Finance) == 1);
        Check(desk.WorkMinutes("joint") == 0 && desk.PoliticalPoints == 13);
        Check(desk.Start("joint") == OfficeBlock.None && desk.PoliticalPoints == 5);
        desk.AdvanceTo(Days(7));
        Check(desk.Request(OfficeAction.Expedite, "baiyu") == OfficeBlock.None);
        Check(desk.WorkMinutes("joint") == Days(3));
    }

    private static void JointEfficiency()
    {
        var desk = Admin();
        desk.SetEfficiency(Interior, 120);
        desk.SetCityEfficiency(60);
        desk.Start("meet");
        desk.AdvanceTo(Days(1));
        desk.Start("roll");
        desk.AdvanceTo(Days(11));
        Check(desk.WorkMinutes("roll") == Days(9));
        Check(desk.CityStatus == "运转迟缓" && desk.DepartmentStatus(Interior) == "政令畅通");
        var branch = desk.Fork();
        Check(branch.Cancel("roll") && branch.WorkMinutes("roll") == 0 && branch.PoliticalPoints == 25);
        Check(branch.Start("roll") == OfficeBlock.None && branch.PoliticalPoints == 20);
        Check(desk.WorkMinutes("roll") == Days(9) && desk.PoliticalPoints == 25);
        desk.SetCityEfficiency(100);
        desk.AdvanceTo(Days(21) - 1);
        Check(desk.Running("roll"));
        desk.AdvanceTo(Days(21));
        Check(desk.CompletedAt("roll") == Days(21) && desk.WorkMinutes("roll") == Days(20));
        branch.AdvanceTo(Days(21));
        Check(branch.WorkMinutes("roll") == Days(9));
    }

    private static void SaveAndRestore()
    {
        var slow = Admin();
        slow.Start("meet");
        slow.AdvanceTo(Days(1));
        slow.Start("roll");
        slow.AdvanceTo(Days(5));
        var fast = slow.Fork();
        fast.ApplyAuditResearch(10);
        fast.ApplyAuditResearch(25);
        fast.ApplyAuditResearch(5);
        Check(fast.WorkMinutes("roll") == Days(4));
        var replay = fast.Fork();
        fast.AdvanceTo(Days(25));
        for (long i = Days(5) + 1; i <= Days(25); i++) replay.AdvanceTo(i);
        slow.AdvanceTo(Days(25));
        Check(slow.CompletedAt("roll") == Days(21));
        Check(fast.CompletedAt("roll") == Days(5) + Days(16) * 4 / 5);
        Check(fast.CompletedAt("roll") == replay.CompletedAt("roll"));
        Check(fast.PoliticalPoints == replay.PoliticalPoints && replay.PoliticalPoints == 25);
        Throws<ArgumentOutOfRangeException>(() => replay.AdvanceTo(0));
    }

    private static void PermissionChange()
    {
        var desk = Admin();
        desk.SetAuthority(false);
        Check(desk.Start("meet") == OfficeBlock.Authority);
        Check(desk.Request(OfficeAction.CheckContract, "baiyu") == OfficeBlock.Authority);
        desk.SetAuthority(true);
        desk.Start("meet");
        desk.AdvanceTo(Days(1));
        desk.Start("roll");
        desk.Start("old");
        desk.AdvanceTo(Days(1) + 500);
        desk.SetAuthority(false);
        Check(!desk.Cancel("roll"));
        desk.AdvanceTo(Days(2) + 500);
        Check(desk.Transferred("old") && desk.WorkMinutes("old") == Days(1) &&
            desk.WorkMinutes("roll") == Days(1) + 500);
        desk.SetAuthority(true);
        desk.AdvanceTo(Days(3));
        Check(desk.CompletedAt("old") == Days(2) && desk.PoliticalPoints == 25);
    }

    private static Cabinet Council() => new([
        new(Agenda.Routine, Proposal.CollectReports, Interior, Days(1)),
        new(Agenda.Relief, Proposal.AidFirst, Relief, Days(10), Confirm: true),
        new(Agenda.Relief, Proposal.LedgerFirst, Finance, Days(10), Confirm: true),
        new(Agenda.AdditionalBudget, Proposal.MoreFunding, Finance, Days(1), Escalation: Referral.Budget),
        new(Agenda.PreserveRoll, Proposal.PreserveRecords, Justice, Days(1), Confirm: true, PoliticalEvidence: true)
    ], ["baiyu", "union"]);

    private static void CouncilPowers()
    {
        var cabinet = Council();
        Check(!cabinet.Convene(Sitting.Council, false));
        Check(!cabinet.Convene(Sitting.Enlarged, true));
        Check(cabinet.Convene(Sitting.Standing, false));
        Check(cabinet.Adopt(Proposal.CollectReports, false, true, true));
        Check(cabinet.State(Agenda.Routine) == OrderState.InForce);
        Check(!cabinet.Adopt(Proposal.AidFirst, true, true, true));
        Check(cabinet.Convene(Sitting.Enlarged, true, scripted: true));
        Check(cabinet.Sittings[^1].Invited.SequenceEqual(["baiyu", "union"]));
        Check(cabinet.Adopt(Proposal.AidFirst, true, true, true));
        Check(cabinet.Item(Agenda.Relief)!.Dissent.Single() == Finance);
        Check(!cabinet.Adopt(Proposal.LedgerFirst, true, true, true));
        Check(!cabinet.Confirm(Agenda.Relief, false));
        Check(cabinet.Confirm(Agenda.Relief, true));
        Check(cabinet.Adopt(Proposal.MoreFunding, true, true, true));
        Check(cabinet.State(Agenda.AdditionalBudget) == OrderState.AwaitingDecision);
        Check(!cabinet.Confirm(Agenda.AdditionalBudget, true));
        Check(!cabinet.ResolveReferral(Agenda.AdditionalBudget, true, true));
        Check(cabinet.Present(new IrenaMandate().ChangeDecree(true), [Agenda.AdditionalBudget]));
        Check(!cabinet.ResolveReferral(Agenda.AdditionalBudget, true, false));
        var declined = cabinet.Fork();
        Check(declined.ResolveReferral(Agenda.AdditionalBudget, false, false));
        Check(!declined.ResolveReferral(Agenda.AdditionalBudget, true, true));
        Check(declined.State(Agenda.AdditionalBudget) == OrderState.Rejected);
        Check(cabinet.ResolveReferral(Agenda.AdditionalBudget, true, true));
        Check(cabinet.State(Agenda.AdditionalBudget) == OrderState.InForce);
        var noBudget = Council();
        noBudget.Convene(Sitting.Council, true);
        Check(noBudget.Adopt(Proposal.AidFirst, true, true, false));
        Check(noBudget.State(Agenda.Relief) == OrderState.AwaitingDecision);
    }

    private static void OrdersAndEvidence()
    {
        var cabinet = Council();
        cabinet.Convene(Sitting.Council, true);
        cabinet.Adopt(Proposal.LedgerFirst, true, true, true);
        cabinet.Adopt(Proposal.PreserveRecords, true, true, true);
        Check(!cabinet.MayCite(Agenda.PreserveRoll, true));
        Check(cabinet.Confirm(Agenda.PreserveRoll, true));
        Check(cabinet.Confirm(Agenda.Relief, true) && !cabinet.Confirm(Agenda.Relief, true));
        Check(cabinet.AdvanceTo(Days(9)).Single().Motion.Proposal == Proposal.PreserveRecords);
        var restored = cabinet.Fork();
        Check(!restored.MayCite(Agenda.Relief, true));
        Check(restored.MayCite(Agenda.PreserveRoll, true) && !restored.MayCite(Agenda.PreserveRoll, false));
        Check(restored.AdvanceTo(Days(10)).Single().Motion.Proposal == Proposal.LedgerFirst);
        Check(restored.AdvanceTo(Days(10)).IsEmpty && restored.AdvanceTo(Days(30)).IsEmpty);
        Check(cabinet.State(Agenda.Relief) == OrderState.InForce);
        Check(cabinet.AdvanceTo(Days(30)).Single().DueAt == Days(10));
    }

    private static void CredibilityByRecipient()
    {
        var trust = new OfficeTrust();
        Check(trust.Learn(Observer.Crown, "file-7", 100, 5));
        Check(!trust.Learn(Observer.Crown, "file-7", 200, 5));
        Check(trust[Observer.Crown] == 55 && trust[Observer.Ministries] == 50);
        Check(trust.HeardAt(Observer.Crown, "file-7") == 100);
        Check(trust.HeardAt(Observer.House, "file-7") == null);
        Check(trust.Learn(Observer.House, "file-7", 300, -3));
        Check(trust.Learn(Observer.Ministries, "file-7", 320, 2));
        Check(!trust.Learn(Observer.Ministries, "file-7", 340, 2));
        Check(trust[Observer.House] == 47 && trust[Observer.Ministries] == 52);
        var reliance = new AdministrativeDependence();
        Check(reliance.Record("dispatch", 1, Interior, true, true));
        Check(!reliance.Record("dispatch", 1, Interior, true));
        Check(reliance.Overall == 3 && reliance.Record("legal-process", 1, Interior, false, true));
        Check(reliance.Overall == 1 && trust[Observer.Crown] == 55);
        Check(trust.ExtraStaff(Observer.Crown, true) && !trust.ExtraStaff(Observer.Crown, false));
        Check(trust.MonthEnd(1, -5, 1, 0) && !trust.MonthEnd(1, -5, 1, 0));
        Check(trust[Observer.Crown] == 54 && trust[Observer.House] == 48 && trust[Observer.Ministries] == 52);
    }

    private static void SpecialInquiry()
    {
        var desk = Admin();
        var file = new ProcurementRecord(true, true, 3, 8, Days(7) + 1);
        desk.SetAuthority(true, false, true);
        Check(desk.Start("personal") == OfficeBlock.Authority);
        Check(desk.Request(OfficeAction.CheckContract, "grant") == OfficeBlock.None);
        Check(!file.ExchangeProven(desk, "personal"));
        desk.SetAuthority(true, true, false);
        Check(desk.Start("personal") == OfficeBlock.Authority);
        desk.SetAuthority(true, true, true);
        Check(!file.ExchangeProven(desk, "personal"));
        Check(desk.Start("personal") == OfficeBlock.None);
        desk.AdvanceTo(Days(7));
        Check(file.PayeeKnown(desk.Minute) && !file.ExchangeProven(desk, "personal"));
        desk.AdvanceTo(Days(7) + 1);
        Check(file.ExchangeProven(desk, "personal"));
        Check(!(file with { ActualExchange = false }).ExchangeProven(desk, "personal"));
        Check(!(file with { AgreementPreserved = null }).ExchangeProven(desk, "personal"));
        Check(!(file with { AgreementSeen = 1 }).ExchangeProven(desk, "personal"));
        Check(!file.ExchangeProven(desk, "meet"));
        desk.SetAuthority(false, true, true);
        Check(!file.ExchangeProven(desk, "personal") && file.PayeeKnown(desk.Minute));
    }

    private static void OneFund()
    {
        var first = new ReliefAccount().Transfer(100);
        Check(first.AtCity == 100 && first.Delivered == 0 && first.Transfer(100) == first);
        var diverted = first.Distribute(80, 20);
        Check(diverted.AtCity == 0 && diverted.HouseholdGap == 20);
        var recovered = diverted.RecoverTo(12);
        Check(recovered.AtCity == 12 && recovered.Delivered == 80 && recovered.Unrecovered == 8);
        var paid = recovered.ReissueTo(12);
        Check(paid.AtCity == 0 && paid.Delivered == 92 && paid.HouseholdGap == 8);
        Check(paid.Distribute(80, 20).RecoverTo(12).ReissueTo(12) == paid);
        Check(paid.Transferred == paid.Delivered + paid.AtCity + paid.Unrecovered);
        Throws<InvalidOperationException>(() => first.Distribute(81, 20));
        Throws<InvalidOperationException>(() => paid.ReissueTo(13));
        Throws<InvalidOperationException>(() => first.Transfer(150));
        Throws<ArgumentOutOfRangeException>(() => first.Transfer(3.005m));
        Throws<ArgumentOutOfRangeException>(() => recovered.RecoverTo(21));
    }

    private static void VerificationSources()
    {
        const RecordSource registered = RecordSource.CityList;
        Check(RegisterReview.Check(1000, 800, RegisterCause.Erasure, 0, registered) is
            { Eligible: null, Missing: null, Cause: RegisterCause.Unresolved });
        var census = registered | RecordSource.Census;
        Check(RegisterReview.Check(1000, 900, RegisterCause.Address, 0, census).Missing == 100);
        foreach (var cause in Enum.GetValues<RegisterCause>())
            Check(RegisterReview.Check(1000, 800, cause, 0, census) is
                { Missing: 200, Cause: RegisterCause.Unresolved, TheftProven: false });
        var altered = census | RecordSource.OldRegister | RecordSource.DeletionInstruction;
        Check(RegisterReview.Check(1000, 800, RegisterCause.Erasure, 20, altered) is
            { Cause: RegisterCause.Erasure, TheftProven: false });
        var traced = altered | RecordSource.Treasury | RecordSource.PayeeTrace;
        Check(RegisterReview.Check(1000, 800, RegisterCause.Erasure, 20, traced).TheftProven);
        Check(!RegisterReview.Check(1000, 800, RegisterCause.Erasure, 0, traced).TheftProven);
        Throws<ArgumentOutOfRangeException>(() => RegisterReview.Check(999, 1000, RegisterCause.Address, 0, census));
    }

    private static void SignalQuality()
    {
        int falseAlerts = 0, misses = 0, revisedFalse = 0, revisedMiss = 0;
        for (ulong seed = 0; seed < 512; seed++)
        {
            var ordinary = new ChanceSession(seed);
            var improved = new ChanceSession(seed);
            if (RegisterReview.Flag(ordinary, "good", false, false)) falseAlerts++;
            if (!RegisterReview.Flag(ordinary, "bad", true, false)) misses++;
            if (RegisterReview.Flag(improved, "good", false, true)) revisedFalse++;
            if (!RegisterReview.Flag(improved, "bad", true, true)) revisedMiss++;
            var other = ChanceSession.RestoreForPlayer(ordinary.Capture(), seed + 1);
            Check(RegisterReview.Flag(other, "bad", true, true) == RegisterReview.Flag(ordinary, "bad", true, false));
        }
        Check(falseAlerts > revisedFalse && revisedFalse > 0 && misses > revisedMiss && revisedMiss > 0);
    }
}
