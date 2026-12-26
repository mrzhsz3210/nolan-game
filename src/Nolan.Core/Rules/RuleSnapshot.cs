using System.Collections.Immutable;

namespace Nolan.Core.Rules;

/// <summary>内存检查点保留余额及完整周期的计算起点。恢复时不重新发放初值。</summary>
public sealed record RuleSnapshot
{
    public long CurrentMinute { get; internal init; }
    public ImmutableDictionary<string, decimal> Balances { get; internal init; }
    internal long InitialMinute { get; }
    internal ImmutableSortedDictionary<string, ResourceAccount> Accounts { get; }

    internal RuleSnapshot(IEnumerable<ResourceAccount> accounts, long initialMinute)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialMinute);
        CurrentMinute = InitialMinute = initialMinute;
        ArgumentNullException.ThrowIfNull(accounts);
        var definitions = ImmutableSortedDictionary.CreateBuilder<string, ResourceAccount>(StringComparer.Ordinal);
        foreach (var account in accounts)
        {
            ArgumentNullException.ThrowIfNull(account);
            ArgumentException.ThrowIfNullOrWhiteSpace(account.Id);
            if (!account.ValidRate || account.InitialBalance < 0 || account.InitialBalance > account.Cap)
                throw new ArgumentException($"Invalid initial balance or rates for '{account.Id}'.", nameof(accounts));
            if (!definitions.TryAdd(account.Id, account))
                throw new ArgumentException($"Duplicate account '{account.Id}'.", nameof(accounts));
        }
        Accounts = definitions.ToImmutable();
        Balances = Accounts.ToImmutableDictionary(item => item.Key, item => item.Value.InitialBalance, StringComparer.Ordinal);
    }
}
