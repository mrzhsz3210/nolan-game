using System.Collections.Immutable;
using static Nolan.Core.Winter.Economy.Academy;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

/// <summary>工务部独立试演。白榆项目与人员用地点和专长称呼，具体投标额、工期与工法为试算。</summary>
internal static class ProjectOffers
{
    internal const int FirstMonth = 5, FirstDelay = 20, DelayDays = 10, FloodDay = 115;
    internal const decimal CentralCash = 8500, CentralLimit = 16000, CityLimit = 1800, Transit = 240;
    internal const string Main = "main", Spur = "spur", Forms = "forms", Ledger = "ledger", Cloth = "cloth";
    internal const string Local = "local", Private = "private", Imperial = "imperial", Army = "army";
    internal static readonly ImmutableArray<Study> Topics =
    [
        BridgeStudy,
        new(Cloth, "textile", 1, Discipline.Natural, 40 * DayMinutes, 200, new(Stability: 1)),
        new(Forms, "forms", 1, Discipline.Social, 25 * DayMinutes, 100, new(Verification: .05m, Accuracy: .05m)),
        new(Ledger, "forms", 2, Discipline.Social, 25 * DayMinutes, 150, new(Verification: .10m, Accuracy: .10m), Forms)
    ];

    internal sealed record Offer(string Key, string Name, Contractor Unit, WorksBid Bid)
    {
        public ContractBill Price => Bid.Start + Bid.Delivery + Bid.Acceptance;
        public bool Military => Unit.Owner == CrewOwner.Engineers;
    }

    internal static readonly Contractor SpurUnit = new(Spur, "白榆", CrewOwner.Imperial, WorksKind.Rail, 1);
    internal static readonly WorksBid SpurBid = new(Spur, WorksKind.Rail, "白榆", Spur, 1, 40,
        new(800, 0), new(800, 0), new(400, 0), 5, false);

    internal static readonly ImmutableArray<Offer> Bids =
    [
        new(Private, "铎林民营桥队", BridgeCrew, BridgeBid with { Id = Main, District = "白榆" }),
        Make(Local, "白榆市属桥队", "白榆", CrewOwner.Municipal, WorksKind.Rail, 1.5m, .25m, 100, 10300, 1700),
        Make(Army, "罗滕瓦尔工兵", "罗滕瓦尔", CrewOwner.Engineers, WorksKind.Rail, 2, 0, 100, 13000, 0),
        Make(Local, "白榆市属营建队", "白榆", CrewOwner.Municipal, WorksKind.Housing, 3, 1.5m, 120, 6000, 1000),
        Make(Private, "铎林民营营建队", "铎林", CrewOwner.Private, WorksKind.Housing, 3, 1, 120, 7600, 400),
        Make(Local, "白榆市属渠工队", "白榆", CrewOwner.Municipal, WorksKind.Irrigation, 1, 0, 100, 3500, 1500),
        Make(Imperial, "中央直属水工队", "叙德代希", CrewOwner.Imperial, WorksKind.Irrigation, 1.5m, 0, 100, 6200, 0)
    ];

    internal static WorksOffice Open() => new(Bids.Select(b => b.Unit).Append(SpurUnit),
        new(new(CentralCash, CentralLimit, Limit: CentralLimit - CentralCash, Credit: CentralLimit - CentralCash),
            new(CityLimit, CityLimit)));

    private static Offer Make(string key, string name, string city, CrewOwner owner, WorksKind kind,
        decimal daily, decimal privateUse, decimal size, decimal central, decimal local)
    {
        var unit = new Contractor($"{kind}-{key}", city, owner, kind, daily, privateUse);
        var bid = new WorksBid(Main, kind, "白榆", unit.Id, daily - privateUse, size,
            new(central * .4m, local * .4m), new(central * .4m, local * .4m), new(central * .2m, local * .2m),
            10, kind != WorksKind.Rail);
        return new(key, name, unit, bid);
    }
}
