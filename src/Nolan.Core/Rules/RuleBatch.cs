using System.Collections.Immutable;

namespace Nolan.Core.Rules;

public sealed record RuleBatch
{
    public ImmutableArray<ResourceCost> Costs { get; init; } = [];
}

/// <summary>本次检查或结算时的外部输入，由调用方在变化边界分段提供。</summary>
public sealed class RuleContext
{
    internal ImmutableArray<ResourceOverride> Resources { get; }

    public RuleContext(IEnumerable<ResourceOverride>? resources = null)
    {
        Resources = resources?.ToImmutableArray() ?? [];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in Resources)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(item.AccountId);
            if (!seen.Add(item.AccountId))
                throw new ArgumentException($"Duplicate override for '{item.AccountId}'.", nameof(resources));
        }
    }
}

public enum RuleFailure
{
    None,
    UnknownAccount,
    InvalidCost,
    InvalidOverride,
    InsufficientBalance,
    NumericOverflow
}

/// <summary>失败时指明目标 ID。跨期收支失败时另附首次失败的到期分钟。</summary>
public readonly record struct RuleResult(RuleFailure Failure, string? Id = null, long? Minute = null)
{
    public bool Success => Failure == RuleFailure.None;
}
