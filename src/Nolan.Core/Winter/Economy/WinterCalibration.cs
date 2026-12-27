using System.Collections.Immutable;

namespace Nolan.Core.Winter.Economy;

/// <summary>
/// 切片共用的独立试算表，供纯规则直接使用。人口沿用第 27 章的参照数。
/// 台账只在这里从万洛朗换到洛朗。十月与年末是两份不同材料，绝不能反向预告决算。
/// </summary>
public static partial class WinterCalibration
{
    public const int Year = 1028;
    public static readonly DateOnly Epoch = new(Year, 1, 1);
    public static int Day(int month, int day = 1) => new DateOnly(Year, month, day).DayNumber - Epoch.DayNumber;
    public const decimal ResearchPerMonth = 1200, BaseFood = 9, OtherNeeds = 15;
    public const int SampleSize = 100, OriginalDays = 20, FocusedWorkers = 80;
    public const decimal DailyPay = 1, WoodOrder = 1000, WoodInputs = 400, OutputPerDay = 2.5m;
    public const decimal FoodPerDelay = .05m, DetourCost = .10m, NoStoreCost = .15m;
    public const int HeatSaving = 3;
    public static readonly WinterShipment WinterFreight = new(
        FuelNeed: 90, DailyEquivalent: 10, ImportUnits: 100, RailCapacity: 60,
        YardDemand: 110, NormalService: 80, AddedService: 10, TimetableService: 10, DetourService: 20,
        CoalPrice: 100000, DepositShare: .60m, MerchantCash: 40000, AvailableCredit: 20000,
        Tariff: .05m, FoodBaseline: BaseFood, DelayExpense: FoodPerDelay, DetourCost: DetourCost,
        LocalHandling: NoStoreCost, OutputAtRisk: 6, PriceAtRisk: 2, Panic: new(2, -3, 4))
        { LocalCapacity = 100 };
    public const decimal MaintenanceBuffer = .08m, LocalOpeningDebt = .20m, LocalDebtLimit = .60m, LocalCredit = .05m;
    public static readonly long StudyDuration = (Day(8) - Day(5)) * Academy.DayMinutes;
    public static readonly ImmutableArray<Study> FieldStudies =
    [
        new("audit", "cross-check", 1, Discipline.Social, StudyDuration, ResearchPerMonth,
            new(Verification: .20m, Accuracy: .1m)),
        new("tools", "woodworking", 1, Discipline.Natural, StudyDuration, ResearchPerMonth,
            new(Productivity: .25m)),
        new("heat", "fuel-saving", 1, Discipline.Natural, StudyDuration, ResearchPerMonth,
            new(FuelDaysSaved: HeatSaving))
    ];
    public const decimal JobsFraction = .45m, SeekingFraction = .03m;
    public static readonly Study BridgeStudy = new("bridge", "span", 1, Discipline.Natural,
        50 * Academy.DayMinutes, 300, new(Construction: .25m));
    public static readonly Contractor BridgeCrew = new("rail-a", "铎林", CrewOwner.Private, WorksKind.Rail, 2, 1);
    public static readonly WorksBid BridgeBid = new("bridge-01", WorksKind.Rail, "艾森格拉特", "rail-a", 1, 100,
        new(3000, 1000), new(4000, 1000), new(1500, 500), 10, false);
    public static readonly ImmutableArray<decimal> IndustryWeights =
        [7, 2, 1, 1, 3, 3, 3, 1, 2, 4, 3, 1, 4, 2, 1, 2];

    // 展示顺序也是相同余数的排序依据。最后三栏为上年实收、本年预计、无额外战事的期末实收。
    public static readonly ImmutableArray<DistrictSeed> Cities =
    [
        Row("洛维恩",       "行政、银行与大学",   495000, 36, 10, 16, 12, TaxRegion.Capital,    480, 496, 492),
        Row("铎林",         "机械、军械与日用品", 350000, 40, 40,  7,  6, TaxRegion.Industry,   460, 474, 478),
        Row("维廷根",       "沿河工场与精密器材", 390000, 40, 34,  7, 10, TaxRegion.Industry,   740, 760, 756),
        Row("提登明德",     "外贸、煤港与造船",   225000, 49, 14, 11, 10, TaxRegion.Port,       368, 380, 383),
        Row("白榆",         "粮食、磨坊与小工场", 185000, 74,  9,  1, 13, TaxRegion.Farm,        98,  99, 100),
        Row("施泰因布吕克", "陆路转运",           170000, 73,  8, 11, 10, TaxRegion.Port,       118, 120, 122),
        Row("科恩费尔德",   "粮作与收储",         190000, 87,  6,  1,  5, TaxRegion.Farm,       135, 140, 138),
        Row("魏登哈芬",     "农产与河运",         150000, 78,  6,  1, 11, TaxRegion.Farm,       116, 120, 119),
        Row("基弗瑙",       "原木",               180000, 86,  6,  3,  1, TaxRegion.Forest,      90,  92,  93),
        Row("希尔施富特",   "渡口商贸",           160000, 83,  5,  3, 11, TaxRegion.Forest,      84,  86,  85),
        Row("米伦施泰因",   "磨坊与换装",         175000, 70, 13,  5, 11, TaxRegion.Port,       124, 128, 130),
        Row("施瓦茨坦",     "锯木与木件",         145000, 71, 18,  5,  3, TaxRegion.Forest,     102, 104, 103),
        Row("弗罗斯特托尔", "边贸与山地生产",     170000, 80,  5, 10, 16, TaxRegion.Frontier,    94,  96,  97),
        Row("罗滕瓦尔",     "驻军供应",           135000, 77,  5, 16,  1, TaxRegion.Frontier,    78,  80,  82),
        Row("艾森格拉特",   "铁矿",               165000, 70, 20,  4, 11, TaxRegion.Industry,   139, 144, 146),
        Row("朗根塔尔",     "畜牧与饲料",         150000, 87,  5,  2,  1, TaxRegion.Farm,        88,  90,  89),
        Row("席尔夫布赫特", "船坞",               160000, 71, 16,  7, 11, TaxRegion.Port,       122, 124, 123),
        Row("萨尔茨里特",   "制盐",               140000, 74, 16,  4,  5, TaxRegion.Industry,   105, 108, 109),
        Row("魏桑德",       "粮食集散",           155000, 82,  6,  1, 11, TaxRegion.Farm,       103, 106, 104),
        Row("叙德代希",     "堤防与农业",         150000, 86,  6,  1,  9, TaxRegion.Farm,        87,  88,  89)
    ];

    private static DistrictSeed Row(string name, string trade, int population, int farm, int industry,
        int localA, int localB, TaxRegion region, int prior, int estimate, int actual) =>
        new(name, trade, population, farm, industry, (Industry)localA, (Industry)localB,
            region, prior * 10000m, estimate * 10000m, actual * 10000m);
}

public enum TaxRegion { Capital, Industry, Port, Farm, Forest, Frontier }
public enum Industry
{
    Crops = 1, Livestock, Forestry, Mining, Milling, LightIndustry, Machinery, ArcaneManufacture,
    Construction, Commerce, Transport, Banking, HouseholdServices, Care, Professions, Administration
}
public enum Livelihood
{
    Smallholder = 1, Farmhand, IndustrialWorker, Clerk, Artisan, Professional, CivilServant, Soldier, Employer, Rentier
}

public sealed record DistrictSeed(string Name, string Trade, int Population, int Agriculture, int Manufacturing,
    Industry SpecialtyA, Industry SpecialtyB, TaxRegion Region, decimal PriorRevenue, decimal OctoberEstimate,
    decimal ClosingRevenue);
