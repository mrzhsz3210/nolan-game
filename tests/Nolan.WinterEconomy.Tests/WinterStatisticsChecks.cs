using System.Runtime.CompilerServices;
using System.Text.Json;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.WinterCalibration;
using static Nolan.Core.Winter.Economy.WinterMarket;

public static class WinterStatisticsChecks
{
    public static void Run()
    {
        int first = Day(12), arrived = Day(12, 5), year = Day(12, 31) + 1;
        Check(first == 335 && arrived == 339 && year == 366);
        Check(!Statistics(1, 0).Available && Statistics(1, 0).Curve.Length == 0);
        var before = Statistics(11, first - 1);
        Check(!before.Available && before.Curve.Length == 10 && before.Transfer == 0);
        Check(before.Cities.Length == 20 && before.Cities.All(c => c.Real == null && !c.Reported));
        Check(!Statistics(0, year - 1).Available && !Statistics(12, year - 1).Available);

        var original = Statistics(11, first, delivered: false);
        string frozen = JsonSerializer.Serialize(original);
        Check(original is { Available: true, Reported: 18, Missing: 2, Population: 3735000,
            Corrected: false, Real: 1000000, Transfer: 100000, RevisedDay: null, Correction: 0 });
        Check(original.Cities[^2] is { Name: "魏桑德", Real: null, Nominal: null, Reported: false });
        Check(original.Cities[^1] is { Name: "叙德代希", Real: null, Nominal: null, Reported: false });
        Check(original.Curve.Length == 11 && original.Curve[^1].Real == original.Real);
        // 未送达时，换两城底表不会改变任何可见字段，包括城市行、较上月增长率和曲线。
        Check(JsonSerializer.Serialize(Statistics(11, arrived - 1, 260000, 154321)) == frozen);
        Check(JsonSerializer.Serialize(Statistics(11, arrived, 44400, 9530, delivered: false)) == frozen);
        Check(JsonSerializer.Serialize(Statistics(11, arrived, receivedDay: arrived + 1)) == frozen);
        var earlier = Statistics(11, arrived - 1, receivedDay: arrived - 1);
        Check(earlier.Corrected && earlier.RevisedDay == arrived - 1);

        var updated = Statistics(11, arrived);
        Check(updated is { Available: true, Corrected: true, Reported: 20, Missing: 0, Real: 1030000,
            Correction: 30000, Transfer: 100000, Population: 4040000 });
        Check(updated.RevisedDay == arrived && updated.Nominal > updated.Real);
        Check(updated.Cities[^2].Real == 18000 && updated.Cities[^1].Real == 12000);
        Check(original.Cities.Take(18).SequenceEqual(updated.Cities.Take(18)));
        Check(original.Curve.Take(10).SequenceEqual(updated.Curve.Take(10)));
        Check(original.RealGrowth == Growth(original.Real, Statistics(10, arrived).Cities.Take(18).Sum(c => c.Real!.Value)));
        Check(updated.RealGrowth == Growth(updated.Real, updated.Curve[9].Real));
        Check(updated.NominalGrowth == Growth(updated.Nominal, updated.Curve[9].Nominal));
        Check(original.RealGrowth != updated.RealGrowth);
        Check(updated.PerCapita == updated.Real / 4040000);
        Check(JsonSerializer.Serialize(original) == frozen && JsonSerializer.Serialize(Statistics(11, first)) == frozen);

        // 各月的流量按归属期累加，三业和二十城各自应与同一统计相符。无前期资料不报同比。
        var annual = Statistics(0, year);
        Check(annual is { Available: true, RealGrowth: null, NominalGrowth: null, Reported: 20,
            Transfer: 100000, Correction: 30000, Corrected: true });
        Check(annual.Curve.Length == 12 && annual.Curve.Count(p => p.Corrected) == 1);
        Check(annual.Curve[10] == updated.Curve[^1] && annual.Curve[11].Transfer == 0);
        Check(annual.Curve.Sum(p => p.Transfer) == annual.Transfer && annual.Curve.Sum(p => p.Real) == annual.Real);
        Check(annual.Curve.Sum(p => p.Nominal) == annual.Nominal);
        Check(annual.Curve[0].RealGrowth == null && annual.Curve[0].NominalGrowth == null);
        Check(annual.Curve[1].RealGrowth == 0 && annual.Curve[1].NominalGrowth > 0);
        Check(annual.Curve[9].Agriculture > annual.Curve[10].Agriculture);
        Balance(annual);
        for (int m = 1; m <= 12; m++)
        {
            var view = Statistics(m, year);
            var point = annual.Curve[m - 1];
            Check(view.Available && point.Month == m && point.Real == view.Real && point.Nominal == view.Nominal);
            Check(point.Transfer == view.Transfer && point.PerCapita == view.PerCapita);
            Balance(view);
        }

        var partial = Statistics(0, year, receivedDay: year + 1);
        Check(!partial.Corrected && partial.Reported == 18);
        Check(partial.Cities[^1] is { Reported: false, SubmittedMonths: 11, Real: > 0 });
        Check(annual.Real - partial.Real == updated.Correction && annual.Transfer == partial.Transfer);
        Check(partial.Curve[11].RealGrowth == Growth(Statistics(12, year).Cities.Take(18).Sum(c => c.Real!.Value),
            original.Real));
        Balance(partial);

        // 改两地金额可改变十一月实绩、全年流量和十二月的比较基数，不会改十二月产出。
        foreach (decimal one in new decimal[] { 0, .01m, 8500.45m, 18000, 59000 })
        foreach (decimal two in new decimal[] { 0, .01m, 113.46m, 12000, 24000 })
        {
            var report = Statistics(0, year, one, two);
            var nov = report.Curve[10];
            var dec = report.Curve[11];
            Check(nov.Real == original.Real + one + two && nov.Reported == 20 && nov.Corrected);
            Check(nov.Correction == one + two && report.Correction == one + two);
            Check(report.Real == partial.Real + one + two && report.Transfer == annual.Transfer);
            Check(dec.Real == annual.Curve[11].Real && dec.Nominal == annual.Curve[11].Nominal);
            Check(dec.RealGrowth == Growth(dec.Real, nov.Real));
            Balance(report);
        }
        var zero = Statistics(11, year, 0, 0);
        Check(zero.Cities[^1] is { Reported: true, Real: 0 } && zero.Corrected && zero.Missing == 0);

        // 界面取得独立数组，修改一次查询的返回内容不会污染已封卷报告或其他世界。
        updated.Cities[0] = updated.Cities[1];
        updated.Curve[0] = updated.Curve[1];
        var repeat = Statistics(11, arrived);
        Check(repeat.Cities[0].Name == "洛维恩" && repeat.Curve[0].Month == 1);
        Reject(() => Statistics(13, year));
        Reject(() => Statistics(-1, year));
        Reject(() => Statistics(11, -1));
        Reject(() => Statistics(11, year, lateOne: -1));
        Reject(() => Statistics(11, year, lateTwo: .001m));
        Reject(() => Statistics(11, year, receivedDay: first - 1));
    }

    private static void Balance(StatisticsView view)
    {
        Check(view.Real == view.Agriculture + view.Industry + view.Services);
        Check(view.Real == view.Cities.Sum(c => c.Real) && view.Nominal == view.Cities.Sum(c => c.Nominal));
        Check(view.Reported == view.Cities.Count(c => c.Reported) && view.Reported + view.Missing == Cities.Length);
        var covered = view.Cities.Where(c => c.Reported).ToArray();
        Check(covered.Sum(c => c.Population) == view.Population);
        Check(covered.Sum(c => c.Real) / view.Population == view.PerCapita);
    }

    private static decimal Growth(decimal current, decimal previous) =>
        decimal.Round((current / previous - 1) * 100, 2, MidpointRounding.ToEven);

    private static void Reject(Action invalid)
    {
        try { invalid(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Invalid statistical input accepted.");
    }

    private static void Check(bool pass, [CallerArgumentExpression(nameof(pass))] string? expression = null)
    {
        if (!pass) throw new InvalidOperationException($"Statistical trial failed: {expression}");
    }
}
