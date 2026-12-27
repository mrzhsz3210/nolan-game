using System.Runtime.CompilerServices;
using Nolan.Core.Decisions;
using Nolan.Core.Finance;
using Nolan.Core.Operations;
using Nolan.Core.Rules;
using static Nolan.Content.Examples.FinanceExample;
using static Nolan.Content.Examples.GranaryExample;
using static Nolan.Core.Decisions.DecisionBlock;
using static Nolan.Core.Finance.FinanceMode;
using static Nolan.Core.Finance.FinanceOrigin;
using static Nolan.Core.Finance.FinanceResponse;
using static Nolan.Core.Finance.FinanceSeverity;

internal static class Program
{
    private static int Main()
    {
        Action[] cases =
        [
            OneWayHandoff, MarketMatrix, StoryContinuity, InvalidOptions, LiquidityAndLoss, RejectedWithdrawal,
            FundingOrder, FundingGrid, InvalidMoney, JointSettlement, CashOnly, CeilingExhausted, MissingPlacement,
            OtherPrerequisites, CompetingExpense, RollbackAfterPayment, ReplayAcrossReview, InvalidMappings,
            InvalidCosts, ExistingDecision, GuardedSupplyShock, NetImpact
        ];
        int failed = 0;
        foreach (var test in cases)
        {
            try
            {
                test();
                Console.WriteLine($"PASS {test.Method.Name}");
            }
            catch (Exception error)
            {
                failed++;
                Console.Error.WriteLine($"FAIL {test.Method.Name} {error}");
            }
        }
        Console.WriteLine($"Finance tests passed {cases.Length - failed}/{cases.Length}");
        return failed == 0 ? 0 : 1;
    }

    private static void OneWayHandoff()
    {
        var initial = FinanceParticipation.Unopened;
        var before = initial.Select(Manual);
        var middle = before.Select(Guided);
        var after = middle.Select(Managed);
        Check(initial.Mode == null && before.Mode == Manual && middle.Mode == Guided && after.Mode == Managed);
        Check(before.Select(Managed) == after && before.Select(Manual) == before);
        Throws<InvalidOperationException>(() => after.Select(Guided));
        Throws<InvalidOperationException>(() => after.Select(Manual));
        Throws<InvalidOperationException>(() => middle.Select(Manual));
        Check(initial.Select(Guided).Mode == Guided && initial.Select(Managed).Mode == Managed);
    }

    private static void MarketMatrix()
    {
        var initial = FinanceParticipation.Unopened;
        foreach (var scale in Enum.GetValues<FinanceSeverity>())
        foreach (bool policy in new[] { false, true })
        {
            Check(initial.RespondTo(Market, scale, policy) == Background);
            Check(initial.Select(Managed).RespondTo(Market, scale, policy) == Background);
            var guided = initial.Select(Guided).RespondTo(Market, scale, policy);
            var manual = initial.Select(Manual).RespondTo(Market, scale, policy);
            Check(guided == (scale == Major ? Takeover : scale == Moderate && policy ? PolicyChoice : Background));
            Check(manual == (scale == Major ? Takeover : scale == Routine ? Background : Optional));
        }
    }

    private static void StoryContinuity()
    {
        var branch = FinanceParticipation.Unopened;
        foreach (var choice in new[] { Manual, Guided, Managed })
        {
            branch = branch.Select(choice);
            foreach (var scale in Enum.GetValues<FinanceSeverity>())
            {
                Check(branch.RespondTo(RequiredStory, scale) == Takeover);
                Check(branch.RespondTo(ScriptedFocus, scale) == (scale == Major ? Takeover : PolicyChoice));
            }
        }
        Check(branch.RespondTo(Market, Major) == Background);
        Check(branch.RespondTo(RequiredStory, Major) == Takeover);
    }

    private static void InvalidOptions()
    {
        var branch = FinanceParticipation.Unopened;
        Throws<ArgumentOutOfRangeException>(() => branch.Select((FinanceMode)42));
        Throws<ArgumentOutOfRangeException>(() => branch.RespondTo((FinanceOrigin)42, Minor));
        Throws<ArgumentOutOfRangeException>(() => branch.RespondTo(RequiredStory, (FinanceSeverity)42));
    }

