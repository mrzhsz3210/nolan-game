using System.Collections.Immutable;

namespace Nolan.Core.Rules;

/// <summary>一次调用私有的账本。只在整个操作成功后提交余额，不将临时修正写回定义。</summary>
internal sealed class ResourceLedger(RuleSnapshot state)
{
    private ImmutableSortedDictionary<string, ResourceAccount> _accounts = state.Accounts;
    internal ImmutableDictionary<string, decimal>.Builder Balances { get; } = state.Balances.ToBuilder();

    internal RuleResult Configure(RuleContext? context)
    {
        if (context is null)
            return default;
        foreach (var item in context.Resources)
        {
            if (!_accounts.TryGetValue(item.AccountId, out var account))
                return new(RuleFailure.UnknownAccount, item.AccountId);
            var effective = account with { Growth = item.Growth ?? account.Growth, Cap = item.Cap ?? account.Cap };
            if (!effective.ValidRate)
                return new(RuleFailure.InvalidOverride, item.AccountId);
            _accounts = _accounts.SetItem(account.Id, effective);
        }
        return default;
    }

    internal RuleResult Change(string id, decimal delta)
    {
        if (!Balances.TryGetValue(id, out decimal balance))
            return new(RuleFailure.UnknownAccount, id);
        if (delta < -balance)
            return new(RuleFailure.InsufficientBalance, id);

        // 上限限制新增入账。调低上限时不以一笔收入为由冲销既有余额。
        if (delta > 0 && _accounts[id].Cap is decimal cap)
        {
            if (balance >= cap)
                return default;
            if (delta >= cap - balance)
            {
                Balances[id] = cap;
                return default;
            }
        }

        try
        {
            decimal next = balance + delta;
            // decimal 在极大余额上也可能无异常地舍去微额收支。
            if (next - balance != delta || next - delta != balance)
                return new(RuleFailure.NumericOverflow, id);
            Balances[id] = next;
            return default;
        }
        catch (OverflowException)
        {
            return new(RuleFailure.NumericOverflow, id);
        }
    }

    private readonly record struct Tick(string AccountId, decimal Delta, long Period);

    internal RuleResult Settle(long target, ReadOnlySpan<ActiveCost> active, SettlementOrder order)
    {
        // 每条收支只排一个到期点。同刻同类按账户或费用输入顺序处理。
        var queue = new PriorityQueue<Tick, (long Minute, int Phase, int Index)>();
        int growthPhase = order == SettlementOrder.GrowthFirst ? 0 : 1;
        foreach (var account in _accounts.Values)
            if (account.Growth > 0)
                Schedule(new(account.Id, account.Growth, account.PeriodMinutes!.Value), state.InitialMinute, growthPhase);

        foreach (var (cost, start) in active)
        {
            if (!cost.Valid || start < 0 || start > state.CurrentMinute)
                return new(RuleFailure.InvalidCost, cost.AccountId);
            if (!Balances.ContainsKey(cost.AccountId))
                return new(RuleFailure.UnknownAccount, cost.AccountId);
            if (cost.Upkeep > 0)
                Schedule(new(cost.AccountId, -cost.Upkeep, cost.PeriodMinutes!.Value), start, 1 - growthPhase);
        }

        while (queue.TryDequeue(out var tick, out var due))
        {
            var result = Change(tick.AccountId, tick.Delta);
            if (!result.Success)
                return result with { Minute = due.Minute };
            if (active.IsEmpty && Balances[tick.AccountId] >= _accounts[tick.AccountId].Cap)
                continue; // 本段无支出，已经存满的账户无需再排入账。
            if (target - due.Minute >= tick.Period)
                queue.Enqueue(tick, (due.Minute + tick.Period, due.Phase, due.Index));
        }
        return default;

        void Schedule(Tick tick, long origin, int phase)
        {
            long delay = tick.Period - (state.CurrentMinute - origin) % tick.Period;
            if (target - state.CurrentMinute >= delay)
                queue.Enqueue(tick, (state.CurrentMinute + delay, phase, queue.Count));
        }
    }
}
