using System.Collections.Immutable;
using Nolan.Core.Winter.Economy;

namespace Nolan.Core.Winter.Politics;

/// <summary>已核实的实际领赈户数、百户工钱在赊购前仍不足的户数。未知值留空。</summary>
public sealed record ElmSupportInput(int? Delivered = null, int? ShortHomes = null);

public sealed record SupportGroup(string Name, int Population, decimal Percent);

/// <summary>按常住人口汇总的施政评价试算。百分数范围 0 至 100，组人数含受供养人口。</summary>
public sealed record MunicipalSupport(int Population, decimal Percent, decimal NationalPercent,
    ImmutableArray<SupportGroup> Groups, string Note);

internal static class ResidentSurvey
{
    // 试排。组别按家庭主要生计划分，偏移量在本城按人数归中，保留旧样本开局总值。
    // 两项系数表示对冬赈和工场结果的反应，相互独立，都不改变就业、地方忠诚或居民思想。
    private sealed record Response(Livelihood Kind, string Name, int Offset, decimal Relief, decimal Work);
    private static readonly ImmutableArray<Response> Responses =
    [
        new(Livelihood.Smallholder,      "家庭经营农户",         0, .5m, 0),
        new(Livelihood.Farmhand,         "受雇农林牧劳动者",    -2, 2,   0),
        new(Livelihood.IndustrialWorker, "产业与运输工人",      -4, 2,   2),
        new(Livelihood.Clerk,            "商业与生活服务雇员",  -1, 1,   .5m),
        new(Livelihood.Artisan,          "自营手工业者与小商户", 0, .5m, 1),
        new(Livelihood.Professional,     "文职与专业人员",       1, .5m, 0),
        new(Livelihood.CivilServant,     "行政公职人员",         2, 0,   0),
        new(Livelihood.Soldier,          "军人",                 2, 0,   0),
        new(Livelihood.Employer,         "工商业经营者与雇主",   1, 0,   .5m),
        new(Livelihood.Rentier,          "财产收入者",           1, 0,   0)
    ];

    private static readonly ImmutableDictionary<string, MunicipalSupport> Opening = Open();

    private static ImmutableDictionary<string, MunicipalSupport> Open()
    {
        var districts = WinterCalibration.Cities.ToDictionary(c => c.Name);
        var cities = PoliticalAtlas.Cities.ToDictionary(c => c.Opinion.City, city =>
        {
            var table = PopulationTable.Open(districts[city.Opinion.City]);
            // 原生计表只列就业者，另按本城结构分入求职居民和受供养等人口，不向就业表写回。
            decimal[] jobs = [.. Responses.Select(r => (decimal)table.Livelihoods[(int)r.Kind - 1])];
            var others = Settlement.People(table.Outside + table.Seeking, jobs);
            int[] residents = [.. jobs.Select((n, i) => (int)n + others[i])];
            decimal center = Responses.Select((r, i) => r.Offset * residents[i]).Sum() / (decimal)table.Residents;
            var groups = Responses.Select((r, i) => new SupportGroup(r.Name, residents[i],
                decimal.Round(city.Support + r.Offset - center, 6))).ToImmutableArray();
            return Count(groups, "试算按家庭主要生计分组，沿用期初资料。");
        });
        return Nationwide(cities);
    }

    private static MunicipalSupport Count(ImmutableArray<SupportGroup> groups, string note)
    {
        int population = groups.Sum(g => g.Population);
        decimal support = groups.Sum(g => g.Percent * g.Population) / population;
        return new(population, decimal.Round(support, 6), 0, groups, note);
    }

    private static ImmutableDictionary<string, MunicipalSupport> Nationwide(Dictionary<string, MunicipalSupport> cities)
    {
        decimal overall = cities.Values.Sum(c => c.Percent * c.Population) / cities.Values.Sum(c => c.Population);
        return cities.ToImmutableDictionary(pair => pair.Key, pair => pair.Value with { NationalPercent = overall });
    }

    internal static ImmutableDictionary<string, MunicipalSupport> Read(int day, ElmSupportInput? input)
    {
        if (input == null) return Opening;
        if (input.Delivered is < 800 or > 1000 || input.ShortHomes is < 0 or > WinterCalibration.SampleSize)
            throw new ArgumentOutOfRangeException(nameof(input));

        // 送达与复核由外层裁定。12 月 25 日方可下补正令，首批补发最早计入次日。
        int? count = day >= WinterCalibration.Day(12) ? input.Delivered : null;
        if (count > 800 && day < WinterCalibration.Day(12, 26)) count = null;
        int? shortHomes = day >= WinterCalibration.Day(10, 17) ? input.ShortHomes : null;
        if (count == null && shortHomes == null) return Opening;

        decimal relief = (count - 900) / 100m ?? 0m;
        decimal wages = (10 - shortHomes) / 10m ?? 0m;
        var elm = Opening["白榆"];
        var groups = elm.Groups.Select((g, i) => g with
        {
            Percent = Math.Clamp(g.Percent + relief * Responses[i].Relief + wages * Responses[i].Work, 0, 100)
        }).ToImmutableArray();
        var sources = new List<string>();
        if (count.HasValue) sources.Add($"冬赈实领 {count} 户");
        if (shortHomes.HasValue) sources.Add($"工场百户中赊购前工钱不足 {shortHomes} 户");
        var cities = Opening.ToDictionary();
        cities["白榆"] = Count(groups, "按家庭主要生计试算，已计入" + string.Join("、", sources) + "。");
        return Nationwide(cities);
    }
}
