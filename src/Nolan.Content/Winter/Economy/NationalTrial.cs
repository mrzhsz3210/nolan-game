using System.Collections.Immutable;
using Nolan.Core.Winter.Economy;

namespace Nolan.Content.Winter.Economy;

/// <summary>同一份开局账供图形十年对照与独立试验使用。</summary>
public static class NationalTrial
{
    public static EconomyTrial Baseline(params ReadOnlySpan<Shock> shocks) => WinterCalibration.OpeningTrial(shocks);

    public static EconomyTrial SpringDelay(bool all) => Baseline() with
    {
        DelayFirstPayment = all ? WinterCalibration.Cities.Select(x => x.Name).ToImmutableHashSet() : ["维廷根"]
    };
}
