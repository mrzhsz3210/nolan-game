using System.Runtime.CompilerServices;
using Nolan.Core.Winter.Office;

internal static partial class Program
{
    private static int Main(string[] args)
    {
        if (args is ["--comparisons"])
        {
            foreach (var example in WinterOffice.Comparisons())
                Console.WriteLine(example + Environment.NewLine);
            return 0;
        }
        if (args is ["--reform" or "--chancellor" or "--ministry" or "--confidence", .. var steps])
        {
            try
            {
                var view = args[0] == "--chancellor" ? WinterOffice.Chancellor(steps) : null;
                var page = args[0] switch
                {
                    "--ministry" => WinterOffice.GovernmentCase(steps),
                    "--confidence" => WinterOffice.Confidence(steps),
                    "--chancellor" => new ReformView(view!.Title, view.Detail, view.History, view.Choices),
                    _ => WinterOffice.Reform(steps)
                };
                Console.WriteLine(page.Title);
                if (page.History.Length != 0) Console.WriteLine(string.Join(" → ", page.History));
                Console.WriteLine(page.Detail);
                foreach (var option in page.Choices) Console.WriteLine($"{option.Id}  {option.Label}");
                return 0;
            }
            catch (ArgumentException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 2;
            }
        }
        Action[] cases =
        [
            EdictAndBoundaries, CounterfactualPrivacy, DeadlineAndTransfer, TwoSeparateReliefs,
            CoverAllHouseholds, HoldAndRefer, WaitingForMaterial, DifferentEvidence,
            LimitedRule, EmergencyRule, LongTermControl, TaxAndLoyalty, OrdinaryCases,
            InstitutionAndAct, InitiativeAndStay, ChargesAndDisclosure, LegalRecusal,
            MonthlyBatch, ReopenWithEvidence, StandaloneExamples,
            OriginalNine, TaskGraph, MultipleSlots, JointEfficiency, SaveAndRestore,
            PermissionChange, CouncilPowers, OrdersAndEvidence, CredibilityByRecipient,
            SpecialInquiry, OneFund, VerificationSources, SignalQuality, IntegrityOverTime,
            CampaignLimits, PracticeAndExpiry, RouteMatrix,
            StatuteAndCrown, CrisisBranch, TwentyCities, LocalResponsePatterns,
            CommissionAndCollection, DeliveryRights, AlternativeEvidence,
            EnactedLater, FourVersions, InterimConsequences, DispositionPerCharge, PresentationOrder,
            ScriptedDelay, PlotWindows, ActualBargains, TradeAndExposure, TrustNeverCreatesLeads,
            ExpansionLimits, ExpansionFunds, JointAndSplit, ExamsAndTerms, CivilTrainingAndPay, MinistriesAndProjects,
            WithdrawalRequirements, PartialPowers, TransferTiming, HistoricalCrisis, PoliticalActions, YearBoundary,
            RegistrationPurpose, ReformWalkthrough, EveningReceipts,
            CentralAmendment, TwentyBallots, LocalClosure, LobbyCheckpoint, FirstTerm, RemovalProcedure, ThronePower,
            FocusAndEffect, TwoModes, PersonalDecision, DisputedOrder, CashShortfall, PactContinuity, ThreeInheritedFiles,
            DraftPlay, CitiesPlay, OrderPlay, PowerPlay, SignatureLawDate, DraftCatalogue, CabinetSpirit,
            MinistryBasis, TwoContracts, SingleAgenda, MinisterTerm, MinistryPlay,
            MotionLaws, CountingMembers, MinisterBallot, DefenseAndPromises, TwoBallots, RetentionCrisis,
            LossOfOffice, DistinctMotions, ConfidencePlay, DraftBlocks, DraftResumes,
            BridgeTiming, BridgeFunding, RailPlay,
            ElmOrders, ElmDirectRoutes, ElmSeparation, ElmWorkingClock, ElmAdministration,
            ElmWrittenPromises, ElmSettlement, ElmStandOff, ElmLegalReplay, ElmInheritedWithdrawal,
            LastTicketPrivacy, LastTicketEvidence, LastTicketReplay, LastTicketWithdrawal,
            RivalChangesCity, RivalMajorChoice, RivalStyles, RivalSubstitution, RivalOutcomes,
            RivalCouriers, RivalEvents, RivalInputChecks, RivalLocalAnswers, RivalPrice,
            RivalSameDay, RivalResponseStyles, RivalEscalation, RivalDrawShortage, RivalRecallImpossible,
            PressureLimits, PressureOffice, PressureDuration, FinalPosition, PressureHandover, PressureDocket
        ];
        int failures = 0;
        foreach (Action test in cases)
        {
            try
            {
                test();
                Console.WriteLine($"PASS {test.Method.Name}");
            }
            catch (Exception ex)
            {
                failures++;
                Console.Error.WriteLine($"FAIL {test.Method.Name}: {ex}");
            }
        }
        Console.WriteLine($"Winter office tests passed {cases.Length - failures}/{cases.Length}");
        return failures == 0 ? 0 : 1;
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? reason = null)
    {
        if (!condition)
            throw new InvalidOperationException(reason);
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }

