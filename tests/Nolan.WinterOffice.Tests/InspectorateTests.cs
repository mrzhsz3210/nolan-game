using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.Executive;
using static Nolan.Core.Winter.Office.TakeoverKind;
using static Nolan.Core.Winter.Office.LocalDomain;
using static Nolan.Core.Winter.Office.DecisionMaker;

internal static partial class Program
{
    private static long Days(int days) => (long)days * AdministrativeDesk.Day;

    private static void LimitedRule()
    {
        var city = new LocalAdministration("baiyu", 0);
        Check(!city.Begin(Emperor, Limited, Works, Days(60)));
        city.SetRights(new(Works, Finance));
        Check(!city.Begin(Emperor, Limited, Works, Days(60)));
        city.SetRights(new(Works, Works));
        Check(!city.Begin(Princess, Limited, Works, Days(60)));
        Check(!city.Begin(Emperor, Limited, Works | Civil, Days(60)));
        Check(!city.Begin(Emperor, Limited, Works, Days(60), suspend: true));
        Check(city.Begin(Emperor, Limited, Works, Days(60)));
        Check(city.Council == LocalCouncil.Sitting && city.Loyalty == 0);
        Check(city.CanAdminister(Emperor, Works));
        Check(!city.CanAdminister(Princess, Works) && city.CanAdminister(Princess, Works, true));
        Check(!city.CanAdminister(Emperor, Finance));
        Check(!city.CanAdminister(Princess, All, true));
        Check(!city.Extend(Emperor, Days(100), false));
        Check(!city.Extend(Princess, Days(100), true));
        Check(city.Extend(Emperor, Days(100), true)); // 不套署理官的九十日上限。
        city.AdvanceTo(Days(100) - 1);
        Check(city.CanAdminister(Emperor, Works));
        city.AdvanceTo(Days(100));
        Check(!city.CanAdminister(Emperor, Works));
        Check(!city.Extend(Emperor, Days(110), true));
        Check(city.Council == LocalCouncil.Sitting);
    }

    private static void EmergencyRule()
    {
        var city = new LocalAdministration("baiyu", 30);
        Check(!city.Begin(Emperor, Emergency, All, Days(10)));
        city.SetRights(new(All, All, Emergency: true));
        Check(!city.Begin(Emperor, Limited, All, Days(10)));
        Check(!city.Begin(Emperor, Emergency, All, Days(10), suspend: true));
        Check(city.Begin(Emperor, Emergency, All, Days(10)));
        Check(city.CanAdminister(Emperor, Finance | Civil));
        Check(city.Council == LocalCouncil.Sitting);
        city.AdvanceTo(Days(10));
        city.SetRights(new(Emergency: true, Suspend: true, Dissolve: true));
        Check(city.Begin(Emperor, Emergency, Civil, Days(20), suspend: true));
        Check(city.Council == LocalCouncil.Suspended && !city.DissolveCouncil(Emperor));
        city.AdvanceTo(Days(25));
        Check(city.Council == LocalCouncil.Sitting);
        Throws<ArgumentOutOfRangeException>(() => city.AdvanceTo(0));
    }

    private static void LongTermControl()
    {
        foreach (bool fast in new[] { true, false })
        {
            var city = new LocalAdministration("baiyu", 30, 2);
            city.SetRights(new(LongTerm: true, Dissolve: true));
            city.AdvanceTo(74);
            Check(city.Begin(Emperor, LongTerm, All, null));
            Check(city.Council == LocalCouncil.Sitting);
            Check(!city.DissolveCouncil(Princess) && city.DissolveCouncil(Emperor));
            if (!fast)
            {
                city.AdvanceTo(Days(30) + 74);
                Check(city.MaintenanceLeft == 1);
                city.AdvanceTo(Days(90) + 73);
                Check(city.MaintenanceLeft == 0 && city.Tenure != null);
            }
            city.AdvanceTo(Days(90) + 74);
            Check(city.MaintenanceLeft == 0 && city.Tenure == null);
            Check(city.Council == LocalCouncil.Dissolved);
            Check(!city.Begin(Emperor, LongTerm, All, null));
        }
    }