    private static void GuardedSupplyShock()
    {
        var managed = FinanceParticipation.Unopened.Select(Managed);
        Check(Guard.Combine(managed, [BankPanic], CoalDelay) == new EconomicImpact(0.25m, -6.5m, 2.5m));
        Check(Guard.Combine(managed, [], CoalDelay) == CoalDelay);
        Check(Guard.Combine(managed, [], BankPanic) == BankPanic); // 同样幅度由剧本直接规定时不减免。
        foreach (var choice in new[] { Guided, Manual })
            Check(Guard.Combine(FinanceParticipation.Unopened.Select(choice), [BankPanic], CoalDelay)
                  == new EconomicImpact(2, -9, 6));
    }

    private static void NetImpact()
    {
        var managed = FinanceParticipation.Unopened.Select(Managed);
        EconomicImpact boom = new(-2, 3, -4);
        Check(Guard.Combine(managed, [boom, boom]) == new EconomicImpact(-0.25m, 0.5m, -0.5m));
        Check(Guard.Combine(managed, [BankPanic, boom]) == default);
        Check(Guard.Combine(managed, [BankPanic, new(-1.9m, 2.8m, -3.7m)]) == new EconomicImpact(0.1m, -0.2m, 0.3m));
        Check(Guard.Combine(managed, [BankPanic, BankPanic]) == Guard.Combine(managed, [BankPanic]));
        Throws<ArgumentOutOfRangeException>(() => new FinanceSafeguards(-1, 0));
    }

    private static void LiquidityAndLoss()
    {
        Check(Illiquid.NetAssets == 100000m && Impaired.NetAssets == -150000m);
        foreach (var bank in new[] { Illiquid, Impaired })
        {
            Check(bank.Shortfall(Withdrawal) == 150000m);
            Check(bank.TryPay(Withdrawal, Approved + 1, out var paid));
            Check(paid.Cash == 0 && paid.Deposits == 650000m && paid.EmergencyDebt == 150000m);
            Check(paid.NetAssets == bank.NetAssets && bank.EmergencyDebt == 0);
            Check(paid.TryPay(0.01m, 1, out var second) && second.EmergencyDebt == 150000.01m);
            Check(second.NetAssets == bank.NetAssets);
        }
        Check(Illiquid.TryPay(200m, Approved, out var small) && small.Cash == 99800m && small.EmergencyDebt == 0);
    }

    private static void RejectedWithdrawal()
    {
        Check(!Impaired.TryPay(Withdrawal, Approved - 0.01m, out var unchanged) && unchanged == Impaired);
        Throws<ArgumentOutOfRangeException>(() => Illiquid.Shortfall(Illiquid.Deposits + 0.01m));
        Throws<ArgumentOutOfRangeException>(() => Illiquid.TryPay(Withdrawal, -1, out _));
        Throws<ArgumentOutOfRangeException>(() => Illiquid.Shortfall(0.001m));
        Throws<ArgumentOutOfRangeException>(() => new BankPosition(-1, 0, 0));
    }

    private static void FundingOrder()
    {
        Check(TreasuryFacility.Quote(20000, 12000, 0, 8000, 5000, 3000) == new FundingQuote(12000, 5000, 3000, 0));
        Check(TreasuryFacility.Quote(20000, 12000, 5000, 8000, 8000, 0) == new FundingQuote(12000, 3000, 0, 5000));
        Check(TreasuryFacility.Quote(20000, 12000, 0, 8000, 5000, 2000).Shortfall == 1000);
        Check(TreasuryFacility.Quote(1, 0.99m, 2, 5, 1, 1) == new FundingQuote(0.99m, 0.01m, 0, 0));
    }

    private static void FundingGrid()
    {
        // 以整数赫勒独立穷举边界，检验有旧债及下调债限的场景。
        int[] levels = [0, 1, 2, 5, 9, 10];
        foreach (var cost in levels)
        foreach (var cash in levels)
        foreach (var debt in levels)
        foreach (var ceiling in levels)
        foreach (var line in levels)
        foreach (var sales in levels)
        {
            var q = TreasuryFacility.Quote(cost / 100m, cash / 100m, debt / 100m, ceiling / 100m, line / 100m, sales / 100m);
            int space = Math.Max(0, ceiling - debt);
            int available = cash + Math.Min(space, line + sales);
            Check(q.Cash * 100 == Math.Min(cost, cash) && q.Covered == (available >= cost));
            Check(q.Shortfall * 100 == Math.Max(0, cost - available));
            Check((q.Cash + q.Borrowing + q.Shortfall) * 100 == cost && q.Borrowing * 100 <= space);
            Check(q.Credit * 100 <= line && q.Placements * 100 <= sales && (q.Placements == 0 || q.Credit * 100 == line));
        }
    }

