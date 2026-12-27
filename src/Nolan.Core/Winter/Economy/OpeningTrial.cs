namespace Nolan.Core.Winter.Economy;

/// <summary>第 27 章首轮预算与固定输入，专供无冲击基线和逐项反事实试验。</summary>
public static partial class WinterCalibration
{
    public static EconomyTrial OpeningTrial(params ReadOnlySpan<Shock> shocks)
    {
        var authority = new BudgetPlan(new Dictionary<BudgetItem, Allocation>
        {
            [BudgetItem.Relief] = new(5084000, 0),
            [BudgetItem.Postal] = new(630000, 0),
            [BudgetItem.Administration] = new(600000, 0),
            [BudgetItem.Defence] = new(700000, 0),
            [BudgetItem.Works] = new(550000, 0),
            [BudgetItem.Research] = new(60000, 0),
            [BudgetItem.Interest] = new(100000, 0),
            [BudgetItem.Contingency] = new(276000, 0)
        });
        var loans = new DebtBook(0,
        [
            Initial("short", Maturity.Short, 500000, 12),
            Initial("medium", Maturity.Medium, 900000, 36),
            Initial("long", Maturity.Long, 600000, 84)
        ]);
        return new(Cities, authority, loans, new(900000, authority.Total, loans.Principal, 4000000, 400000),
            630000 + 420500, 100, 1080000, 1020000, 0, [.. shocks]);
    }

    private static BondSeries Initial(string id, Maturity term, decimal amount, int due) =>
        new(id, "central", "loran", term, amount, .05m, 0, due, Settlement.Split(amount, 40, 20, 20, 10, 10, 0));
}
