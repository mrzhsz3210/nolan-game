using Nolan.Core.Winter.Office;

internal static partial class Program
{
    private static void StatuteAndCrown()
    {
        var pre = new IrenaMandate();
        var active = pre.ChangeDecree(true);
        Check(!pre.Holds(Power.Chair) && active.Holds(Power.Chair | Power.Issue));
        Check(!active.Holds(Power.Takeover) && !active.StatutoryPost && !active.Reigned);
        Check(active.Appoint(false, Power.All) == active);
        var head = active.Appoint(true, Power.Peruse | Power.Petition).ChangeDecree(false);
        Check(!head.Holds(Power.Chair) && head.Holds(Power.Peruse));
        var desk = Admin();
        desk.SetMandate(head);
        Check(desk.Start("meet") == OfficeBlock.Authority);
        Check(desk.Request(OfficeAction.CheckContract, "baiyu") == OfficeBlock.None);
        Check(desk.Request(OfficeAction.Expedite, "baiyu") == OfficeBlock.Authority);
        var city = new LocalAdministration("baiyu", 40);
        city.SetRights(new(LocalDomain.Civil, LocalDomain.Civil));
        Check(!city.Begin(Executive.Princess, TakeoverKind.Limited, LocalDomain.Civil, Days(30), mandate: active));
        Check(!city.Begin(Executive.Princess, TakeoverKind.Limited, LocalDomain.Civil, Days(30), mandate: head));
        var chief = head.Appoint(true, Power.Takeover);
        Check(!chief.Reigned && city.Begin(Executive.Princess, TakeoverKind.Limited, LocalDomain.Civil, Days(30),
            mandate: chief));
        var successor = active.Succeed(true, Power.All);
        Check(!successor.StatutoryPost && successor.Reigned && !successor.Decree);
        Check(!city.Extend(Executive.Emperor, Days(45), true, successor));
        Check(city.Extend(Executive.Princess, Days(45), true, successor));
        Throws<ArgumentOutOfRangeException>(() => active.Appoint(true, (Power)1000));
    }

    private static void CrisisBranch()
    {
        var desk = new AdministrativeDesk([
            new("prior", 1, [], [], Cost: 20) { Preexisting = true },
            new("ongoing", Days(10), [Ministry.Relief], ["prior"]) { Cancellable = false },
            new("a", 10, [], []) { ExclusiveGroup = "motion" },
            new("b", 10, [], []) { ExclusiveGroup = "motion" },
            new("hearing", 45, [], []) { Branch = "crisis" },
            new("emergency", 50, [Ministry.Relief], []) { Branch = "crisis" },
            new("reform", 80, [], ["prior"]) { Branch = "reformed" }
        ], 10);
        Check(desk.Inspect("prior") == OfficeBlock.Done && desk.PoliticalPoints == 10);
        desk.SetAuthority(true);
        Check(desk.Start("ongoing") == OfficeBlock.None && !desk.Cancel("ongoing"));
        Check(desk.Start("hearing") == OfficeBlock.Incompatible);
        Check(desk.ChangeBranch("crisis", temporary: true));
        Check(!desk.ChangeBranch("reformed", temporary: true));
        Check(desk.Start("a") == OfficeBlock.Incompatible && desk.Start("hearing") == OfficeBlock.None);
        Check(desk.Start("emergency") == OfficeBlock.Slots);
        desk.AdvanceTo(Days(1));
        Check(desk.WorkMinutes("ongoing") == Days(1) && desk.CompletedAt("hearing") == 45);
        Check(desk.CloseIncident("crisis") && desk.Branch == "ordinary");
        Check(desk.Start("a") == OfficeBlock.None && desk.Start("b") == OfficeBlock.Incompatible);
        Check(desk.Cancel("a") && desk.Start("b") == OfficeBlock.None);
        desk.AdvanceTo(Days(2));
        Check(desk.Start("a") == OfficeBlock.Incompatible && desk.Start("b") == OfficeBlock.Done);
        Check(desk.ChangeBranch("crisis", temporary: true));
        Check(desk.ChangeBranch("reformed", temporary: false));
        Check(!desk.CloseIncident("ordinary") && desk.CloseIncident("crisis"));
        Check(desk.Branch == "reformed" && desk.Start("reform") == OfficeBlock.None);
        Check(desk.CompletedAt("prior") == 0 && desk.PoliticalPoints == 10);
    }

