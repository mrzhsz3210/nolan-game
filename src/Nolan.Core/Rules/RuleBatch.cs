using System.Collections.Immutable;

namespace Nolan.Core.Rules;

/// <summary>先按原状态检查条件，再扣一次性费用和启动费用，最后按声明顺序执行效果。</summary>
public sealed record RuleBatch
{
    public Condition? Requires { get; init; }
    public ImmutableArray<ResourceCost> Costs { get; init; } = [];
    public ImmutableArray<Effect> Effects { get; init; } = [];
}

public abstract record Effect(string Id)
{
    public sealed record ChangeResource(string Id, decimal Delta) : Effect(Id);
    public sealed record SetFlag(string Id, bool Value) : Effect(Id);
}

/// <summary>权限集合只列出已授予的权限。外部状态需要显式提供真假，缺失表示无法判定。</summary>
public sealed class RuleContext
{
    internal ImmutableArray<ResourceOverride> Resources { get; }
    internal ImmutableHashSet<string> Permissions { get; }
    internal ImmutableDictionary<string, bool> States { get; }

    public RuleContext(IEnumerable<ResourceOverride>? resources = null, IEnumerable<string>? permissions = null,
        IReadOnlyDictionary<string, bool>? states = null)
    {
        Permissions = IdSet(permissions);
        States = states?.ToImmutableDictionary(StringComparer.Ordinal) ?? ImmutableDictionary<string, bool>.Empty;
        foreach (string id in States.Keys)
            ArgumentException.ThrowIfNullOrWhiteSpace(id);

        Resources = resources?.ToImmutableArray() ?? [];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in Resources)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(item.AccountId);
            if (!seen.Add(item.AccountId))
                throw new ArgumentException($"Duplicate override for '{item.AccountId}'.", nameof(resources));
        }
    }

    internal static ImmutableHashSet<string> IdSet(IEnumerable<string>? ids)
    {
        var set = ids?.ToImmutableHashSet(StringComparer.Ordinal) ?? ImmutableHashSet<string>.Empty;
        foreach (string id in set)
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return set;
    }
}

public enum RuleFailure
{
    None,
    UnknownAccount,
    InvalidCost,
    InvalidOverride,
    InsufficientBalance,
    NumericOverflow,
    InvalidCondition,
    InvalidEffect,
    BelowThreshold,
    FlagMissing,
    PermissionDenied,
    UnknownState,
    StateInactive,
    NoAlternative,
    NegatedConditionMet
}

/// <summary>失败时返回原因及可定位的目标 ID。跨期收支失败时另附首次失败的到期分钟。</summary>
public readonly record struct RuleResult(RuleFailure Failure, string? Id = null, long? Minute = null)
{
    public bool Success => Failure == RuleFailure.None;
}
