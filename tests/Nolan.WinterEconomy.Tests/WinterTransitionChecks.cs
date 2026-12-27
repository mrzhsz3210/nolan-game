using System.Runtime.CompilerServices;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Academy;
using static Nolan.Core.Winter.Economy.WinterMarket;

internal static class WinterTransitionChecks
{
    public static void Run()
    {
        const int start = -40 * DayMinutes;
        const int result = 10 * DayMinutes;
        const int delivery = 50 * DayMinutes;
        const int accepted = 51 * DayMinutes;
        try
        {
            TransitionWorks(start - 1);
            throw new InvalidOperationException("不能在合同生效前查询开工进度。");
        }
        catch (ArgumentOutOfRangeException) { }

        Check(At(start) is { Days: 0, Percent: 0, Paid: 4000, ResearchCost: 0, ResearchPercent: 0 });
        var before = At(-1);
        var handover = At(0);
        var minute = At(1);
        Check(before.ResearchHost == Patron.Emperor && handover.ResearchHost == Patron.Princess);
        Check(handover is { Days: 40, Percent: 40, Paid: 4000, Open: false, ResearchCost: 393.10m,
            ResearchPercent: 80, ResearchDone: false });
        Check(minute is { Paid: 4000, Open: false, ResearchCost: 393.11m, ResearchDone: false });
        Check(before.Percent < handover.Percent && handover.Percent < minute.Percent);
        Check(before.ResearchPercent < handover.ResearchPercent && handover.ResearchPercent < minute.ResearchPercent);
        Check(decimal.Round(minute.Percent, 4) == 40.0007m && decimal.Round(minute.ResearchPercent, 4) == 80.0014m);
        Check(minute.Summary != handover.Summary && minute.Summary.Contains("尚未通车"));

        Check(At(result - 1) is { Percent: < 50, ResearchDone: false, ResearchPercent: < 100 });
        Check(At(result) is { Percent: 50, ResearchDone: true, ResearchPercent: 100,
            ResearchCost: 496.55m, ResearchHost: Patron.Princess, Paid: 4000 });
        Check(decimal.Round(At(result + 1).Percent, 4) == 50.0009m);
        Check(At(result + DayMinutes).Percent == 51.25m);
        Check(At(delivery - 1) is { Percent: < 100, Paid: 4000, Open: false });
        Check(At(delivery) is { Percent: 100, Paid: 9000, Open: false });
        Check(At(accepted - 1) is { Paid: 9000, Open: false });
        Check(At(accepted) is { Paid: 11000, Open: true, ResearchCost: 496.55m });
        Check(At(int.MaxValue) is { Paid: 11000, Open: true, ResearchCost: 496.55m });
        Check(At(0) == handover && At(-1) == before && At(1) == minute);

        // 在交接前后任意点查看原合同，既不重复占用预算，也不提前套用新工法。
        for (int elapsed = start; elapsed < accepted + 2 * DayMinutes; elapsed += 1379)
        {
            var record = At(elapsed);
            decimal days = (elapsed - start) / (decimal)DayMinutes;
            decimal expected = Math.Min(100, days + .25m * Math.Max(0, days - 50));
            Check(record.Days == days && decimal.Round(record.Percent, 10) == decimal.Round(expected, 10));
            Check(record.Paid == (elapsed < delivery ? 4000 : elapsed < accepted ? 9000 : 11000));
            Check(record.Open == (elapsed >= accepted) && record.ResearchDone == (elapsed >= result));
            Check(record.ResearchHost == (elapsed < 0 ? Patron.Emperor : Patron.Princess));
            if (elapsed >= result) Check(record.ResearchCost == 496.55m);
        }
    }

    private static TransitionWorksView At(int elapsed)
    {
        var view = TransitionWorks(elapsed);
        Check(view.ElapsedMinutes == elapsed && view.Summary.Length is > 0 and <= 100);
        Check(view is { Approved: 11000, ResearchBudget: 600, Supplement: 0 });
        Check(view.Paid <= view.Approved && view.ResearchCost <= view.ResearchBudget);
        return view;
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition) throw new InvalidOperationException($"铁路与在研课题交接核对失败 {expression}");
    }
}
