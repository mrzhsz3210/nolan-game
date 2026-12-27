using System.Collections.Immutable;
using Nolan.Core.Finance;

namespace Nolan.Core.Winter.Economy;

/// <summary>金额统一用洛朗。只有入账才舍入，任何差额保留到下期或按余数分配。</summary>
public static class Settlement
{
    public static decimal Post(decimal amount) => decimal.Round(amount, 2, MidpointRounding.ToEven);

    public static decimal Period(decimal annual, int sequence, int periods = 12)
    {
        Money.Require(annual, nameof(annual));
        if (sequence < 1 || sequence > periods) throw new ArgumentOutOfRangeException(nameof(sequence));
        return Post(annual * sequence / periods) - Post(annual * (sequence - 1) / periods);
    }

    public static ImmutableArray<int> People(int total, params ReadOnlySpan<decimal> weights) =>
        [.. Divide(total, weights).Select(value => checked((int)value))];

    public static ImmutableArray<decimal> Split(decimal total, params ReadOnlySpan<decimal> weights) =>
        [.. Divide((long)(Money.Require(total, nameof(total)) * 100), weights).Select(value => value / 100m)];

    private static long[] Divide(long total, ReadOnlySpan<decimal> weights)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(total);
        decimal scale = 0;
        foreach (decimal weight in weights) scale += Nonnegative(weight);
        var parts = new long[weights.Length];
        if (total == 0) return parts;
        if (scale == 0) throw new ArgumentException("Cannot distribute a nonzero amount with no weights.");
        var remainders = new decimal[weights.Length];
        for (int i = 0; i < weights.Length; i++)
        {
            decimal share = total * weights[i] / scale;
            parts[i] = (long)share;
            remainders[i] = share - parts[i];
        }
        int rest = checked((int)(total - parts.Sum()));
        foreach (var i in Enumerable.Range(0, weights.Length).OrderByDescending(i => remainders[i]).Take(rest))
            parts[i]++;
        return parts;
    }

    internal static decimal Nonnegative(decimal value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        return value;
    }

    internal static decimal Fraction(decimal value) =>
        value is >= 0 and <= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value));

    internal static void Amounts(params ReadOnlySpan<decimal> values)
    {
        foreach (var value in values) Money.Require(value, nameof(values));
    }
}
