using System.Collections.Immutable;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Academy;

namespace Nolan.Content.Winter.Economy;

/// <summary>第 04、17 章的独立对照输入。单位用试验编号，能力、方案与费用不占正篇名额。</summary>
public static class WorksTrial
{
    public static readonly ImmutableArray<Study> Research =
    [
        WinterCalibration.BridgeStudy,
        new("forms", "verification", 1, Discipline.Social, 25 * DayMinutes, 100,
            new(Verification: .05m, Accuracy: .05m)),
        new("ledgers", "verification", 2, Discipline.Social, 25 * DayMinutes, 150,
            new(Verification: .10m, Accuracy: .10m), "forms"),
        new("cloth", "durability", 1, Discipline.Natural, 60 * DayMinutes, 200, new(Stability: 1), Unlock: "textiles")
    ];

    public static readonly ImmutableArray<Contractor> Contractors =
    [
        WinterCalibration.BridgeCrew,
        new("rail-b", "艾森格拉特", CrewOwner.Municipal, WorksKind.Rail, 1),
        new("rail-c", "罗滕瓦尔", CrewOwner.Engineers, WorksKind.Rail, 2),
        new("dike", "叙德代希", CrewOwner.Imperial, WorksKind.Irrigation, 1),
        new("homes", "白榆", CrewOwner.Municipal, WorksKind.Housing, 4, 1)
    ];

    public static readonly WorksBid Bridge = WinterCalibration.BridgeBid;
    public static readonly WorksBid Housing = new("housing-01", WorksKind.Housing, "白榆", "homes", 2, 30,
        new(3000, 500), new(2000, 300), new(1000, 200), 5, true, true);
    public static readonly WorksBid Dike = new("dike-01", WorksKind.Irrigation, "叙德代希", "dike", 1, 40,
        new(1000, 0), new(2000, 0), new(500, 0), 3, true);

    public static WorksOffice Open() => new(Contractors, new(new(50000, 40000), new(5000, 5000)));
}
