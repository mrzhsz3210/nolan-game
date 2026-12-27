using System.Runtime.CompilerServices;
using System.Text.Json;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.WinterCalibration;

internal static class WinterCycleChecks
{
    public static void Run()
    {
        IndependentLosses();
        ReopenAndRecover();
        MixedShock();
    }

    private static EconomyPeriod Through(int month, params Shock[] shocks)
    {
        var run = new EconomicRun(OpeningTrial(shocks), FinanceMode.Manual);
        return run.AdvanceThrough(run.Open(), month);
    }

    private static void IndependentLosses()
    {
        var crop = new Shock("crop", Hazard.Harvest, 4, 1, .20m);
        var order = new Shock("factory", Hazard.Orders, 9, 1, 1m, "铎林");
        var sept = Through(9, order, crop);
        Check(sept.Shortage == 0 && sept.Cities[1].WorkLoss >= .10m && sept.Risk.Phase == EmergencyPhase.Local);
        var oct = Through(10, order, crop);
        Check(oct.Shortage >= .15m && oct.Cities.Max(c => c.WorkLoss) < .10m);
        Check(oct.Risk.Phase == EmergencyPhase.Local);
        Check(oct.FoodRisk is { LocalMonths: 1, NationalMonths: 1 } && oct.Cities[1].WorkRisk.LocalMonths == 0);
        Check(Through(11, order, crop).Risk.Phase == EmergencyPhase.National);

        var second = order with { Id = "second", FirstMonth = 10 };
        Check(Through(10, order, second).Risk.Phase == EmergencyPhase.Coordination);
        var other = second with { District = "维廷根" };
        var switched = Through(10, order, other);
        Check(switched.Cities[2].WorkLoss >= .10m && switched.Cities[1].WorkLoss < .10m);
        Check(switched.Risk.Phase == EmergencyPhase.Local);
        Check(switched.Cities[2].WorkRisk.LocalMonths == 1 && switched.Cities[1].WorkRisk.LocalMonths == 0);
        Check(Through(11, order, second with { FirstMonth = 11 }).Risk.Phase == EmergencyPhase.Local);

        var bank = new Shock("bank", Hazard.Banks, 9, 1, .18m);
        Check(Through(10, bank, crop).Risk.Phase == EmergencyPhase.Local);
        Check(Through(11, bank, crop).Risk.Phase == EmergencyPhase.National);
        Check(Through(10, bank with { Duration = 2 }).Risk.Phase == EmergencyPhase.National);
        var delay = new Shock("delayed", Hazard.Coal, 9, 2, .01m);
        Check(Through(10, delay).Risk is { Phase: EmergencyPhase.Local, LocalMonths: 0, NationalMonths: 0 });
        Check(Through(10, delay with { Alternative = 1 }).Risk.Phase == EmergencyPhase.Clear);
    }

    private static void ReopenAndRecover()
    {
        var order = new Shock("cross-year", Hazard.Orders, 12, 2, 1, "铎林");
        var other = new Shock("later", Hazard.Orders, 15, 1, 1, "维廷根");
        var run = new EconomicRun(OpeningTrial(order, other), FinanceMode.Manual);
        var dec = run.AdvanceThrough(run.Open(), 12);
        var restored = JsonSerializer.Deserialize<EconomyPeriod>(JsonSerializer.Serialize(dec))!;
        var jan = run.Next(restored);
        Check(dec.Risk.Phase == EmergencyPhase.Local && jan.Risk.Phase == EmergencyPhase.Coordination);
        Check(JsonSerializer.Serialize(jan) == JsonSerializer.Serialize(run.Next(dec)));
        var feb = run.Next(jan);
        var mar = run.Next(feb);
        Check(feb.Risk.Phase == EmergencyPhase.Coordination);
        Check(mar.Risk.Phase == EmergencyPhase.Local);
        Check(mar.Cities[1].WorkRisk.Phase == EmergencyPhase.Recovering && mar.Cities[2].WorkRisk.Phase == EmergencyPhase.Local);
        Check(Through(15, order).Risk.Phase == EmergencyPhase.Recovering);
        Check(Through(16, order).Risk.Phase == EmergencyPhase.Clear);
    }

    private static void MixedShock()
    {
        foreach (var (mode, id) in new[] { (FinanceMode.Managed, "auto"), (FinanceMode.Guided, "assisted"),
                     (FinanceMode.Manual, "full") })
        {
            Shock[] common = [new("coal", Hazard.Coal, 34, 3, .6m), new("run", Hazard.Banks, 34, 3, .16m)];
            var onTime = new EconomicRun(OpeningTrial(common), mode);
            var delayed = new EconomicRun(OpeningTrial([.. common,
                new("a", Hazard.Payments, 35, 2, 1, "维廷根"), new("b", Hazard.Payments, 35, 2, 1, "提登明德"),
                new("c", Hazard.Payments, 35, 2, 1, "铎林")]), mode);
            var first = onTime.Open();
            var second = delayed.Open();
            for (int m = 1; m <= 36; m++)
            {
                first = onTime.Next(first);
                second = delayed.Next(second);
                Check(first.Real == second.Real);
                if (m == 35) Check(first.TaxThisMonth - second.TaxThisMonth == 1154000);
            }
            Check(second.Treasury.Principal - first.Treasury.Principal == 254000);
            Check(delayed.Next(second).TaxThisMonth - onTime.Next(first).TaxThisMonth == 1154000);
            var summary = WinterMarket.Decade(id, "mixed");
            Check(summary.Years[2].News.Contains("缺煤") && summary.Years[2].News.Contains("挤兑"));
            Check(summary.Note.Contains("迟缴") && summary.Years[3].News.Contains("115.4"));
        }
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition) throw new InvalidOperationException($"跨月损失与结算核对失败 {expression}");
    }
}