    private static int Day(int month, int day) => new DateOnly(1028, month, day).DayOfYear - 1;

    private static OfficeInput Normal => new(Day(12, 31), true, true, true, true,
        Day(11, 10), Day(12, 22), "erase", "aid", true, "field", "restore", false, false, false);

    private static OfficeView See(OfficeInput input, int month, int day) =>
        WinterOffice.Evaluate(input with { Day = Day(month, day) });

    // 客户端永远只读投影。比较所有可观察字段，避免只验证几句文案。
    private static void Same(OfficeView a, OfficeView b)
    {
        Check(a.Nodes.SequenceEqual(b.Nodes) && a.Documents.SequenceEqual(b.Documents));
        Check(a == b with { Nodes = a.Nodes, Documents = a.Documents });
    }

    private static void EdictAndBoundaries()
    {
        Check(!See(Normal, 1, 7).Chair && See(Normal, 1, 8).Chair);
        Check(See(Normal, 8, 31) is { Crown: 50, House: 50, Ministries: 50 });
        Check(See(Normal, 9, 1).Reliance > See(Normal, 8, 31).Reliance);
        var locked = WinterOffice.Evaluate(Normal with { Authorized = false });
        Check(!locked.Chair && !locked.Verified && locked.InstructionDays == -1 && locked.Transfer == 0);
        Check(See(Normal, 11, 30) is { Listed: 800, Delivered: 800, Eligible: -1, Missing: -1 });
        Check(WinterOffice.Evaluate(Normal with { Plan = "" }) is { Cleared: false, InstructionDays: -1 });
        Check(!WinterOffice.Evaluate(Normal with { Probe = "" }).Verified);
    }

    private static void CounterfactualPrivacy()
    {
        for (int day = 0; day <= 366; day++)
        {
            OfficeInput a = Normal with { Day = day };
            var b = a with { Favor = true };
            if (day < Day(11, 10)) b = b with { FundDay = -1 };
            if (day < Day(12, 1)) b = b with { Plan = "ledger" };
            if (day < Day(12, 3)) b = b with { Expedite = false };
            if (day < Day(12, 4)) b = b with { Probe = "books" };
            if (day < Day(12, 12)) b = b with { Workers = true };
            if (day < Day(12, 17)) b = b with { Petition = true };
            if (day < Day(12, 22)) b = b with { ArrivalDay = -1 };
            if (day < Day(12, 25)) b = b with { Response = "refer" };
            OfficeView current = WinterOffice.Evaluate(a);
            if (!current.Verified)
                b = b with { Cause = "address" };
            Same(current, WinterOffice.Evaluate(b));
        }
    }

    private static void DeadlineAndTransfer()
    {
        Check(See(Normal, 12, 1) is { InstructionDays: 10, Cleared: false });
        Check(See(Normal, 12, 10) is { InstructionDays: 1, Cleared: false, Transfer: 0 });
        Check(See(Normal, 12, 11) is { InstructionDays: 0, Cleared: true, Transfer: 2000, Delivered: 800 });
        var late = Normal with { FundDay = Day(12, 10) };
        Check(See(late, 12, 11) is { Cleared: true, Transfer: 0 });
        Check(See(late, 12, 12).Transfer == 2000);
        Same(See(late, 12, 11), See(late, 12, 11));
    }

    private static void TwoSeparateReliefs()
    {
        var noFunds = WinterOffice.Evaluate(Normal with { FundDay = -1 });
        Check(noFunds is { EmergencyHomes: 60, Delivered: 800, Transfer: 0, Reissued: 0, Missing: 200 });
        var noFood = WinterOffice.Evaluate(Normal with { ArrivalDay = -1, Plan = "ledger" });
        Check(noFood is { EmergencyHomes: 20, Delivered: 800, Transfer: 2000, Reissued: 0, Missing: 200 });
    }

    private static void CoverAllHouseholds()
    {
        foreach (int signed in new[] { Day(11, 10), Day(12, 5), Day(12, 10) })
        foreach (string cause in new[] { "address", "neglect", "erase" })
        {
            var input = Normal with { FundDay = signed, Cause = cause };
            Check(See(input, 12, 25) is { Delivered: 800, Missing: 200 });
            Check(See(input, 12, 26).Delivered is > 800 and < 1000);
            Check(WinterOffice.Evaluate(input) is
                { Listed: 1000, Eligible: 1000, Delivered: 1000, Missing: 0, Reissued: 2000, Recovered: 0 });
            Check(WinterOffice.Evaluate(input with { Day = 366 }).Reissued == 2000);
        }
    }