    private static void TwentyCities()
    {
        var desk = Admin();
        desk.Start("joint");
        for (int i = 0; i < 20; i++)
        {
            string city = $"c{i}";
            desk.SetCityEfficiency(city, i < 18 ? 100 : 25);
            Check(desk.RequestReturn(new(city, city, Days(10), 1000, 800, 800, Ministry.Interior)));
        }
        Check(desk.Vacancies(Ministry.Interior) == 1 && desk.PoliticalPoints == 22);
        desk.AdvanceTo(Days(10));
        var old = Enumerable.Range(0, 20).Select(i => desk.ViewReturn($"c{i}")!).ToArray();
        Check(old.Count(x => x.Stage == ReturnStage.Reported) == 18);
        Check(old.Count(x => x.Report == null) == 2);
        Check(old[0].Report is { Coverage: 100 } && old[18].Correction == null);
        var continuous = desk.Fork();
        desk.SetCityEfficiency("c18", 150);
        desk.AdvanceTo(Days(13));
        Check(desk.ViewReturn("c18")!.Report!.Minute == Days(13));
        Check(desk.ViewReturn("c19")!.Report == null);
        desk.AdvanceTo(Days(16));
        continuous.AdvanceTo(Days(16));
        Check(desk.ViewReturn("c19")!.Report!.Minute == Days(16));
        Check(continuous.ViewReturn("c18")!.Report!.Minute == Days(16));
        Check(old[18].Report == null && old[19].Report == null);
        Check(desk.Correct("c19", RecordSource.Census | RecordSource.Visit));
        Check(!desk.Correct("c19", RecordSource.Census | RecordSource.Visit));
        Check(desk.ViewReturn("c19") is { Report.Coverage: 100, Correction.Coverage: 80 });
        Check(continuous.ViewReturn("c19")!.Correction == null);
    }

    private static void LocalResponsePatterns()
    {
        var desk = Admin();
        desk.SetCityEfficiency(100);
        foreach (var kind in Enum.GetValues<LocalConduct>())
        {
            var id = kind.ToString();
            Check(desk.RequestReturn(new(id, "baiyu", Days(10), 1000, 800, kind == LocalConduct.Selective ? 800 : 1000,
                Conduct: kind, Delay: kind == LocalConduct.Stall ? Days(3) : 0, ClaimedPaid: kind == LocalConduct.Misstate ? 1000 : null)));
            Check(!desk.RequestReturn(new(id, "baiyu", Days(1), 1000, 800, 1000)));
        }
        var original = desk.ViewReturn("Comply")!;
        Check(original.Earliest < Days(10) && original.Latest > Days(10));
        desk.AdvanceTo(Days(10));
        Check(desk.ViewReturn("Comply")!.Report!.Coverage == 80);
        Check(desk.ViewReturn("Stall")!.Stage == ReturnStage.Pending);
        Check(desk.ViewReturn("Selective")!.Report!.Coverage == 100);
        Check(desk.ViewReturn("Misstate")!.Report is { Paid: 1000, Coverage: 100 });
        Check(desk.ViewReturn("Refuse")!.Stage == ReturnStage.Refused);
        Check(desk.ViewReturn("Withhold")!.Stage == ReturnStage.Pending);
        desk.AdvanceTo(Days(30));
        Check(desk.ViewReturn("Withhold")!.Report == null);
        Check(desk.ViewReturn("Stall")!.Report!.Minute == Days(13));
        Check(!desk.Correct("Withhold", RecordSource.Census));
        Check(desk.Correct("Withhold", RecordSource.Census | RecordSource.PayeeTrace));
        Check(desk.ViewReturn("Withhold") is { Report: null, Correction.Coverage: 80 });
        Check(desk.Correct("Misstate", RecordSource.Census | RecordSource.Visit));
        Check(desk.ViewReturn("Misstate") is { Report.Paid: 1000, Correction.Paid: 800 });
        Check(desk.PoliticalPoints == 30);
    }

