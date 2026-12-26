using Nolan.Core.Statuses;
using static Nolan.Core.Statuses.ModifierKind;

internal static partial class Program
{
    // 第 16 章试算。百分比输入为比例，限额来自调用方。
    private static void OrdinaryRatesAddBeforeLimits()
    {
        var result = ModifierCalculator.Calculate("work", 100m,
        [
            new("a", new("work", Rate, .15m)),
            new("b", new("work", Rate, .10m)),
            new("c", new("work", Rate, -.20m)),
            new("b", new("cost", Flat, 999m))
        ], maximum: 90m);
        Check(result.Stages.Single().Rate == .05m);
        Check(result.UnclampedValue == 105m && result.Value == 90m);
        Check(result.Contributions.Length == 3);
        Check(ModifierCalculator.Calculate("x", -1.2m, [], minimum: -.5m).Value == -.5m);
        Check(ModifierCalculator.Calculate("x", -1.2m, []).Value == -1.2m);
    }

    private static void FlatAndStagedFactors()
    {
        var result = ModifierCalculator.Calculate("units", 750m,
        [
            new("received", new("units", Factor, .8m, Stage: 2)),
            new("registered", new("units", Factor, .9m, Stage: 1)),
            new("capacity", new("units", Rate, .25m)),
            new("extension", new("units", Flat, 50m))
        ]);
        Check(result.Stages.Select(s => s.Output).SequenceEqual([1000m, 900m, 720m]));
        Check(result.Value == 720m);
        var staged = ModifierCalculator.Calculate("speed", 100m,
        [
            new("x", new("speed", Rate, .2m)),
            new("y", new("speed", Rate, -.5m, Stage: 1))
        ]);
        Check(staged.Value == 60m);
    }

    private static void ExplainContributionsInStableOrder()
    {
        ModifierContribution[] entries =
        [
            new("z", new("m", Rate, .2m)), new("a", new("m", Rate, -.1m)),
            new("z", new("m", Flat, 1m)), new("z", new("m", Flat, 1m))
        ];
        var result = ModifierCalculator.Calculate("m", 10m, entries);
        var reversed = ModifierCalculator.Calculate("m", 10m, entries.Reverse());
        Check(result.Value == 13.2m && result.BaseValue == 10m);
        Check(result.Contributions.SequenceEqual(reversed.Contributions));
        Check(result.Stages.SequenceEqual(reversed.Stages));
        entries[0] = default;
        Check(result.Contributions.Length == 4 && result.Contributions.All(x => x != default));
    }

    private static void RejectInvalidModifiersAndOverflow()
    {
        Reject<ArgumentException>(() => ModifierCalculator.Calculate(" ", 0, []));
        Reject<ArgumentException>(() => ModifierCalculator.Calculate("m", 0, [], minimum: 8, maximum: 7));
        Reject<ArgumentException>(() => ModifierCalculator.Calculate("m", 0, [new("", new("m", Flat, 1))]));
        foreach (var invalid in new Modifier[]
        {
            default, new("m", (ModifierKind)99, 1), new("m", Rate, 1, -1), new("m", Factor, -1)
        })
            Reject<ArgumentException>(() => ModifierCalculator.Calculate("m", 0, [new("a", invalid)]));
        Reject<OverflowException>(() => ModifierCalculator.Calculate("m", decimal.MaxValue,
            [new("a", new("m", Flat, 1m))], maximum: 1));
    }
}
