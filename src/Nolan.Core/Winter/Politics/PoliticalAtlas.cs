using System.Collections.Immutable;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

namespace Nolan.Core.Winter.Politics;

public sealed record PoliticalShare(string Name, decimal Percent);
public sealed record CityPoliticalView(string Name, string District, int Seats, int? Loyalty,
    PoliticalShare[] Currents, PoliticalShare[] Council, int? Contacts, int? Copies, string Risk, string Note,
    PoliticalShare[] After, string Election)
{
    public MunicipalSupport? Support { get; init; }
}

/// <summary>合成市情。思潮、地方合作、政府支持、经济与地方议席互不替代。每城只记录全市大类。</summary>
internal static class PoliticalAtlas
{
    internal sealed record City(CityOpinion Opinion, Council Council, District District, int Loyalty,
        int Drift, decimal Support, decimal Growth);
    internal sealed record Ticket(string Id, string Name, PublicCurrent Belief, decimal Alignment);
    internal static readonly ImmutableArray<Ticket> Tickets =
    [
        new(Reform, "议政党", PublicCurrent.Parliament, -.4m),
        new("liberal", "自由党", PublicCurrent.Liberal, -.1m),
        new("local", "地方自治党", PublicCurrent.Municipal, -.3m),
        new(Crown, "御前派", PublicCurrent.Monarchy, 1m),
        new(Labor, "社会改良党", PublicCurrent.Reform, -.6m),
        new(Rural, "农民利益党", PublicCurrent.Cooperative, .1m),
        new("cooperative", "合作派", PublicCurrent.Cooperative, -.1m),
        new("builder", "国家建设党", PublicCurrent.State, .6m)
    ];

    private static readonly ImmutableArray<(PublicCurrent Current, string Label)> Beliefs =
    [
        (PublicCurrent.Monarchy, "君主与保守主义"), (PublicCurrent.Liberal, "自由主义"),
        (PublicCurrent.Parliament, "议会主义"), (PublicCurrent.Democratic, "民主主义"),
        (PublicCurrent.Municipal, "诸城自治主义"), (PublicCurrent.State, "国家主义"),
        (PublicCurrent.Reform, "社会改良主义"), (PublicCurrent.Socialist, "社会主义"),
        (PublicCurrent.Cooperative, "合作主义"), (PublicCurrent.Unaligned, "无明确政治倾向")
    ];

