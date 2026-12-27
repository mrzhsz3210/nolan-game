using Nolan.Core.Rules;

namespace Nolan.Core.Finance;

/// <summary>尚未成交的资金试算。缺口大于零时，所有分项均不得入账。</summary>
public readonly record struct FundingQuote(decimal Cash, decimal Credit, decimal Placements, decimal Shortfall)
{
    public decimal Borrowing => Credit + Placements;
    public bool Covered => Shortfall == 0;
}

/// <summary>
/// 给指定决议的一笔中央启动款筹资。额度指债务总上限，授信与市场认购均为尚可动用的已确认金额。
/// 账户由内容指定，资金全部通过原有规则批次结算，不另存一套余额。
/// </summary>
public sealed record TreasuryFacility(string BudgetId, string CashId, string DebtId, string CeilingId,
    string CreditId, string PlacementsId)
{
    public static FundingQuote Quote(decimal cost, decimal cash, decimal debt, decimal ceiling, decimal credit,
        decimal placements)
    {
        Money.Require(cost, nameof(cost));
        Money.Require(cash, nameof(cash));
        Money.Require(debt, nameof(debt));
        Money.Require(ceiling, nameof(ceiling));
        Money.Require(credit, nameof(credit));
        Money.Require(placements, nameof(placements));

        decimal own = Math.Min(cash, cost);
        decimal permitted = Math.Min(cost - own, Math.Max(0, ceiling - debt));
        decimal draw = Math.Min(permitted, credit);
        decimal issue = Math.Min(permitted - draw, placements);
        return new(own, draw, issue, cost - own - draw - issue);
    }

    private string[] AccountIds => [BudgetId, CashId, DebtId, CeilingId, CreditId, PlacementsId];

    internal void Validate(RuleBatch start, RuleSnapshot state)
    {
        var ids = AccountIds;
        if (ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length ||
            ids.Any(id => !state.Balances.TryGetValue(id, out decimal value) || !Money.Valid(value)))
            throw new ArgumentException("Start financing requires six distinct valid money accounts.");

        // 账本会截掉超过账户容量的新增余额。举债必须逐分入账，法定额度由 CeilingId 单独约束。
        if (state.Accounts[DebtId].Cap != null)
            throw new ArgumentException("Use a separate statutory ceiling, never clamp outstanding debt.");

        var costs = start.Costs.Where(c => ids.Contains(c.AccountId)).ToArray();
        if (costs.Length != 2 || !costs.Any(c => c.AccountId == BudgetId) || !costs.Any(c => c.AccountId == CashId) ||
            costs.Any(c => !c.Valid || c.Upkeep != 0 || c.Upfront == 0 || !Money.Valid(c.Upfront)) ||
            costs[0].Upfront != costs[1].Upfront ||
            start.Effects.OfType<Effect.ChangeResource>().Any(e => ids.Contains(e.Id)))
            throw new ArgumentException("Expected one matching pair of upfront budget and cash costs and no competing entries.");
    }

    internal RuleResult Prepare(RuleSnapshot state, RuleBatch start, out RuleBatch funded)
    {
        funded = start;
        var balances = state.Balances;
        if (AccountIds.Any(id => !Money.Valid(balances[id])))
            return new(RuleFailure.InvalidCost);

        var cost = start.Costs.Single(c => c.AccountId == CashId);
        var quote = Quote(cost.Upfront, balances[CashId], balances[DebtId], balances[CeilingId],
            balances[CreditId], balances[PlacementsId]);
        if (!quote.Covered)
            return new(RuleFailure.InsufficientBalance);
        if (quote.Borrowing == 0)
            return default;

        // 借款直接付给承办方。预算仍占全额，现金只扣自有部分，借入部分增记一次本金。
        var costs = start.Costs.Replace(cost, cost with { Upfront = quote.Cash });
        if (quote.Credit > 0)
            costs = costs.Add(new(CreditId, quote.Credit));
        if (quote.Placements > 0)
            costs = costs.Add(new(PlacementsId, quote.Placements));
        funded = start with
        {
            Costs = costs,
            Effects = start.Effects.Add(new Effect.ChangeResource(DebtId, quote.Borrowing))
        };
        return default;
    }
}
