using System.Collections.Immutable;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Macro;

public sealed record FoodBalance(string Name, decimal Uses, decimal Crop, decimal Local,
    decimal ImportedFromCities, decimal ExportedToCities, decimal Buffer, decimal Unmet, decimal YieldLoss)
{
    public decimal Unused => Crop - Local - ExportedToCities;
    public decimal Share => Unmet / Uses;
}

internal static class Grain
{
    // 十月核算收获至下次收获间的可供份额。数量以吨计，月月引用覆盖率，不反复支取。
    public static ImmutableArray<FoodBalance> Close(State old, Plan plan, Pulse pulse, EconomyTrial basis)
    {
        if (pulse.Time % 12 != 10) return old.Harvest;
        var towns = old.Cities;
        var need = Split(basis.FoodUses, towns.Select(c => (decimal)c.Residents).ToArray());
        var normal = Split(basis.Harvest, towns.Select(c => c.Seed.Potential[0]).ToArray());
        var crop = Split(basis.Harvest * (1 - pulse.CropLoss), towns.Select(c => c.Seed.Potential[0]).ToArray());
        bool isolated = plan.Story == Story.Elm && pulse.Time == plan.Start;
        decimal[] canReceive = new decimal[20], surplus = new decimal[20];
        var ledger = new FoodBalance[20];
        for (int i = 0; i < towns.Length; i++)
        {
            bool elm = isolated && towns[i].Name == "白榆";
            var loss = elm ? .40m * plan.Severity : pulse.CropLoss;
            decimal harvest = elm ? Post(normal[i] * (1 - loss)) : crop[i];
            decimal local = Math.Min(need[i], harvest);
            surplus[i] = harvest - local;
            decimal access = elm ? (.30m + .55m * pulse.Supply) : 1;
            canReceive[i] = Post((need[i] - local) * access);
            ledger[i] = new(towns[i].Name, need[i], harvest, local, 0, 0, 0, need[i] - local, loss);
        }
        // 先兑现已付费的陈粮调用权，再按同一批需调量分出各城真正收到的份额。
        decimal released = pulse.Supply > 0 && pulse.CropLoss > 0
            ? Math.Min(Math.Min(old.FreeGrain, Post(24000 * pulse.Supply)), Math.Max(0, canReceive.Sum() - surplus.Sum())) : 0;
        var stored = Split(released, canReceive);
        for (int i = 0; i < towns.Length; i++) canReceive[i] -= stored[i];
        decimal transferred = Math.Min(canReceive.Sum(), surplus.Sum());
        var imports = Split(transferred, canReceive);
        var exports = Split(transferred, surplus);
        for (int i = 0; i < towns.Length; i++)
        {
            var c = ledger[i];
            ledger[i] = c with { ImportedFromCities = imports[i], ExportedToCities = exports[i],
                Buffer = stored[i], Unmet = c.Unmet - imports[i] - stored[i] };
        }
        return [.. ledger];
    }
}