    // 依八区名单排列。基础忠诚、月变动方向、居民支持、增长百分点、九类思想、前七组地方票向。
    // 未表态人口和最后一组地方议席分别以各表的剩余比例计入。
    internal static readonly ImmutableArray<City> Cities =
    [
        Place("洛维恩", 78, 1, 64, 3, [26, 17, 16, 3, 5, 12, 8, 3, 2], [25, 14, 12, 29, 6, 3, 2]),
        Place("铎林", 52, -1, 44, -2, [12, 10, 13, 6, 9, 14, 15, 10, 3], [22, 9, 10, 15, 21, 4, 4]),
        Place("维廷根", 58, 0, 56, 2, [15, 16, 14, 5, 8, 12, 12, 8, 3], [26, 15, 11, 13, 15, 3, 4]),
        Place("提登明德", 66, 0, 59, 4, [15, 23, 13, 4, 12, 10, 8, 4, 4], [21, 21, 15, 18, 9, 5, 3]),
        Place("白榆", 61, 0, 51, 1, [20, 16, 12, 3, 26, 5, 12, 2, 2], [48, 6, 12, 11, 13, 1, 5]),
        Place("施泰因布吕克", 57, -1, 48, -1, [18, 13, 12, 5, 17, 8, 10, 5, 6], [36, 7, 19, 14, 12, 1, 6]),
        Place("科恩费尔德", 63, 0, 57, 3, [19, 10, 13, 4, 20, 6, 8, 4, 11], [44, 5, 13, 14, 10, 1, 9]),
        Place("魏登哈芬", 61, 1, 55, 2, [20, 14, 11, 4, 17, 6, 9, 3, 9], [39, 7, 16, 15, 11, 1, 6]),
        Place("基弗瑙", 68, 0, 55, 1, [26, 7, 9, 3, 20, 7, 8, 4, 9], [22, 7, 20, 22, 8, 9, 5]),
        Place("希尔施富特", 52, 1, 56, 2, [21, 15, 13, 3, 16, 8, 8, 3, 7], [26, 12, 18, 17, 9, 7, 4]),
        Place("米伦施泰因", 60, 1, 59, 3, [17, 17, 14, 4, 17, 7, 10, 4, 5], [27, 14, 19, 12, 12, 7, 4]),
        Place("施瓦茨坦", 64, -1, 48, -2, [22, 10, 9, 5, 17, 12, 11, 5, 4], [21, 8, 21, 21, 11, 5, 6]),
        Place("弗罗斯特托尔", 76, 0, 62, 2, [27, 10, 8, 3, 12, 17, 8, 3, 5], [19, 8, 14, 30, 11, 7, 4]),
        Place("罗滕瓦尔", 84, 1, 66, 1, [31, 8, 7, 2, 10, 22, 7, 3, 3], [17, 8, 11, 33, 8, 7, 3]),
        Place("艾森格拉特", 62, -1, 45, -3, [21, 10, 9, 6, 9, 16, 12, 8, 2], [25, 7, 10, 17, 19, 5, 3]),
        Place("朗根塔尔", 70, 0, 58, 3, [24, 9, 8, 4, 15, 9, 8, 3, 13], [20, 9, 18, 23, 9, 11, 6]),
        Place("席尔夫布赫特", 60, 1, 54, 4, [16, 19, 11, 5, 13, 11, 11, 5, 3], [24, 13, 15, 13, 14, 5, 5]),
        Place("萨尔茨里特", 55, 0, 49, -1, [19, 11, 11, 4, 17, 11, 10, 6, 4], [25, 11, 19, 13, 13, 5, 6]),
        Place("魏桑德", 62, 0, 53, 2, [21, 13, 9, 3, 18, 7, 8, 3, 11], [23, 13, 15, 18, 10, 10, 7]),
        Place("叙德代希", 59, 1, 55, 1, [22, 9, 11, 3, 20, 8, 8, 3, 10], [22, 8, 21, 16, 9, 12, 6])
    ];

    private static City Place(string name, int loyalty, int drift, int support, int growth,
        int[] currents, int[] offices)
    {
        if (currents.Length != Beliefs.Length - 1 || offices.Length != Tickets.Length - 1 ||
            loyalty is < 0 or > 100 || drift is < -1 or > 1 || support is < 0 or > 100)
            throw new InvalidOperationException("Invalid municipal trial inputs.");
        var opinion = Beliefs.Select((b, index) => (b.Current,
            Value: index == currents.Length ? 100 - currents.Sum() : currents[index]));
        var seats = Tickets.Select((p, index) => (p.Id,
            Value: index == offices.Length ? 100 - offices.Sum() : offices[index]));
        return new(new(name, opinion.ToDictionary(b => b.Current, b => (decimal)b.Value)),
            new(seats.ToDictionary(s => s.Id, s => (decimal)s.Value)), Districts.Single(d => d.Cities.Contains(name)),
            loyalty, drift, support, growth / 100m);
    }

    internal static string Label(District district) => district.Id switch
    {
        "plain" => "白榆平原联合区", "upper" => "上河联合区", "north" => "北境联合区", "lower" => "下河联合区",
        _ => district.Cities.Single() + "单列区"
    };

    internal static PoliticalShare[] Distribution(CityOpinion residents) =>
        [.. Beliefs.Select(b => new PoliticalShare(b.Label, residents.Shares[b.Current]))];

    internal static PoliticalShare[] Shares(Council council) =>
        [.. Tickets.Select(t => new PoliticalShare(t.Name, council.Shares.GetValueOrDefault(t.Id)))];
}
