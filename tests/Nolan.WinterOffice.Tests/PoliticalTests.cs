using Nolan.Core.Chance;
using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.DecisionMaker;

internal static partial class Program
{
    private static void EnactedLater()
    {
        var office = Built();
        office.AdvanceTo(15);
        Check(!office.Promulgate(InspectionAct.Imperial, false, 50));
        Check(!office.Promulgate(InspectionAct.Independent, true, 14));
        Check(office.History is [{ Act: InspectionAct.Charter }]);
        Check(office.Promulgate(InspectionAct.Administrative, true, 50));
        Check(!office.Promulgate(InspectionAct.Parliamentary, true, 49));
        Check(office.Act == InspectionAct.Charter && office.History[1] is { Promulgated: 15, Effective: 50 });
        Check(office.Direct(InspectionDirector.Crown, Subject.CentralGrant));
        office.AdvanceTo(49);
        Check(!office.MayInspect(Subject.Municipality));
        Check(office.Open(Case("old"), 11, CaseOrigin.Routine));
        var snapshot = office.Fork();
        office.AdvanceTo(50);
        Check(office.Act == InspectionAct.Administrative && office.Priority == null);
        Check(office.MayInspect(Subject.Municipality));
        Check(!office.Direct(InspectionDirector.Crown, Subject.CentralGrant));
        Check(office.Direct(InspectionDirector.Cabinet, Subject.CentralGrant));
        Check(!office.SetStay("old", true, SuspensionGround.CabinetRequest));
        Check(office.Assess("old", Charge.Neglect, Proof.Receipt));
        Check(office.File("old")!.Sent == Notice.Crown);
        Check(snapshot.Act == InspectionAct.Charter && snapshot.File("old")!.Status == Finding.Open);
        Throws<ArgumentOutOfRangeException>(() => office.AdvanceTo(49));
    }

    private static void FourVersions()
    {
        foreach (var (version, head, minimum) in new[]
        {
            (InspectionAct.Imperial, InspectionDirector.Crown, Notice.Crown),
            (InspectionAct.Administrative, InspectionDirector.Cabinet, Notice.Crown | Notice.Ministries),
            (InspectionAct.Parliamentary, InspectionDirector.House, Notice.House | Notice.Public),
            (InspectionAct.Independent, InspectionDirector.Agency, Notice.Crown | Notice.House | Notice.Public)
        })
        {
            var office = Built(version);
            var desk = Admin();
            foreach (var director in Enum.GetValues<InspectionDirector>())
                Check(office.Direct(director, Subject.PublicContract) == (director == head));
            Check(!office.Direct(head, Subject.Member));
            Check(!office.MayDemand(Subject.PublicContract, AccessScope.Employment));
            Check(!office.MayDemand(Subject.PublicContract, AccessScope.PrivateOperations));
            Check(office.MayDemand(Subject.PublicContract, AccessScope.Contract));
            Check(office.MayDemand(Subject.PublicContract, AccessScope.PublicMoney));
            Check(office.MayDemand(Subject.PublicContract, AccessScope.Delivery));
            Check(!office.PrioritySurvey(Case("test"), 12, head, desk));
            Check(desk.PoliticalPoints == 30);
            Check(office.PrioritySurvey(Case("test") with { Subject = Subject.PublicContract }, 12, head, desk));
            Check(desk.PoliticalPoints == 26);
            Check(office.Assess("test", Charge.Neglect, Proof.Receipt | Proof.DeadlineMissed));
            Check(office.File("test") is { Originals: Notice.None } file && file.Sent == minimum);
            Check(!office.ReleaseOriginal("test", Notice.Public, true));
            Check(!office.ReleaseOriginal("test", Notice.House, false));
            Check(office.ReleaseOriginal("test", Notice.House, true));
            Check(office.File("test")!.Sent == minimum && office.File("test")!.Originals == Notice.House);
        }
    }

