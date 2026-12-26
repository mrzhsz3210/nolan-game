namespace Nolan.Core.Rules;

/// <summary>单写入者。每次提交重新检查，实例的去重和持续费用的启停由调用方负责。</summary>
public sealed class RuleSession
{
    private RuleSnapshot _state;

    public RuleSession(IEnumerable<ResourceAccount> accounts, long initialMinute = 0)
        : this(new RuleSnapshot(accounts, initialMinute)) { }

    private RuleSession(RuleSnapshot snapshot) => _state = snapshot;

    public RuleSnapshot Capture() => _state;

    public static RuleSession Restore(RuleSnapshot snapshot) =>
        new(snapshot ?? throw new ArgumentNullException(nameof(snapshot)));

    public RuleResult Check(RuleBatch batch, RuleContext? context = null) => Execute(batch, context, commit: false);

    public RuleResult Apply(RuleBatch batch, RuleContext? context = null) => Execute(batch, context, commit: true);

    private RuleResult Execute(RuleBatch batch, RuleContext? context, bool commit)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (batch.Costs.IsDefault)
            throw new ArgumentException("Missing cost list.", nameof(batch));
        var ledger = new ResourceLedger(_state);
        var result = ledger.Configure(context);
        if (!result.Success)
            return result;

        foreach (var cost in batch.Costs)
        {
            if (!cost.Valid)
                return new(RuleFailure.InvalidCost, cost.AccountId);
            result = ledger.Change(cost.AccountId, -cost.Upfront);
            if (!result.Success)
                return result;
        }

        if (commit)
            _state = _state with { Balances = ledger.Balances.ToImmutable() };
        return default;
    }

    public RuleResult AdvanceTo(long targetMinute, RuleContext? context = null) =>
        AdvanceTo(targetMinute, [], SettlementOrder.GrowthFirst, context);

    /// <summary>结算 (当前分钟, 目标分钟]。有效修正、在办项目或同刻顺序改变时分段调用。</summary>
    public RuleResult AdvanceTo(long targetMinute, ReadOnlySpan<ActiveCost> activeCosts,
        SettlementOrder order, RuleContext? context = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(targetMinute, _state.CurrentMinute);
        if (!Enum.IsDefined(order))
            throw new ArgumentOutOfRangeException(nameof(order));

        var ledger = new ResourceLedger(_state);
        var result = ledger.Configure(context);
        if (result.Success)
            result = ledger.Settle(targetMinute, activeCosts, order);
        if (result.Success)
            _state = _state with { CurrentMinute = targetMinute, Balances = ledger.Balances.ToImmutable() };
        return result;
    }
}
