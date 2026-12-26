using System.Collections.Immutable;

namespace Nolan.Core.Rules;

/// <summary>内存检查点保留余额、标志和增长周期起点。活动费用及外部输入由其所属模块另行保存。</summary>
public sealed record RuleSnapshot
{
    public long CurrentMinute { get; internal init; }
    public ImmutableDictionary<string, decimal> Balances { get; internal init; }
    public ImmutableHashSet<string> Flags { get; internal init; }
    internal long InitialMinute { get; }
    internal ImmutableSortedDictionary<string, ResourceAccount> Accounts { get; }

    internal RuleSnapshot(IEnumerable<ResourceAccount> accounts, long initialMinute, IEnumerable<string>? flags)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialMinute);
        CurrentMinute = InitialMinute = initialMinute;
        Flags = RuleContext.IdSet(flags);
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