    private static void TaxAndLoyalty()
    {
        var city = new LocalAdministration("baiyu", 51);
        Check(city.MonthEnd(1, 100) && !city.MonthEnd(1, 100));
        Check(city.Loyalty == 52 && city.WillCooperate(false, false, 50));
        Check(city.RecordEvent("vote", -4) && !city.RecordEvent("vote", -4));
        Check(!city.WillCooperate(false, false, 50));
        Check(city.WillCooperate(true, false, 50));
        Check(!city.WillCooperate(true, true, 50));
        Check(LocalAdministration.CheckTax(100, 60, 8, 12) == TaxFinding.WithinTerm);
        Check(LocalAdministration.CheckTax(100, 60, 12, 12) == TaxFinding.WithinTerm);
        Check(LocalAdministration.CheckTax(100, 60, 13, 12) == TaxFinding.Unexplained);
        Check(LocalAdministration.CheckTax(100, 60, 13, 12, cashShort: true) == TaxFinding.Unable);
        Check(LocalAdministration.CheckTax(100, 60, 13, 12, lawfulDispute: true) == TaxFinding.UnderReview);
        Check(LocalAdministration.CheckTax(100, 60, 13, 12, provenRefusal: true) == TaxFinding.Defiance);
        Check(LocalAdministration.CheckTax(100, 100, 13, 12) == TaxFinding.Paid);
        Throws<ArgumentOutOfRangeException>(() => LocalAdministration.CheckTax(100, 10.004m, 1, 4));
    }

    private static Inspectorate Built(InspectionAct act = InspectionAct.Charter)
    {
        var institution = new Inspectorate();
        Check(institution.Establish(true, true));
        if (act != InspectionAct.Charter) Check(institution.Enact(act, true, true));
        return institution;
    }

    private static CaseRequest Case(string id, bool major = false) =>
        new(id, Subject.CentralGrant, "baiyu", [Charge.Neglect], major);

    private static void OrdinaryCases()
    {
        var office = Built();
        Check(office.Open(Case("a"), 12, CaseOrigin.Routine));
        Check(!office.Open(Case("a"), 12, CaseOrigin.Routine));
        Check(office.Summary(12) is { Open: 1, Established: 0 });
        Check(!office.Assess("a", Charge.Diversion, Proof.Voucher));
        Check(office.Assess("a", Charge.Neglect, Proof.Receipt | Proof.DeadlineMissed));
        Check(!office.Assess("a", Charge.Neglect, Proof.Alibi));
        Check(!office.DisposeCase("a", Substitute, Sanction.Warning));
        Check(office.DisposeCase("a", Principal, Sanction.Warning));
        Check(office.File("a") is { Status: Finding.Established, Disposition: Sanction.Warning });
        Check(!office.DisposeCase("a", Principal, Sanction.Removal));
        Check(!office.Open(Case("b") with { Charges = [Charge.Neglect, Charge.InflatedBill] },
            12, CaseOrigin.Routine));
    }

    private static void InstitutionAndAct()
    {
        var office = new Inspectorate();
        Check(!office.MayInspect(Subject.CentralGrant));
        Check(!office.Establish(true, false) && !office.Establish(false, true));
        Check(office.Establish(true, true) && !office.Establish(true, true));
        Check(!office.Enact(InspectionAct.Parliamentary, false, false));
        Check(office.MayInspect(Subject.CentralGrant) && office.MayInspect(Subject.Ministry));
        Check(!office.MayInspect(Subject.Municipality));
        Check(!office.Enact(InspectionAct.Parliamentary, true, false));
        Check(!office.MayInspect(Subject.PublicContract));
        foreach (var act in Enum.GetValues<InspectionAct>().Where(a => a != InspectionAct.Charter))
        {
            var branch = office.Fork();
            Check(branch.Enact(act, true, true));
            Check(branch.MayInspect(Subject.PublicContract) && branch.MayInspect(Subject.Municipality));
            Check(branch.MayInspect(Subject.FundedBody));
            foreach (var subject in new[] { Subject.PrivateRecords, Subject.Member, Subject.Army, Subject.Royal })
                Check(!branch.MayInspect(subject));
            Check(!branch.Enact(InspectionAct.Charter, true, true));
        }
        Check(office.Act == InspectionAct.Charter);
    }

