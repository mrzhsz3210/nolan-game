namespace Nolan.Core.Finance;

/// <summary>同一对象同一结算期的增量。利差用百分点，产出与物价用百分数，1 表示 1%。</summary>
public readonly record struct EconomicImpact(decimal SpreadPoints, decimal OutputPercent, decimal PricePercent)
{
    public static EconomicImpact operator +(EconomicImpact x, EconomicImpact y) =>
        new(x.SpreadPoints + y.SpreadPoints, x.OutputPercent + y.OutputPercent, x.PricePercent + y.PricePercent);
}

/// <summary>只截取自发金融波动的合计净影响。真实供给和剧本直接作用另列，按原数保留。</summary>
public sealed class FinanceSafeguards
{
    private readonly decimal _spreadLimit;
    private readonly decimal _directLimit;

    public FinanceSafeguards(decimal spreadLimit, decimal directLimit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(spreadLimit);
        ArgumentOutOfRangeException.ThrowIfNegative(directLimit);
        _spreadLimit = spreadLimit;
        _directLimit = directLimit;
    }

    public EconomicImpact Combine(FinanceParticipation participation, ReadOnlySpan<EconomicImpact> market,
        EconomicImpact other = default)
    {
        ArgumentNullException.ThrowIfNull(participation);
        EconomicImpact net = default;
        foreach (var item in market)
            net += item;
        if (participation.Mode is null or FinanceMode.Managed)
            net = new(Math.Clamp(net.SpreadPoints, -_spreadLimit, _spreadLimit),
                      Math.Clamp(net.OutputPercent, -_directLimit, _directLimit),
                      Math.Clamp(net.PricePercent, -_directLimit, _directLimit));
        return other + net;
    }
}
