using System.Collections.Immutable;
using static Nolan.Core.Rules.RuleFailure;

namespace Nolan.Core.Rules;

public abstract record Condition
{
    public sealed record AtLeast(string Id, decimal Amount) : Condition;
    public sealed record Flag(string Id) : Condition;
    public sealed record Permission(string Id) : Condition;
    public sealed record ExternalState(string Id) : Condition;
    public sealed record All(ImmutableArray<Condition> Items) : Condition;
    public sealed record Any(ImmutableArray<Condition> Items) : Condition;
    public sealed record Not(Condition Item) : Condition;
}

internal static class ConditionEvaluator
{
    internal static RuleResult Evaluate(Condition? item, RuleSnapshot state, RuleContext? context)
    {
        switch (item)
        {
            case Condition.AtLeast(var id, var amount):
                if (string.IsNullOrWhiteSpace(id) || amount < 0)
                    return new(InvalidCondition, id);
                if (!state.Balances.TryGetValue(id, out decimal balance))
                    return new(UnknownAccount, id);
                return new(balance >= amount ? None : BelowThreshold, id);
            case Condition.Flag(var id):
                if (string.IsNullOrWhiteSpace(id))
                    return new(InvalidCondition, id);
                return new(state.Flags.Contains(id) ? None : FlagMissing, id);
            case Condition.Permission(var id):
                if (string.IsNullOrWhiteSpace(id))
                    return new(InvalidCondition, id);
                return new(context?.Permissions.Contains(id) == true ? None : PermissionDenied, id);
            case Condition.ExternalState(var id):
                if (string.IsNullOrWhiteSpace(id))
                    return new(InvalidCondition, id);
                if (context is null || !context.States.TryGetValue(id, out bool active))
                    return new(UnknownState, id);
                return new(active ? None : StateInactive, id);
            case Condition.Not(var child):
                var result = Evaluate(child, state, context);
                if (Unresolved(result))
                    return result;
                return new(result.Success ? NegatedConditionMet : None, result.Id);
            case Condition.All(var items):
                return Group(items, all: true);
            case Condition.Any(var items):
                return Group(items, all: false);
            default:
                return new(InvalidCondition);
        }

        // 全组检查，避免悬空引用因取反或分支顺序不同而意外放行。
        RuleResult Group(ImmutableArray<Condition> items, bool all)
        {
            if (items.IsDefault)
                return new(InvalidCondition);
            RuleResult group = all ? default : new(NoAlternative);
            foreach (var child in items)
            {
                var result = Evaluate(child, state, context);
                if (Unresolved(result))
                    return result;
                if (all && group.Success && !result.Success)
                    group = result;
                if (!all && result.Success)
                    group = default;
            }
            return group;
        }
    }

    private static bool Unresolved(RuleResult result) => result.Failure is InvalidCondition or UnknownAccount or UnknownState;
}