    private static void InterimConsequences()
    {
        var office = Built(InspectionAct.Administrative);
        Check(office.Open(Case("person", true) with { Subject = Subject.Ministry, Senior = true },
            12, CaseOrigin.SpecialEvent));
        Check(!office.Interim("person", Principal, InterimAction.SuspendOfficer));
        Check(office.Interim("person", Principal, InterimAction.SuspendOfficer, superiorApproval: true));
        Check(office.File("person")!.AvailableStaff(2) == 1);
        Check(office.Assess("person", Charge.Neglect, Proof.Alibi));
        Check(office.File("person")!.AvailableStaff(2) == 2);
        Check(office.Open(Case("pay", true), 12, CaseOrigin.SpecialEvent));
        Check(!office.Interim("pay", Principal, InterimAction.SuspendOfficer, superiorApproval: true));
        Check(office.Interim("pay", Principal, InterimAction.SuspendPayment));
        Check(office.Assess("pay", Charge.Neglect, Proof.None));
        Check(office.File("pay")!.ProjectCompletion(Days(30)) == Days(33));
        Check(office.File("pay")!.Status == Finding.Inconclusive);
    }

    private static void DispositionPerCharge()
    {
        var office = Built();
        Check(office.Open(Case("two", true) with { Charges = [Charge.DeletedEntries, Charge.Diversion] },
            12, CaseOrigin.SpecialEvent));
        Check(office.Assess("two", Charge.DeletedEntries, Proof.OriginalRoll | Proof.DeletionOrder));
        Check(office.Assess("two", Charge.Diversion, Proof.Voucher));
        Check(!office.Execute("two", Sanction.Removal, true));
        Check(office.DisposeCase("two", Principal, Sanction.Warning));
        Check(!office.Execute("two", Sanction.Removal, true));
        Check(!office.Execute("two", Sanction.Warning, false));
        Check(office.Execute("two", Sanction.Warning, true));
        Check(!office.Execute("two", Sanction.Warning, true));
        Check(!office.Reopen("two", Charge.Diversion, Proof.PriceComparison));
        Check(office.Reopen("two", Charge.Diversion, Proof.Beneficiary));
        Check(office.File("two")!.Executed[Charge.DeletedEntries] == Sanction.Warning);
        Check(office.Assess("two", Charge.Diversion, Proof.None));
        Check(office.DisposeCase("two", Principal, Sanction.Removal));
        Check(office.Execute("two", Sanction.Removal, true));
        var result = office.File("two")!;
        Check(result.Executed.Count == 2 && result.Executed[Charge.DeletedEntries] == Sanction.Warning);
        Check(result.Executed[Charge.Diversion] == Sanction.Removal);
        Check(result.Allegations[Charge.Diversion].History.Single() == Finding.Inconclusive);
    }

    private static void PresentationOrder()
    {
        var cabinet = Council();
        var pre = new IrenaMandate();
        var mandate = pre.ChangeDecree(true);
        Check(!cabinet.Advise(Proposal.AidFirst, commissioned: false));
        Check(cabinet.Advise(Proposal.AidFirst, commissioned: true));
        Check(!cabinet.Convene(Sitting.Council, pre.Holds(Power.Chair)));
        Check(cabinet.State(Agenda.Relief) == OrderState.Unknown && cabinet.Advised(Proposal.AidFirst));
        cabinet.Convene(Sitting.Council, true);
        cabinet.Adopt(Proposal.AidFirst, true, approvedScope: false, true);
        cabinet.Adopt(Proposal.MoreFunding, true, true, true);
        var papers = new OfficeDossier("irena", [
            new("known", "财政部报告", "irena", 0, 0, RecordSource.Receipt),
            new("secret", "限阅原件", "irena", 0, 0, RecordSource.Treasury, PaperRoute.Sealed)
        ]);
        papers.Receive("known", 0, mandate);
        Check(!cabinet.Present(pre, [Agenda.Relief]));
        Check(!cabinet.Present(mandate, [Agenda.Relief, Agenda.Relief]));
        Check(!cabinet.Present(mandate, [Agenda.Relief], Agenda.NationalReform));
        Check(cabinet.Present(mandate, [Agenda.AdditionalBudget, Agenda.Relief], Agenda.Relief, papers));
        var package = cabinet.Presentations.Single();
        Check(package.Topics.SequenceEqual([Agenda.AdditionalBudget, Agenda.Relief]));
        Check(package.Recommended == Agenda.Relief && package.Dissent.SequenceEqual([Ministry.Finance]));
        Check(package.Attachments.SequenceEqual(["财政部报告"]));
        Check(!cabinet.Present(mandate, [Agenda.Relief]));
        Check(!cabinet.ResolveReferral(Agenda.AdditionalBudget, true, false));
        Check(cabinet.ResolveReferral(Agenda.Relief, true, true));
        Check(cabinet.State(Agenda.Relief) == OrderState.AwaitingSignature);
        Check(cabinet.Confirm(Agenda.Relief, true));
        Check(cabinet.State(Agenda.AdditionalBudget) == OrderState.AwaitingDecision);
    }

