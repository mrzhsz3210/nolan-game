using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.Settlement;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

/// <summary>缺报当月各金额留空。年内部分月份缺报时只合计收到的月份，另列完整性。</summary>
public sealed record StatCity(string Name, int Population, decimal? Agriculture, decimal? Industry,
    decimal? Services, decimal? Nominal, int SubmittedMonths, int Months)
{
    public decimal? Real => Agriculture + Industry + Services;
    public bool Reported => SubmittedMonths == Months;
}

/// <summary>实际值以 1027 年均价计。人均只取齐报城市，月环比只取两期均有材料的城市。</summary>
public record StatPoint(int Month, int Reported, int Population, decimal Real, decimal Nominal, decimal PerCapita,
    decimal Agriculture, decimal Industry, decimal Services, decimal Transfer, decimal? RealGrowth,
    decimal? NominalGrowth, decimal Correction, int? RevisedDay)
{
    public int Missing => WinterCalibration.Cities.Length - Reported;
    public bool Corrected => RevisedDay.HasValue;
}

public sealed record StatisticsView : StatPoint
{
    public bool Available { get; }
    public string Note { get; }
    public StatCity[] Cities { get; }
    public StatPoint[] Curve { get; }

    internal StatisticsView(StatPoint point, bool available, string note, StatCity[] cities, StatPoint[] curve)
        : base(point) => (Available, Note, Cities, Curve) = (available, note, cities, curve);
}

public static partial class WinterMarket
{
    /// <summary>
    /// 第 06 章二十七的独立统计演练。month 为 1 到 12，0 取年报。asOfDay 按 1028 元旦起计，
    /// 月初起可查询刚结清的上月。两地十一月的实报到件后仅回填原期。delivered 仅控制补报签收。
    /// 本查询不碰账本、不生成通知。冻结原报传下月首日和 delivered:false。
    /// </summary>
    public static StatisticsView Statistics(int month, int asOfDay, decimal lateOne = 18000m,
        decimal lateTwo = 12000m, bool delivered = true, int? receivedDay = null)
    {
        if (month is < 0 or > 12) throw new ArgumentOutOfRangeException(nameof(month));
        ArgumentOutOfRangeException.ThrowIfNegative(asOfDay);
        Amounts(lateOne, lateTwo);
        int receipt = receivedDay ?? Day(12, 5);
        ArgumentOutOfRangeException.ThrowIfLessThan(receipt, Day(12), nameof(receivedDay));
        int completed = asOfDay >= Epoch.AddYears(1).DayNumber - Epoch.DayNumber ? 12 : Epoch.AddDays(asOfDay).Month - 1;
        bool arrived = delivered && asOfDay >= receipt;
        var curve = new StatPoint[completed];
        StatCity[]? previous = null;
        StatCity[]? selected = null;
        bool annual = month == 0 && completed == 12;
        StatCity[]? year = annual ? Survey.Blank(12) : null;
        for (int m = 1; m <= completed; m++)
        {
            var rows = Survey.Months[m - 1];
            if (m == 11 && arrived)
            {
                rows = [.. rows];
                rows[^2] = Survey.Filed(rows.Length - 2, lateOne);
                rows[^1] = Survey.Filed(rows.Length - 1, lateTwo);
            }
            curve[m - 1] = Survey.Summarize(m, rows, previous, m == 11 && arrived ? receipt : null,
                m == 11 ? Survey.PaidTransfer : 0);
            if (m == month) selected = rows;
            if (year != null)
                for (int i = 0; i < year.Length; i++)
                    if (rows[i].Reported)
                        year[i] = Survey.Add(year[i], rows[i]);
            previous = rows;
        }
        if (year != null) selected = year;
        if (selected == null)
        {
            var empty = new StatPoint(month, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, null, 0, null);
            return new(empty, false, "本期尚未结清。", Survey.Blank(month == 0 ? 12 : 1), curve);
        }
        var point = year == null ? curve[month - 1] :
            Survey.Summarize(0, year, null, arrived ? receipt : null, curve.Sum(x => x.Transfer))
                with { Correction = curve.Sum(x => x.Correction) };
        string scope = point.Missing > 0
            ? $"{point.Reported} 城齐报，{string.Join("、", selected.Where(c => !c.Reported).Select(c => c.Name))}缺报，只合计已报部分。"
            : point.Corrected ? "二十城齐报，已将补报归入十一月。" : "二十城齐报。";
        string comparison = month == 0 ? "缺少上年全年资料，同比待核。" :
            month == 1 ? "缺少上月资料。" : "环比取两月同报城市。";
        return new(point, true, scope + "实际按 1027 年均价，名义按当期价。" + comparison, [.. selected], curve);
    }

    private static class Survey
    {
        // 本演练与首年总账分列。以十八城十一月的基期产出和中间投入校准样本规模。
        // 基础行业及城际权重来自第 27 章，种植业另按农时记入。两地补报金额可独立改动。
        private const decimal BenchmarkOutput = 1250000m, BenchmarkInputs = 250000m;
        private static readonly EconomyPeriod Opening = new EconomicRun(OpeningTrial(), FinanceMode.Managed).Open();
        internal static readonly StatCity[][] Months = Build();

