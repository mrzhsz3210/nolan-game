using System.Runtime.CompilerServices;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.WinterCalibration;

internal static class WinterTurnoverChecks
{
    private const int Elm = 4;
    private static readonly Basket Higher = Basket.Base with { Heating = 120, Services = 120 };

    public static void Run()
    {
        var model = new EconomicRun(OpeningTrial(), FinanceMode.Managed);
        var origin = model.Open();
        var regular = model.Next(origin);
        var city = regular.Cities[Elm];
        Check(city.Population.District.Name == "白榆");
        Check(regular.Cities.All(c => c.SalesRatioYtd == 1 && c.ReferenceSales == c.TaxableSales));
        Check(city.SourcesYtd == new Receipts(44916.67m, 20416.67m, 16333.33m));
        // 04–09 号行业按 50% 中间投入还原总价。10–13 和 15 号按 10%。
        decimal gross = 0;
        foreach (int i in new[] { 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 15 })
            gross += Settlement.Period(city.Potential[i - 1], 1) * (i <= 9 ? 1.5m : 1.1m);
        Check(city.ReferenceSales == Settlement.Post(gross));
        var higher = model.Next(Quote(origin, Higher));
        var priced = higher.Cities[Elm];
        Check(priced.TaxableSales == Settlement.Post(gross * 1.2m) && priced.SalesRatioYtd == 1.2m);
        Check(priced.Days == city.Days && priced.Real == city.Real && priced.Nominal > city.Nominal);
        Check(priced.SourcesYtd == city.SourcesYtd with { Commerce = 24500m });
        Check(priced.RevenueYear == 85750m && priced.Purse.Cash - city.Purse.Cash == 4083.33m);
        Check(priced.Levy == city.Levy && city.Levy.Due == 49000 && higher.TaxThisMonth == regular.TaxThisMonth);
        Check(higher.Cities[1].SourcesYtd == regular.Cities[1].SourcesYtd);

        var farm = model.Next(Quote(origin, Basket.Base with { Food = 120 })).Cities[Elm];
        var costs = model.Next(Quote(origin, Basket.Base, ProducerBasket.Base with { Fuel = 140 })).Cities[Elm];
        Check(farm.Nominal > city.Nominal && costs.Nominal < city.Nominal);
        Check(farm.SourcesYtd == city.SourcesYtd && costs.SourcesYtd == city.SourcesYtd);
        var lost = new EconomicRun(OpeningTrial(new Shock("order", Hazard.Orders, 1, 1, .5m, "白榆")), FinanceMode.Managed);
        var idle = lost.Next(origin).Cities[Elm];
        Check(idle.TaxableSales < city.TaxableSales && idle.SourcesYtd.Commerce < city.SourcesYtd.Commerce);
        Check(idle.SalesRatioYtd != 1 - idle.WorkLoss && idle.SourcesYtd.Land == city.SourcesYtd.Land);

        // 月末调价只进入下一期。为隔离价格路径，二月照常订足原量。
        var inflation = new EconomicRun(OpeningTrial(new Shock("price", Hazard.Inflation, 1, 1, .2m, "白榆")), FinanceMode.Managed);
        var jan = inflation.Next(origin);
        Check(jan.Cities[Elm].Prices.Heating == 120 && jan.Cities[Elm].SourcesYtd == city.SourcesYtd);
        var feb = inflation.Next(Quote(jan, jan.Cities[Elm].Prices)).Cities[Elm];
        Check(feb.SalesRatioYtd == 2.2m && feb.SourcesYtd.Commerce == 44916.67m);

        var once = higher;
        var all = higher;
        for (int month = 2; month <= 12; month++)
        {
            once = model.Next(Quote(once, Basket.Base));
            all = model.Next(Quote(all, Higher));
        }
        Check(once.Cities[Elm].RevenueYear == 984083.33m && once.Cities[Elm].SalesRatioYtd == 12.2m);
        Check(all.Cities[Elm].SourcesYtd == new Receipts(539000, 294000, 196000));
        Check(all.Cities[Elm].RevenueYear == 1029000 && all.Cities[Elm].Levy.Paid == 49000);
        var nextOnce = model.Next(Quote(once, Basket.Base)).Cities[Elm];
        var nextAll = model.Next(Quote(all, Basket.Base)).Cities[Elm];
        Check(nextOnce.Levy.Due == 49204.17m && nextAll.Levy.Due == 102900);
        Check(nextAll.SalesRatioYtd == 1 && nextAll.SourcesYtd == city.SourcesYtd && nextAll.RevenueYear == city.RevenueYear);
        var story = WinterMarket.TaxBook("old", false, false).Closing;
        Check(story.Cities[Elm] is { Revenue: 1000000, Applied: 100000 });
    }

    private static EconomyPeriod Quote(EconomyPeriod state, Basket prices, ProducerBasket? input = null)
    {
        var city = state.Cities[Elm];
        return state with { Cities = state.Cities.SetItem(Elm, city with
        {
            Prices = prices, InputPrices = input ?? city.InputPrices, OrderRatio = 1
        }) };
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition) throw new InvalidOperationException($"成交额税基核对失败 {expression}");
    }
}