    private static void InvalidMoney()
    {
        foreach (var value in new[] { -1m, 0.001m, decimal.MaxValue })
        {
            Throws<ArgumentOutOfRangeException>(() => TreasuryFacility.Quote(value, 0, 0, 0, 0, 0));
            Throws<ArgumentOutOfRangeException>(() => TreasuryFacility.Quote(1, 0, 0, 0, 0, value));
            Throws<ArgumentException>(() => new OperationSession(Granary(credit: value), DemoSeed));
        }
    }

    private static void JointSettlement()
    {
        var session = new OperationSession(Granary(), DemoSeed);
        var before = session.Capture();
        Check(session.Query(Project)?.Block == None && ReferenceEquals(session.Capture(), before));
        Check(session.Account(Credit) == null && session.Account(Placements) == null);
        Check(session.Start(Project, FirstRequest) == None);
        var paid = session.Capture();
        var balance = paid.Rules.Balances;
        Check(balance[Budget] == 0 && balance[Cash] == 0 && balance[Points] == 35 && balance[Local] == 0);
        Check(balance[Credit] == 0 && balance[Placements] == 0 && balance[Debt] == 8000 && balance[Ceiling] == 8000);
        Check(session.Start(Project, "duplicate") == InProgress && ReferenceEquals(session.Capture(), paid));
        Check(before.Rules.Balances[Debt] == 0 && before.Rules.Balances[Cash] == 12000);

        var borrowed = new OperationSession(Granary(cash: 0, debt: 12, ceiling: 20012, credit: 20001), DemoSeed);
        Check(borrowed.Start(Project, FirstRequest) == None);
        var rest = borrowed.Capture().Rules.Balances;
        Check(rest[Debt] == 20012 && rest[Credit] == 1 && rest[Placements] == 3000 && rest[Cash] == 0);
    }

    private static void CashOnly()
    {
        var session = new OperationSession(Granary(cash: 20000.01m, debt: 12, ceiling: 10), DemoSeed);
        Check(session.Start(Project, FirstRequest) == None);
        var balance = session.Capture().Rules.Balances;
        Check(balance[Debt] == 12 && balance[Cash] == 0.01m && balance[Credit] == 5000 && balance[Placements] == 3000);
    }

    private static void CeilingExhausted()
    {
        Rejected(Granary(ceiling: 3000, credit: 8000, placements: 0));
        Rejected(Granary(debt: 0.01m));
        Rejected(Granary(debt: 9000m));
    }

    private static void MissingPlacement()
    {
        Rejected(Granary(placements: 2000));
        Rejected(Granary(placements: 2999.99m));
    }

    private static void OtherPrerequisites()
    {
        Rejected(Granary() with { Permissions = [] });
        foreach (var pair in new[] { (Points, 24m), (Local, 9999m), (Budget, 19999m) })
        {
            var scenario = Granary();
            Rejected(scenario with
            {
                Accounts = [.. scenario.Accounts.Select(x => x.Resource.Id == pair.Item1
                    ? x with { Resource = x.Resource with { InitialBalance = pair.Item2 } } : x)]
            }, pair.Item1);
        }
    }

    private static void Rejected(OperationScenario scenario, string? reason = null)
    {
        var session = new OperationSession(scenario, DemoSeed);
        var before = session.Capture();
        Check(session.Query(Project) is { Block: Conditions } view && view.PublicReasonKey == reason);
        Check(session.Start(Project, FirstRequest) == Conditions && ReferenceEquals(before, session.Capture()));
    }