    private static void InitiativeAndStay()
    {
        var office = Built();
        Check(!office.Open(Case("a", true), 12, CaseOrigin.Routine));
        var desk = new AdministrativeDesk([], 8);
        Check(!office.Open(Case("a", true), 12, CaseOrigin.Player, desk));
        desk.SetAuthority(true);
        Check(office.Open(Case("a", true), 12, CaseOrigin.Player, desk));
        Check(desk.PoliticalPoints == 4 && desk.ChairVacancies == 1);
        Check(!office.Open(Case("b"), 12, CaseOrigin.Player, desk));
        Check(desk.PoliticalPoints == 4 && office.File("b") == null);
        desk.AdvanceTo(Days(3));
        Check(office.Open(Case("b"), 12, CaseOrigin.Player, desk));
        Check(!office.Open(Case("c") with { Target = "capital" }, 12, CaseOrigin.Player, desk));
        Check(desk.PoliticalPoints == 0);
        desk.SetAuthority(false);
        Check(!office.SetStay("a", true, SuspensionGround.CabinetRequest));
        Check(!office.SetStay("a", true, SuspensionGround.Reassignment));
        Check(office.SetStay("a", true, SuspensionGround.CourtStay));
        Check(!office.Assess("a", Charge.Neglect, Proof.Alibi));
        Check(office.SetStay("a", false, SuspensionGround.CourtStay));
        Check(office.Interim("a", Principal, InterimAction.Decline));
        Check(office.Assess("a", Charge.Neglect, Proof.Alibi));
        Check(office.File("a") is { Status: Finding.Unfounded, ProjectDelayDays: 0 });
        var independent = Built(InspectionAct.Independent);
        Check(independent.Open(Case("a", true), 12, CaseOrigin.Routine));
    }

    private static void ChargesAndDisclosure()
    {
        var office = Built(InspectionAct.Parliamentary);
        var request = Case("v", true) with { Charges = [Charge.InflatedBill, Charge.ImproperExchange] };
        Check(office.Open(request, 12, CaseOrigin.SpecialEvent));
        Check(office.Interim("v", Principal, InterimAction.SuspendPayment));
        Check(!office.Interim("v", Principal, InterimAction.PreservePapers));
        Check(office.Assess("v", Charge.InflatedBill, Proof.InflatedInvoice | Proof.PriceComparison));
        Check(office.File("v") is { Status: Finding.Open, Sent: Notice.None });
        Check(!office.DisposeCase("v", Principal, Sanction.Removal));
        Check(office.Assess("v", Charge.ImproperExchange, Proof.Beneficiary));
        var file = office.File("v")!;
        Check(file.Status == Finding.Established && file.Allegations[Charge.ImproperExchange].Verdict == Finding.Inconclusive);
        Check(file.Sent == (Notice.House | Notice.Public) && file.ProjectDelayDays == 3);
        Check(office.Publish("v", Principal, Notice.Crown));
        Check(!office.Publish("v", Principal, Notice.Public));
        Check(office.File("v")!.Sent == (Notice.Crown | Notice.House | Notice.Public));
        Check(office.Summary(12).Batch.Length == 0);
        Check(office.Open(Case("f", true), 12, CaseOrigin.SpecialEvent));
        Check(office.Interim("f", Principal, InterimAction.SuspendPayment));
        Check(office.Assess("f", Charge.Neglect, Proof.Alibi));
        Check(office.File("f") is { Status: Finding.Unfounded, ProjectDelayDays: 3 });
    }