    private static void CommissionAndCollection()
    {
        var desk = Admin();
        desk.SetCityEfficiency(50);
        desk.SetEfficiency(Ministry.Interior, 150);
        Check(desk.RequestReturn(new("local", "baiyu", Days(4), 1000, 800, 1000)));
        Check(desk.RequestReturn(new("joint", "baiyu", Days(4), 1000, 800, 1000, Ministry.Interior)));
        desk.AdvanceTo(Days(4));
        Check(desk.ViewReturn("joint")!.Report!.Minute == Days(4) && desk.ViewReturn("local")!.Report == null);
        desk.SetAuthority(false);
        desk.AdvanceTo(Days(10));
        Check(desk.ViewReturn("joint")!.Report!.Minute == Days(4));
        Check(desk.ViewReturn("local")!.Report == null && desk.ViewReturn("joint")!.CityStatus == "未获现况");
        Check(!desk.Correct("local", RecordSource.Census | RecordSource.Visit));
        desk.SetAuthority(true);
        Check(desk.ViewReturn("local")!.Report!.Minute == Days(10));
        Check(desk.Collect("baiyu", 200, 100, 0.02m) == (50, 2));
        desk.SetCityEfficiency(150);
        Check(desk.Collect("baiyu", 200, 100, 0.02m) == (150, 2));
        Check(desk.Collect("baiyu", 75, 100, 0.02m) == (75, 1));
    }

    private static void DeliveryRights()
    {
        var plain = new IrenaMandate();
        var decree = plain.ChangeDecree(true);
        var dossier = new OfficeDossier("irena", [
            new("budget", "拨款凭据", "irena", 1, 10, RecordSource.Treasury),
            new("ledger", "封账原件", "irena", 2, 5, RecordSource.DeletionInstruction, PaperRoute.Sealed, true),
            new("hearsay", "清册异议", "public", 3, 4, RecordSource.DeletionInstruction, PaperRoute.Press),
            new("king", "御前副本", "oswin", 0, 1, RecordSource.OldRegister),
            new("witness", "证词", "irena", 1, 5, RecordSource.Witness, PaperRoute.NamedWitness)
        ]);
        Check(!dossier.Receive("king", 100, decree) && !dossier.Receive("budget", 9, decree));
        Check(dossier.Receive("hearsay", 4, plain) && dossier.Evidence == RecordSource.None);
        Check(!dossier.Receive("ledger", 5, decree) && !dossier.MayCitePolitically("ledger"));
        Check(!dossier.Receive("ledger", 5, plain, unsealed: true));
        Check(dossier.Titles.SequenceEqual(["清册异议"]));
        Check(!dossier.Receive("witness", 5, decree));
        Check(dossier.Receive("witness", 5, decree, authorizedPurpose: true));
        Check(!dossier.Receive("budget", 10, plain) && dossier.Receive("budget", 11, decree));
        Check(!dossier.Receive("budget", 12, decree) && dossier.Receipt("budget") == 11);
        Check(!dossier.MayCitePolitically("budget"));
        Check(dossier.Receive("ledger", 12, decree, unsealed: true) && dossier.MayCitePolitically("ledger"));
        Check(dossier.Titles.SequenceEqual(["清册异议", "证词", "拨款凭据", "封账原件"]));
        Check(!dossier.Evidence.HasFlag(RecordSource.OldRegister));
        Throws<ArgumentException>(() => new OfficeDossier("irena", [
            new("time", "wrong", "irena", 5, 4, RecordSource.Census)]));
    }