    private static void ScriptedDelay()
    {
        var cabinet = new Cabinet([new CabinetMotion(Agenda.PreserveRoll, Proposal.PreserveRecords, Ministry.Interior,
            Days(3), PoliticalEvidence: true)
        {
            FromNode = "meet", ScriptedDelay = Days(2), DelayNotice = "封存原册须绕行。"
        }], []);
        var desk = Admin();
        Check(!cabinet.IssueFromNode(Proposal.PreserveRecords, desk, true, true));
        desk.Start("meet");
        desk.AdvanceTo(Days(1));
        cabinet.AdvanceTo(Days(1));
        Check(cabinet.IssueFromNode(Proposal.PreserveRecords, desk, true, true));
        Check(!cabinet.IssueFromNode(Proposal.PreserveRecords, desk, true, true));
        Check(cabinet.DelayNotice(Agenda.PreserveRoll) == null);
        Check(cabinet.AdvanceTo(Days(4)).Length == 0);
        Check(cabinet.DelayNotice(Agenda.PreserveRoll) == "封存原册须绕行。");
        Check(cabinet.AdvanceTo(Days(6)).Single().DueAt == Days(6));
        Check(cabinet.AdvanceTo(Days(15)).IsEmpty && desk.PoliticalPoints == 30);
        Check(cabinet.MayCite(Agenda.PreserveRoll, true));
    }

    private static void PlotWindows()
    {
        var politics = new OfficePolitics();
        var desk = Admin();
        var chair = new IrenaMandate().ChangeDecree(true);
        Check(!politics.IntroduceTension(new(1031, 12, 31), true));
        Check(!politics.IntroduceTension(new(1032, 1, 1), false));
        Check(!politics.Break(new(1035, 1, 1), true, true));
        Check(politics.IntroduceTension(new(1033, 12, 31), true));
        Check(!politics.Break(new(1034, 12, 31), true, true));
        Check(!politics.Break(new(1035, 1, 1), true, false));
        Check(!politics.Break(new(1035, 1, 1), false, true));
        Check(!politics.Break(new(1037, 1, 1), true, true));
        Check(politics.Break(new(1035, 11, 2), true, true));
        politics.Apply(desk, chair, new(1035, 11, 1), true);
        Check(desk.Start("personal") == OfficeBlock.Authority);
        politics.Apply(desk, chair, new(1035, 11, 2), false);
        Check(desk.Start("personal") == OfficeBlock.Authority);
        politics.Apply(desk, chair, new(1035, 11, 2), true);
        Check(!desk.Running("personal") && desk.Start("personal") == OfficeBlock.None);
    }

