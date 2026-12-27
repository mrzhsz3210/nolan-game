using System.Runtime.CompilerServices;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.WinterCalibration;

internal static partial class Program
{
    private static int Main()
    {
        Action[] tests =
        [
            Apportion, OldTaxAndThresholds, CompleteTables, PartialPayment, LocalTaxAndDeferral, Appropriations,
            EqualPayDifferentHomes, CreditNotIncome, Workshop, FieldProjection, CoalAndFinance, YearlyReceipts,
            ResearchAndShifts, EveryStoryPath, BudgetRules, SeparateBooks, ResearchSlots, ResearchTime,
            HalfBridge, StoppageAndRepairs, ComparisonCards, NationalJobs, FarmCycle, HousingAndQualifications,
            BenefitsAndEvidence, PricesAndContracts, DelayedInvestment, DeliveryAndCurrency, ImportReceipts,
            InputPrices, WorkshopCashFlow,
            RegularYear, PaymentDelay, TenYears, QuarterlyReplay, MarketShocks, TaxChangeover, CreditAndDebt,
            CrisisPriority, CapitalAndCash, InterbankTransfers, DepositProtection, CurrencyAndReserves, Quintiles,
            SupplyAndHandoff, BudgetHandoff, MidCrisisDowngrade, SeparatedImpacts, PrecisionAtBoundaries, MixedTenYears,
            PlayerDecades, FiscalYearReceipts, WinterTaxChecks.Run, WinterStatisticsChecks.Run, WinterPaymentChecks.Run, WinterProjectChecks.Run, WinterLinkChecks.Run, ElmDeclarationChecks.Run
        ];
        int failures = 0;
        foreach (var test in tests)
        {
            try
            {
                test();
                Console.WriteLine($"PASS {test.Method.Name}");
            }
            catch (Exception error)
            {
                failures++;
                Console.Error.WriteLine($"FAIL {test.Method.Name} {error}");
            }
        }
        Console.WriteLine($"Winter economy tests passed {tests.Length - failures}/{tests.Length}");
        return failures == 0 ? 0 : 1;
    }

    private static void Check(bool pass, [CallerArgumentExpression(nameof(pass))] string? expression = null)
    {
        if (!pass) throw new InvalidOperationException($"Failed {expression}");
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }

    private static readonly MarketInput Example = new(Day(12, 31), "full", "audit", true, "stagger", "focus",
        false, "import", "b", true);

    private static void Apportion()
    {
        Check(Settlement.Post(1.005m) == 1 && Settlement.Post(1.015m) == 1.02m);
        Check(Settlement.Split(10, 1, 1, 1).SequenceEqual([3.34m, 3.33m, 3.33m]));
        Check(Settlement.People(17, 2, 4, 2).SequenceEqual([4, 9, 4]));
        Check(Enumerable.Range(1, 12).Sum(i => Settlement.Period(.05m, i)) == .05m);
        Throws<ArgumentException>(() => Settlement.Split(1, 0, 0));
        Throws<ArgumentOutOfRangeException>(() => Settlement.People(0, 1, -2));
    }

    private static void OldTaxAndThresholds()
    {
        var old = TaxSchedule.Old;
        Check(old.Assess(990000m) == 49500m && old.Assess(1000000m) == 100000m);
        Check(old.Assess(2500000m) == 500000m && old.Assess(5000000m) == 2000000m);
        Check(TaxSchedule.A.Assess(1000000m) == 50000m && TaxSchedule.B.Assess(1000000m) == 50000m);
        var proposal = new TaxAct(TaxSchedule.B, true, true, false, 1029, true);
        Check(proposal.InForce(1029) == old);
        var enacted = proposal with { FundingApproved = true };
        Check(enacted.InForce(1028) == old && enacted.InForce(1029, 1.1m).First == 1100000m);
        Throws<ArgumentOutOfRangeException>(() => old.Assess(-1));
        Throws<InvalidOperationException>(() => (old with { Second = 0 }).Assess(500));
    }