    private static void AlternativeEvidence()
    {
        var primary = WinterOffice.Evaluate(Normal with { Probe = "books" });
        var missed = WinterOffice.Evaluate(Normal with { Probe = "field", Workers = false });
        var witness = WinterOffice.Evaluate(Normal with { Probe = "field", Workers = true, WitnessedDeletion = true });
        var unnamed = WinterOffice.Evaluate(Normal with { Probe = "field", Workers = true });
        Check(!unnamed.Finding.Contains("删户") && unnamed.Documents.Any(x=>x.Contains("工日")));
        Check(primary.Finding.Contains("删户") && !missed.Finding.Contains("删户") && witness.Finding.Contains("删户"));
        Check(!missed.Documents.Any(x => x.Contains("证词")));
        Check(witness.Documents.Any(x => x.Contains("证词")));
        var neglected = Normal with { Cause = "neglect", Expedite = false };
        Check(!WinterOffice.Evaluate(neglected).Finding.Contains("搁置"));
        Check(!WinterOffice.Evaluate(neglected with { Petition = true }).Finding.Contains("搁置"));
        Check(WinterOffice.Evaluate(neglected with { Probe = "books" }).Finding.Contains("搁置"));
    }

    private static void RegistrationPurpose()
    {
        var current = new IrenaMandate().ChangeDecree(true);
        const RecordSource old = RecordSource.PriorReceipt | RecordSource.WrittenRequest | RecordSource.OverdueRecord;
        var papers = new OfficeDossier("irena", [
            new("petition", "仅限补登住址", "irena", 1, 1, old, PaperRoute.RegistrationOnly)
        ]);
        Check(!papers.Receive("petition", 1, current));
        Check(papers.Receive("petition", 1, current, authorizedPurpose: true));
        Check(papers.Titles.Single() == "仅限补登住址" && papers.Evidence == RecordSource.None);
        Check(!papers.HasOriginal("petition") && !papers.MayCitePolitically("petition"));
        Check(papers.Attachments(current, 10).IsEmpty);
        const RecordSource baseProof = RecordSource.CityList | RecordSource.Census | RecordSource.Receipt;
        foreach (var missing in new[] { RecordSource.PriorReceipt, RecordSource.WrittenRequest, RecordSource.OverdueRecord })
        {
            var incomplete = baseProof | (old & ~missing);
            Check(RegisterReview.Check(1000, 800, RegisterCause.Neglect, 0, incomplete).Cause == RegisterCause.Unresolved);
            var (charge, partial) = RegisterReview.Referral(RegisterCause.Neglect, incomplete);
            Check(new Allegation().Assess(charge, partial).Verdict == Finding.Inconclusive);
        }
        Check(RegisterReview.Referral(RegisterCause.Neglect, baseProof).Material == Proof.None);
        Check(RegisterReview.Referral(RegisterCause.Neglect, old).Material == (Proof.Receipt | Proof.DeadlineMissed));
        Check(RegisterReview.Referral(RegisterCause.Erasure, RecordSource.Witness).Material == Proof.Witness);
        var deleted = Built();
        Check(deleted.Open(Case("roll") with { Charges = [Charge.DeletedEntries] }, 12, CaseOrigin.Routine));
        Check(deleted.Assess("roll", Charge.DeletedEntries, Proof.OriginalRoll));
        Check(deleted.Reopen("roll", Charge.DeletedEntries, Proof.Witness));
        Check(deleted.Assess("roll", Charge.DeletedEntries, Proof.None));
        Check(deleted.File("roll")!.Status == Finding.Established);
        foreach (bool inspector in new[] { false, true })
        {
            var original = Normal with { Cause = "neglect", Response = "refer", Expedite = false, Inspector = inspector };
            var limited = original with { Petition = true };
            var observed = WinterOffice.Evaluate(limited);
            Check(observed.Documents.Any(p => p.Contains("仅供住址补登")));
            Check(!observed.Documents.Any(p => p.Contains("旧案限期簿")));
            Check(!observed.Finding.Contains("搁置") && observed.Finding.Contains("待补证"));
            var baseline = WinterOffice.Evaluate(original);
            Check(observed.Delivered > baseline.Delivered && observed.Finding == baseline.Finding);
            foreach (var independent in new[] { limited with { Expedite = true }, limited with { Probe = "books" } })
            {
                var proven = WinterOffice.Evaluate(independent);
                Check(proven.Documents.Any(p => p.Contains("旧案限期簿")));
                Check(proven.Finding.Contains("搁置") && proven.Finding.Contains("已查实"));
            }
        }
    }
}
