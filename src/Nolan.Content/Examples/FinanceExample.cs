using Nolan.Core.Finance;
using Nolan.Core.Operations;
using static Nolan.Content.Examples.GranaryExample;

namespace Nolan.Content.Examples;

/// <summary>合成试算。金额以洛朗计。沿用仓场决议，只替换开工时的资金来源。</summary>
public static class FinanceExample
{
    public const string Debt = "principal", Ceiling = "debt-ceiling", Credit = "available-credit";
    public const string Placements = "confirmed-placements";
    public const decimal Withdrawal = 250000m, Approved = 150000m;
    public static readonly BankPosition Illiquid = new(100000m, 900000m, 900000m);
    public static readonly BankPosition Impaired = new(100000m, 650000m, 900000m);
    public static readonly FinanceSafeguards Guard = new(spreadLimit: 0.25m, directLimit: 0.5m);
    public static readonly EconomicImpact CoalDelay = new(0, -6m, 2m);
    public static readonly EconomicImpact BankPanic = new(2m, -3m, 4m);

    public static readonly TreasuryFacility Facility = new(Budget, Cash, Debt, Ceiling, Credit, Placements);

    public static OperationScenario Granary(decimal cash = 12000m, decimal debt = 0, decimal ceiling = 8000m,
        decimal credit = 5000m, decimal placements = 3000m)
    {
        var balances = new Dictionary<string, decimal>
        {
            [Cash] = cash, [Budget] = CentralCost, [Local] = LocalCost
        };
        return Scenario with
        {
            Accounts =
            [
                .. Scenario.Accounts.Select(x => balances.TryGetValue(x.Resource.Id, out var amount)
                    ? x with { Resource = x.Resource with { InitialBalance = amount } } : x),
                new(new(Debt, debt), IsPublic: true),
                new(new(Ceiling, ceiling), IsPublic: true),
                new(new(Credit, credit), IsPublic: false),
                new(new(Placements, placements), IsPublic: false)
            ],
            Operations = [.. Scenario.Operations.Select(x => x.Key == Project ? x with { StartFinancing = Facility } : x)]
        };
    }
}