    private static void CompetingExpense()
    {
        var scenario = Granary();
        var expense = new OperationDefinition(new("prior-payment", 0, DecisionOutcome.Success, []), City)
        {
            Start = new() { Costs = [new(Cash, 0.01m)] }
        };
        var session = new OperationSession(scenario with { Operations = [.. scenario.Operations, expense] }, DemoSeed);
        Check(session.Query(Project)?.Block == None);
        Check(session.Start(expense.Key, "other") == None);
        var after = session.Capture();
        Check(session.Start(Project, FirstRequest) == Conditions && ReferenceEquals(after, session.Capture()));
        Check(after.Rules.Balances[Debt] == 0 && after.Rules.Balances[Cash] == 11999.99m);
    }

    private static void RollbackAfterPayment()
    {
        var scenario = Granary();
        var work = scenario.Operations.Single(x => x.Key == Project);
        var invalid = work with { During = work.During! with { Stages = [new("temporary", long.MaxValue)] } };
        var session = new OperationSession(scenario with { Operations = [invalid] }, DemoSeed, initialMinute: 1);
        var before = session.Capture();
        Throws<OverflowException>(() => session.Start(Project, FirstRequest));
        Check(ReferenceEquals(before, session.Capture()) && before.Rules.Balances[Debt] == 0);
    }

    private static void ReplayAcrossReview()
    {
        var original = new OperationSession(Granary(), DemoSeed);
        Check(original.Start(Project, FirstRequest) == None);
        var signed = original.Capture();
        var session = OperationSession.RestoreForReplay(signed);
        Check(session.Start(Project, "retry") == InProgress);
        Check(session.AdvanceTo(FinishAt) == None && session.CurrentMinute == ReviewAt);
        var prompt = session.Pending ?? throw new InvalidOperationException("Expected the review.");
        var decision = session.Capture();
        foreach (var resumed in new[] { session, OperationSession.RestoreForPlayer(decision, 33) })
        {
            Check(resumed.Answer(prompt.InstanceId, prompt.StageId, Reroute) == None);
            Check(resumed.AdvanceTo(FinishAt) == None && resumed.Query(FollowUp)?.Block == None);
            Check(resumed.Capture().Rules.Balances[Debt] == 8000 && resumed.Account(Points)?.Balance == 35);
        }
        Check(original.CurrentMinute == 0 && signed.Rules.Balances[Debt] == 8000);
    }

    private static void InvalidMappings()
    {
        var scenario = Granary();
        var work = scenario.Operations.Single(x => x.Key == Project);
        foreach (var bad in new[] { Facility with { CreditId = Cash }, Facility with { CeilingId = "missing" },
                     Facility with { DebtId = "" } })
            Throws<ArgumentException>(() => new OperationSession(scenario with
                { Operations = [work with { StartFinancing = bad }] }, DemoSeed));
        Throws<ArgumentException>(() => new OperationSession(scenario with
        {
            Accounts = [.. scenario.Accounts.Select(x => x.Resource.Id == Debt
                ? x with { Resource = x.Resource with { Cap = 1m } } : x)]
        }, DemoSeed));
    }

    private static void InvalidCosts()
    {
        var scenario = Granary();
        var work = scenario.Operations.Single(x => x.Key == Project);
        var start = work.Start;
        RuleBatch[] invalid =
        [
            start with { Costs = [new(Cash, 1)] },
            start with { Costs = [new(Cash, 1), new(Budget, 2)] },
            start with { Costs = [new(Cash, 1, 1, 1), new(Budget, 1)] },
            start with { Costs = [.. start.Costs, new(Placements, 1)] },
            start with { Costs = [.. start.Costs, new(Cash, 1)] },
            start with { Effects = [new Effect.ChangeResource(Debt, -100)] },
            start with { Effects = [new Effect.ChangeResource(Cash, 1)] }
        ];
        foreach (var bad in invalid)
            Throws<ArgumentException>(() => new OperationSession(scenario with
                { Operations = [work with { Start = bad }] }, DemoSeed));
    }

    private static void ExistingDecision()
    {
        var session = new OperationSession(Scenario, DemoSeed);
        Check(session.Start(Project, FirstRequest) == None);
        Check(session.Account(Cash)?.Balance == 25000 && !session.Capture().Rules.Balances.ContainsKey(Debt));
        var scenario = Granary();
        var plain = scenario.Operations.Single(x => x.Key == Project) with { StartFinancing = null };
        Rejected(scenario with { Operations = [plain] }, Cash);
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
            throw new InvalidOperationException(expression);
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }
}
