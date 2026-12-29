using Nolan.Core.Finance;

namespace Nolan.Macro;

/// <summary>一笔先期批准的年度机动费，固定以万洛朗为单位。两条外部历史各有 28 种排法。</summary>
public sealed record Cabinet(Story Weather, Appropriation Budget, decimal September, decimal OctoberRelief,
    decimal NovemberRelief, decimal Unused, decimal OctoberDays, decimal OctoberUnmet, decimal Shortage,
    decimal DecemberDays, decimal MayDays, decimal RealThroughApril, decimal UnmetThroughApril,
    decimal NextFebruary, decimal LocalOctoberDays, decimal LocalDecemberFood, Award[] Awards)
{
    public static Cabinet Try(Story weather, Appropriation draft)
    {
        var plan = new Plan(weather,Policy.Wait,FinanceMode.Guided) { Draft = draft };
        var sim = new Empire(plan);
        // 十月为第 34 月，试销从十一月至次年四月底。
        var sep = sim.Through(sim.Open(),33);
        var oct = sim.Next(sep);
        var nov = sim.Next(oct);
        var dec = sim.Next(nov);
        var jan = sim.Next(dec);
        var feb = sim.Next(jan);
        var mar = sim.Next(feb);
        var apr = sim.Next(mar);
        var may = sim.Next(apr);
        var june = sim.Next(may);
        var awards = Enum.GetValues<Supplier>().Select(x=>Award.Follow(sim,june,x)).ToArray();
        State[] review = [oct,nov,dec,jan,feb,mar,apr];
        return new(weather,draft,sep.Prepared,oct.Optional-sep.Optional,nov.Optional-oct.Optional,
            Empire.Envelope-nov.Optional,oct.At("铎林").TempDays,oct.Gap,oct.UnservedTons,dec.At("铎林").TempDays,
            may.At("铎林").TempDays,review.Sum(x=>x.Real),review.Sum(x=>x.Gap),feb.Received,
            oct.At("白榆").Sectors[10].HoursRatio*24,dec.At("白榆").Prices.Food,awards);
    }

    public static Cabinet[] Compare() =>
        (from weather in new[]{Story.Autumn,Story.Growth} from freight in Enumerable.Range(0,7)
         from sales in Enumerable.Range(0,7-freight) select (weather,freight,sales))
        .AsParallel().AsOrdered().WithDegreeOfParallelism(4)
        .Select(x=>Try(x.weather,new(x.freight,x.sales))).ToArray();
}