    private static void CompleteTables()
    {
        Check(Cities.Length == 20 && Cities.Sum(x => x.Population) == 4040000);
        Check(Cities.Sum(x => x.PriorRevenue) == 37310000m && Cities.Sum(x => x.OctoberEstimate) == 38350000m);
        Check(Cities.Sum(x => x.ClosingRevenue) == 38380000m);
        var old = WinterMarket.Evaluate(Example with { Tax = "old" });
        var a = WinterMarket.Evaluate(Example with { Tax = "a" });
        var b = WinterMarket.Evaluate(Example);
        Check(old.ForecastTax == 7149500m && old.NewTax == 7191500m);
        Check(a.ForecastTax == 4499500m && a.NewTax == 4491500m);
        Check(b.ForecastTax == 6203900m && b.NewTax == 6196300m);
        Check(b.Cities[4] is { Name: "白榆", Proposed: 49500, Due: 49000, Settled: 50000 });
        Check(old.Cities[4].Settled == 100000 && old.Cities[2].Proposed - b.Cities[2].Proposed == 702000);
        Check(b.Cities[1].Proposed - old.Cities[1].Proposed == 58800);
        Check(WinterMarket.Evaluate(Example with { TaxEffective = false }).NewTax == old.NewTax);
        b.Cities[0] = b.Cities[1];
        Check(WinterMarket.Evaluate(Example).Cities[0].Name == "洛维恩");
    }

    private static void PartialPayment()
    {
        var levy = new Levy(7600000, 3040000);
        var first = levy.Pay(760000);
        Check(first.Designated == 380000 && first.Outstanding == 2280000);
        Check(first.Pay(760000).Designated == 1140000 && !first.Overdue(364, 365) && first.Overdue(366, 365));
        Throws<ArgumentOutOfRangeException>(() => first.Pay(3040000));
    }

    private static void LocalTaxAndDeferral()
    {
        var city = Cities[4];
        var ordinary = Receipts.Assess(city);
        Check(ordinary.Recurring == 980000 && ordinary.Land == 539000);
        var deferred = Receipts.Assess(city, sales: .75m, deferred: 5000);
        Check(deferred.Land == ordinary.Land - 5000 && deferred.Commerce == ordinary.Commerce * .75m);
        var transferred = deferred with { Borrowing = 12000, CentralGrant = 20000, Custody = 30000 };
        Check(transferred.Recurring == deferred.Recurring && transferred.Available == deferred.Available + 32000);
        Throws<ArgumentOutOfRangeException>(() => Receipts.Assess(city, landIndex: 101));
    }

    private static void Appropriations()
    {
        var forecast = WelfareOffset.Calculate(7149500, 6203900, 600000, 300000, 40000, 30000, 30000);
        var closing = WelfareOffset.Calculate(7191500, 6196300, 600000, 300000, 40000, 30000, 30000);
        Check(forecast.LocalCover.Sum() == 345600 && closing.LocalCover.Sum() == 395200);
        Check(closing.Uncovered == 0 && WelfareOffset.Calculate(7191500, 6196300, 600000).Uncovered == 395200);
    }

    private static void EqualPayDifferentHomes()
    {
        var shared = WorkRoll.Assign(100, 20, 400, 100, 1);
        var focused = WorkRoll.Assign(100, 20, 400, 80, 1);
        Check(shared.Wages == 2400 && focused.Wages == 2400 && shared.Jobs == focused.Jobs);
        Check(shared.Spend(24, 0) is { Deficit: 0, ShortHomes: 0, Receipts: 2400 });
        Check(focused.Spend(24, 0) is { Deficit: 80, ShortHomes: 20, AddedSavings: 80, Receipts: 2320, Unmet: 80 });
        Check(new WageGroup(1, 11, 1).Classify(11) == Workload.LongUnderemployment);
        Check(new WageGroup(1, 27, 1).Classify(24) == Workload.Overworked);
        Check(WorkRoll.Assign(100, 20, 0, 80, 1).Spend(25.8m, 0).Deficit == 580);
    }

    private static void CreditNotIncome()
    {
        var roll = WorkRoll.Assign(100, 20, 400, 80, 1);
        var credit = roll.Spend(24, 4);
        Check(credit is { Sales: 2400, Receipts: 2320, OnCredit: 80, AddedSavings: 80, Unmet: 0 });
        Check(credit.NextOrder(100, 1) == 2320 && credit.NextOrder(100, 1, repaid: 80) == 2400);
        Check(credit.NextOrder(120, 1, repaid: 80) == 2000);
        Check(roll.Spend(24, 4, 1, 1, 1) is { OnCredit: 20, Unmet: 0, Withdrawals: 20 });
    }

    private static void Workshop()
    {
        Production Make(decimal order, decimal productivity, decimal transport = 2000) =>
            Production.Supply(order, 400, productivity, 1, 500, 2000, 2000, transport, 2000, prepaid: 1000);
        Check(Make(1000, 2.5m) is { AddedValue: 600, Residual: 200, Payroll: 400, Receivable: 0 });
        Check(Make(1000, 3.125m).Workdays == 320 && Make(1250, 3.125m).Workdays == 400);
        Check(Make(1500, 3.125m) is { Workdays: 480, Receivable: 500 });
        Check(Make(1000, 2.5m, 700) is { Delivered: 700, Collected: 700, Backlog: 300 });
    }