    private static void EveningReceipts()
    {
        var baseCase = Normal with { Expedite = false, AuditBoost = false };
        static OfficeView At(OfficeInput input, int day, int minute) =>
            WinterOffice.Evaluate(input with { Day = Day(12, day), DayMinute = minute });
        var witness = baseCase with { Workers = true };
        var address = baseCase with { Petition = true };
        Same(At(baseCase, 12, 1079), At(witness, 12, 1079));
        Same(At(baseCase, 17, 1079), At(address, 17, 1079));
        Check(At(witness, 12, 1080).Documents.Any(d => d.Contains("工人证词")));
        Check(At(address, 17, 1080).Documents.Any(d => d.Contains("仅供住址补登")));
        // 4 日零时起办十四日，按 100% 办至 12 日 18 时，余 5.25 日按 105% 恰需五日。
        Check(!At(witness, 17, 1079).Verified);
        Check(At(witness, 17, 1080) is { Verified: true, Eligible: 1000, Missing: 200 });
        Check(!At(baseCase, 17, 1439).Verified && At(baseCase, 18, 0).Verified);
        // 只有 17 日补证时还余 360 分钟，按 105% 办理应在 343 分钟后核实。
        Check(!At(address, 17, 1422).Verified && At(address, 17, 1423).Verified);
        Check(!At(address with { Workers = true }, 17, 1079).Verified);
        Check(At(address with { Workers = true }, 17, 1080).Documents.Any(d => d.Contains("复核表")));
        Check(At(Normal, 10, 1439) is { InstructionDays: 1, Cleared: false });
        Check(At(Normal, 11, 0) is { InstructionDays: 0, Cleared: true });
        Check(At(Normal, 25, 1439).Delivered == 800 && At(Normal, 26, 0).Delivered == 836);
        Throws<ArgumentOutOfRangeException>(() => At(baseCase, 1, -1));
        Throws<ArgumentOutOfRangeException>(() => At(baseCase, 1, 1440));
    }

    private static void YearBoundary()
    {
        int newYear = new DateOnly(1029, 1, 1).DayNumber - new DateOnly(1028, 1, 1).DayNumber;
        Check(newYear == 366 && Day(12, 25) + 7 == newYear && Normal.Day == newYear - 1);
        foreach (var signed in new[] { Day(11, 10), Day(12, 5), Day(12, 10) })
        {
            var books = Normal with { FundDay = signed, Probe = "books", Response = "refer" };
            Check(See(books, 12, 25).Delivered == 800 && See(books, 12, 26).Delivered == 826);
            Check(WinterOffice.Evaluate(books) is { Delivered: 956, Reissued: 1560, Missing: 44 });
            Check(WinterOffice.Evaluate(books with { Day = newYear }) is
                { Delivered: 982, Reissued: 1820, Missing: 18, Recovered: 0 });
            Check(WinterOffice.Evaluate(books with { Day = newYear, Workers = true }).Delivered == 1000);
            Check(WinterOffice.Evaluate(books with { Day = newYear, Probe = "field" }).Delivered == 1000);
        }
    }

    private static void HoldAndRefer()
    {
        Check(WinterOffice.Evaluate(Normal with { Response = "hold" }) is
            { Listed: 800, Eligible: 1000, Delivered: 800, Missing: 200 });
        var refer = Normal with { Response = "refer", Probe = "books" };
        var inspector = WinterOffice.Evaluate(refer);
        var internalReview = WinterOffice.Evaluate(refer with { Inspector = false });
        Check(inspector.Reissued > 0 && internalReview.Reissued > 0);
        Check(inspector.Finding != internalReview.Finding);
        Check(inspector.Finding != WinterOffice.Evaluate(refer with { Response = "restore" }).Finding);
    }

    private static void WaitingForMaterial()
    {
        OfficeInput delayed = Normal with { AuditBoost = false, Expedite = false };
        Check(!See(delayed, 12, 12).Verified);
        Check(See(delayed, 12, 12) is { Eligible: -1, Missing: -1 });
        Check(See(delayed, 12, 12).Documents.Length > 0);
        var ordinary = WinterOffice.Evaluate(delayed);
        var assisted = WinterOffice.Evaluate(delayed with { Workers = true, Petition = true });
        Check(ordinary.Delivered < assisted.Delivered && assisted.Delivered <= 1000);
    }

    private static void DifferentEvidence()
    {
        var field = WinterOffice.Evaluate(Normal);
        var books = WinterOffice.Evaluate(Normal with { Probe = "books" });
        Check(field.Evidence != books.Evidence);
        foreach (var cause in new[] { "address", "neglect", "erase" })
        {
            var view = WinterOffice.Evaluate(Normal with { Probe = "books", Cause = cause, Response = "refer" });
            Check(view.Recovered == 0 && !view.Finding.Contains("查实侵吞"));
            Check(!view.Interior.Contains('%') && !view.City.Contains('%'));
        }
    }
}