        // 已结的同一笔中央拨款。只读其实际支付额，迟报不会触发新支付。
        internal static readonly decimal PaidTransfer = OpeningTrial().Authorized.Record(BudgetItem.Relief, 100000).Spent;

        internal static StatCity[] Blank(int months) => [.. Cities.Select(c =>
            new StatCity(c.Name, c.Population, null, null, null, null, 0, months))];

        private static StatCity[][] Build()
        {
            var districts = Opening.Cities;
            var weights = districts.SelectMany(city => new decimal[]
            {
                city.Potential[1] + city.Potential[2],
                city.Potential.Skip(3).Take(6).Sum(),
                city.Potential.Skip(9).Sum()
            }).ToArray();
            int timely = (districts.Length - 2) * 3;
            decimal total = Prices.RealValueAdded(BenchmarkOutput, BenchmarkInputs, 100, 100);
            decimal scale = total / weights.Take(timely).Sum();
            var normal = Split(total, weights.AsSpan(0, timely));
            var result = new StatCity[12][];
            var crop = new CropYear(1);
            for (int m = 1; m <= 12; m++)
            {
                var next = crop.CloseNext();
                var month = result[m - 1] = Blank(1);
                for (int i = 0; i < month.Length; i++)
                {
                    int offset = 3 * i;
                    if (m == 11 && offset >= timely) continue;
                    var annualCrop = districts[i].Potential[0] * scale * 12;
                    decimal farming = Post(annualCrop * next.Booked) - Post(annualCrop * crop.Booked);
                    decimal Sector(int k) => offset < timely ? normal[offset + k] : Post(weights[offset + k] * scale);
                    month[i] = Measure(i, m, farming + Sector(0), Sector(1), Sector(2));
                }
                crop = next;
            }
            return result;
        }

        internal static StatCity Filed(int index, decimal value)
        {
            var weights = Opening.Cities[index].Potential;
            var split = Split(value, weights[1] + weights[2], weights.Skip(3).Take(6).Sum(), weights.Skip(9).Sum());
            return Measure(index, 11, split[0], split[1], split[2]);
        }

        private static StatCity Measure(int index, int month, decimal farming, decimal industrial, decimal services)
        {
            // 试算用两列独立价格。产出和中间投入分开折回基期，再求增加值。
            decimal outputPrice = 100 + month * .2m, inputPrice = 100 + month * .1m;
            decimal nominal = 0;
            decimal Value(decimal volume, decimal inputShare)
            {
                decimal inputs = volume * inputShare;
                decimal sales = (volume + inputs) * outputPrice / 100;
                decimal cost = inputs * inputPrice / 100;
                nominal += Post(sales - cost);
                return Post(Prices.RealValueAdded(sales, cost, outputPrice, inputPrice));
            }
            var city = Cities[index];
            decimal agriculture = Value(farming, .25m);
            decimal industry = Value(industrial, .50m);
            decimal service = Value(services, .10m);
            return new(city.Name, city.Population, agriculture, industry, service, nominal, 1, 1);
        }

        internal static StatCity Add(StatCity year, StatCity month) => year with
        {
            Agriculture = (year.Agriculture ?? 0) + month.Agriculture,
            Industry = (year.Industry ?? 0) + month.Industry,
            Services = (year.Services ?? 0) + month.Services,
            Nominal = (year.Nominal ?? 0) + month.Nominal,
            SubmittedMonths = year.SubmittedMonths + 1
        };

        internal static StatPoint Summarize(int month, StatCity[] rows, StatCity[]? previous,
            int? revisedDay, decimal transfer)
        {
            int population = 0, count = 0;
            decimal farm = 0, industry = 0, services = 0, nominal = 0, complete = 0;
            decimal priorReal = 0, priorNominal = 0, comparableReal = 0, comparableNominal = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row.SubmittedMonths == 0) continue;
                farm += row.Agriculture!.Value;
                industry += row.Industry!.Value;
                services += row.Services!.Value;
                nominal += row.Nominal!.Value;
                if (!row.Reported) continue;
                count++;
                population += row.Population;
                complete += row.Real!.Value;
                if (previous == null || !previous[i].Reported) continue;
                priorReal += previous[i].Real!.Value;
                priorNominal += previous[i].Nominal!.Value;
                comparableReal += row.Real.Value;
                comparableNominal += row.Nominal.Value;
            }
            decimal? Growth(decimal now, decimal before) => before > 0 ? Post((now / before - 1) * 100) : null;
            decimal correction = revisedDay.HasValue && month == 11
                ? rows[^2].Real!.Value + rows[^1].Real!.Value : 0;
            return new(month, count, population, farm + industry + services, nominal,
                complete / population, farm, industry, services, transfer,
                Growth(comparableReal, priorReal), Growth(comparableNominal, priorNominal), correction, revisedDay);
        }
    }
}