    private static void FieldProjection()
    {
        var view = WinterMarket.Evaluate(Example);
        Check(view is { ShortHomes: 20, Deficit: 80, Wages: 2400, Workdays: 2400, Receipts: 2320 });
        Check(view.ArrivalDay == Day(12, 19) && view.Food == 9 && view.AuditBoost);
        Check(WinterMarket.Evaluate(Example with { Route = "reroute" }).ArrivalDay == Day(12, 18));
        Check(WinterMarket.Evaluate(Example with { Credit = true }) is { OnCredit: 80, Receipts: 2320 });
        Check(WinterMarket.Evaluate(Example with { Day = Day(10, 15) }).Workdays == 2000);
        Check(WinterMarket.Evaluate(Example with { Built = false, Coal = "wait" }).ArrivalDay == Day(12, 30));
    }

    private static void CoalAndFinance()
    {
        var crisis = Example with { Coal = "wait", Day = Day(10) };
        Check(WinterMarket.Evaluate(crisis) is { Emergency: true, OutputChange: -9, PriceChange: 6 });
        Check(WinterMarket.Evaluate(crisis with { Mode = "auto" }) is { Emergency: true, OutputChange: -6.5m, PriceChange: 2.5m });
        Check(!WinterMarket.Evaluate(crisis with { Study = "heat" }).Emergency);
        Check(!WinterMarket.Evaluate(crisis with { Day = Day(10, 8) }).Emergency);
        Check(!WinterMarket.Evaluate(crisis with { Day = Day(9, 30) }).Emergency);
    }

    private static void YearlyReceipts()
    {
        for (int quarter = 0; quarter < 4; quarter++)
        {
            int date = Day(2 + quarter * 3);
            Check(WinterMarket.Evaluate(Example with { Day = date - 1 }).PaidTax == 1737375 * quarter);
            Check(WinterMarket.Evaluate(Example with { Day = date }).PaidTax == 1737375 * (quarter + 1));
        }
    }

    private static void ResearchAndShifts()
    {
        Check(FieldStudies.Single(x => x.Id == "audit").Effect.Verification == .20m);
        Check(WinterMarket.Evaluate(Example with { Day = Day(5) }).ResearchCost == 0);
        Check(WinterMarket.Evaluate(Example with { Day = Day(6, 16) }).ResearchCost == 1800);
        Check(WinterMarket.Evaluate(Example with { Day = Day(8) - 1 }).AuditBoost == false);
        Check(WinterMarket.Evaluate(Example with { Day = Day(8) }) is { AuditBoost: true, ResearchCost: 3600 });
        Check(WinterMarket.Evaluate(Example with { Study = "tools" }) is { Workdays: 2320, ShortHomes: 20 });
        Check(WinterMarket.Evaluate(Example with { Study = "tools", Roster = "share" }) is { Workdays: 2320, ShortHomes: 80 });
    }

    private static void ComparisonCards()
    {
        string[] cards = WinterMarket.Comparisons();
        Check(cards.Length is >= 6 and <= 10);
        Check(cards.All(card => card.Split('\n') is [{ Length: >= 2 and <= 24 }, { Length: >= 35 and <= 150 }]));
        Check(cards.SequenceEqual(WinterMarket.Comparisons()));
    }

    private static void EveryStoryPath()
    {
        int count = 0;
        foreach (var mode in new[] { "full", "assisted", "auto" })
        foreach (var study in new[] { "audit", "tools", "heat" })
        foreach (var route in new[] { "reroute", "stagger", "" })
        foreach (var roster in new[] { "share", "focus" })
        foreach (var coal in new[] { "wait", "rail", "import" })
        foreach (var tax in new[] { "old", "a", "b" })
        foreach (bool built in new[] { true, false })
        foreach (bool credit in new[] { true, false })
        foreach (bool law in new[] { true, false })
        {
            var view = WinterMarket.Evaluate(new(Day(12, 31), mode, study, built, route, roster, credit, coal, tax, law));
            Check(view.ArrivalDay >= Day(12, 18) && view.ArrivalDay <= Day(12, 30));
            Check(view.Receipts + view.Deficit == 100 * (view.Food + 15));
            Check(view.OnCredit == (credit ? view.Deficit : 0));
            Check(view.Wages >= view.Receipts && view.ShortHomes is >= 0 and <= 100);
            Check(view.Cities.Sum(x => x.Due) == view.PaidTax);
            count++;
        }
        Check(count == 3888);
    }
}