    private static void LegalRecusal()
    {
        foreach (var act in new[] { InspectionAct.Administrative, InspectionAct.Independent })
        {
            var office = Built(act);
            Check(office.Open(Case("r", true) with { Conflict = Conflict.PreviousRole, Senior = true },
                12, CaseOrigin.SpecialEvent));
            Check(office.File("r")!.Recused == (act == InspectionAct.Independent));
            if (act == InspectionAct.Administrative) Check(office.Recuse("r"));
            Check(!office.Interim("r", Principal, InterimAction.SuspendPayment));
            Check(office.Interim("r", Substitute, InterimAction.PreservePapers));
            Check(office.File("r")!.PapersSecured);
            Check(office.Assess("r", Charge.Neglect, Proof.Receipt | Proof.DeadlineMissed));
            Check(!office.DisposeCase("r", Principal, Sanction.Warning));
            Check(office.DisposeCase("r", Substitute, Sanction.Removal));
            Check(office.File("r")!.Disposition == Sanction.Submitted);
            Check(office.Open(Case("direct") with { Conflict = Conflict.DirectInterest }, 12, CaseOrigin.Routine));
            Check(office.File("direct")!.Recused);
        }
    }

    private static void MonthlyBatch()
    {
        var office = Built();
        for (int i = 0; i < 37; i++)
        {
            string id = $"case-{i}";
            Check(office.Open(Case(id, i < 2), 12, CaseOrigin.SpecialEvent));
            if (i < 31)
                Check(office.Assess(id, Charge.Neglect, i < 19 ? Proof.Receipt | Proof.DeadlineMissed :
                    i < 26 ? Proof.Receipt : Proof.Alibi));
        }
        var report = office.Summary(12);
        Check(report is { Received: 37, Established: 19, Inconclusive: 7, Unfounded: 5, Open: 6, MajorEstablished: 2 });
        Check(report.Batch.Length == 17 && !report.Batch.Contains("case-0"));
        Check(office.Summary(11).Received == 0);
        Check(office.DisposeBatch(12, Principal, Sanction.Warning) == 17);
        Check(office.DisposeBatch(12, Principal, Sanction.Removal) == 0);
        Check(report.Batch.Length == 17 && office.Summary(12).Batch.IsEmpty);
        Check(office.File("case-0")!.Disposition == null && office.File("case-2")!.Disposition == Sanction.Warning);
        Check(office.File("case-30")!.Disposition == null);
    }

    private static void ReopenWithEvidence()
    {
        var office = Built();
        Check(office.Open(Case("old"), 12, CaseOrigin.Routine));
        Check(office.Assess("old", Charge.Neglect, Proof.Receipt));
        Check(!office.Reopen("old", Charge.Neglect, Proof.Receipt));
        Check(office.Reopen("old", Charge.Neglect, Proof.DeadlineMissed));
        Check(office.File("old")!.Status == Finding.Open);
        Check(office.Assess("old", Charge.Neglect, Proof.None));
        Check(office.File("old")!.Status == Finding.Established);
        Check(office.File("old")!.Allegations[Charge.Neglect].History.Single() == Finding.Inconclusive);
        Check(!office.Reopen("old", Charge.Neglect, Proof.Alibi));
    }

    private static void StandaloneExamples()
    {
        string[] examples = WinterOffice.Comparisons();
        Check(examples.Length == 21);
        Check(examples[14].Contains("50%") && examples[14].Contains("52%") && examples[15].Contains("永久关闭"));
        Check(examples[16].Contains("违约") && examples[16].Contains("履约") && examples[17].Contains("多用 2 日"));
        Check(examples[18].Contains("过账 1 次") && examples[19].Contains("仍设") && examples[20].Contains("均掌实权"));
        Check(examples[6].Contains("其中仍只有 1") && examples[7].Contains("共 32 槽"));
        Check(examples[9].Contains("此时不能收权") && examples[9].Contains("后可以另发撤令"));
        Check(examples[11].Contains("交御前待签") && examples[12].Contains("不能沿用旧职"));
        Check(examples.All(e => e.Split('\n') is [var title, var body] && title.Length <= 20 && body.Length is > 40 and < 160));
        Check(examples[0].Contains("1000") && examples[0].Contains("982"));
        Check(examples[2].Contains("92") && examples[3].Contains("17"));
    }
}