    private static void ActualBargains()
    {
        var campaign = new IntegrityCampaign();
        var office = Built();
        var desk = Admin();
        var favor = new CaseFavor("staff", 3, 4);
        Check(!favor.Accept(office, desk, campaign, false, true));
        Check(office.Open(Case("staff", true), 12, CaseOrigin.SpecialEvent));
        Check(!favor.Accept(office, desk, campaign, true, true));
        Check(!favor.PromisedWarning && desk.PoliticalPoints == 30);
        Check(favor.Accept(office, desk, campaign, false, true));
        Check(!new CaseFavor("staff", 5, 2).Accept(office, desk, campaign, false, true));
        Check(favor.StaffReceived == 3 && desk.PoliticalPoints == 26);
        Check(!favor.Fulfil(office, desk.Mandate));
        Check(office.Assess("staff", Charge.Neglect, Proof.Receipt | Proof.DeadlineMissed));
        Check(!favor.Fulfil(office, new IrenaMandate()));
        Check(favor.Fulfil(office, desk.Mandate) && !favor.Fulfil(office, desk.Mandate));
        Check(office.File("staff") is { Status: Finding.Established, Disposition: Sanction.Warning });
        Check(favor.PromisedWarning && favor.Honoured);
        var branch = Built();
        branch.Open(Case("abstain", true) with { Conflict = Conflict.DirectInterest }, 12, CaseOrigin.SpecialEvent);
        Check(!new CaseFavor("abstain", 3, 2).Accept(branch, desk, campaign, false, true));
    }

    private static void TradeAndExposure()
    {
        var office = Built();
        office.Open(Case("special", true), 12, CaseOrigin.SpecialEvent);
        var desk = Admin();
        desk.AdvanceTo(Days(2));
        var campaign = new IntegrityCampaign();
        var before = new CaseFavor("special", 3, 4);
        var during = new CaseFavor("special", 3, 4);
        var lost = new CaseFavor("special", 3, 4);
        Check(before.Accept(office, desk.Fork(), campaign, false, true));
        Check(lost.Accept(office, desk.Fork(), campaign, false, false));
        campaign.Start(true, true, 30, out _);
        Check(during.Price(campaign) == 8 && !during.Accept(office, Admin(5), campaign, false, true));
        Check(during.Accept(office, desk, campaign, false, true) && desk.PoliticalPoints == 22);
        campaign.AdvanceTo(Days(40));
        Check(during.Price(campaign) == 4 && during.PromisedWarning);
        int usual = 0, heightened = 0;
        for (ulong seed = 0; seed < 256; seed++)
        {
            var chance = new ChanceSession(seed);
            Check(!lost.Trace(chance, Days(3), true));
            Check(!before.Trace(chance, Days(3), false) && !before.Trace(chance, Days(1), true));
            Check(chance.Capture().Results.Count == 0);
            if (before.Trace(chance, Days(3), true)) usual++;
            if (during.Trace(new ChanceSession(seed), Days(3), true)) heightened++;
            if (before.Trace(chance, Days(3), true))
            {
                var trust = new OfficeTrust();
                Check(before.Disclose(chance, Days(3), true, trust, Observer.House));
                Check(!before.Disclose(chance, Days(4), true, trust, Observer.House));
                Check(trust[Observer.House] == 47 && trust[Observer.Crown] == 50);
            }
        }
        Check(heightened > usual && usual > 0);
    }

    private static void TrustNeverCreatesLeads()
    {
        int lowerErrors = 0, higherErrors = 0;
        for (ulong seed = 0; seed < 256; seed++)
        foreach (bool discrepancy in new[] { true, false })
        {
            var low = new OfficeTrust(5, 5, 5);
            var high = new OfficeTrust(95, 95, 95);
            bool LedBy(OfficeTrust trust, bool staffed, decimal efficiency)
            {
                bool helpers = trust.ExtraStaff(Observer.Crown, staffed);
                return RegisterReview.Flag(new ChanceSession(seed), "mixed", discrepancy, false, staffed, helpers, efficiency);
            }
            Check(LedBy(low, false, 100) == LedBy(high, false, 100));
            if (LedBy(low, false, 55) != discrepancy) lowerErrors++;
            if (LedBy(high, true, 145) != discrepancy) higherErrors++;
        }
        Check(lowerErrors > higherErrors && higherErrors > 0);
    }
}
