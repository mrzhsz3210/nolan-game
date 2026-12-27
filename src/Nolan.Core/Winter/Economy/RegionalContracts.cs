using static Nolan.Core.Winter.Economy.Settlement;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

public enum OreLinePhase { Unbuilt, Started, BridgeOnly, AwaitingInspection, Open }

/// <summary>第25章四种通达条件。短缺只在有实际订单的目的地核对。上河封冻与下游通航分别给出。</summary>
public sealed record CorridorInput(bool UpperFrozen = false, bool GrainRiverBlocked = false,
    int FarmRoad = 100, int ReliefGrain = 20, int CoalAtPort = 100, int CapitalRail = 40,
    int MillRail = 40, OreLinePhase OreLine = OreLinePhase.Unbuilt, decimal ConfirmedCredit = 20000);

public sealed record RegionalTrade(Delivery GrainRoad, Delivery GrainRiver, FoodCover Food,
    ImportContract? Coal, decimal Borrowed, int Wit, int Capital, int Dolin, int WaitingAtCapital,
    Delivery TimberRail, Delivery TimberRiver, WorksOffice OreWorks, Delivery Ore)
{
    public decimal GrainWaiting => GrainRoad.Delivered - GrainRiver.Delivered;
    public int FuelReceived => Wit + Capital + Dolin;
    public decimal TimberMissing => TimberRail.Outstanding + TimberRiver.Outstanding;
}

public static partial class WinterMarket
{
    public static RegionalTrade Corridors(CorridorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        Amounts(input.ConfirmedCredit);
        if (input.CoalAtPort is < 0 or > 100 || input.CapitalRail < 0 || input.MillRail < 0 ||
            input.FarmRoad < 0 || input.ReliefGrain < 0 || !Enum.IsDefined(input.OreLine))
            throw new ArgumentException("线路或批次数量有误。", nameof(input));

        // 科恩费尔德先将粮送到魏登哈芬，实际抵达河港的部分才能顺瓦尔道河交货。
        var road = Delivery.Route(100, input.FarmRoad, 0, .20m, 0);
        var river = Delivery.Route(road.Delivered, input.GrainRiverBlocked ? 0 : 100, 0, .10m, 0);
        var food = FoodCover.Allocate(100, 0, 0, domestic: river.Delivered, mutual: 0);
        decimal mutual = Math.Min(food.Shortage, input.ReliefGrain);
        food = FoodCover.Allocate(100, 0, 0, domestic: river.Delivered, mutual: mutual);

        // 提登明德进口行按洛朗结算。授信只为预付补差，未签成的运单不生成到货。
        var ship = WinterFreight;
        decimal desired = Post(ship.CoalPrice * ship.DepositShare);
        decimal loan = Math.Max(0, desired - ship.MerchantCash);
        bool ready = loan <= Math.Min(input.ConfirmedCredit, ship.AvailableCredit);
        ImportContract? contract = null;
        int wit = 0, capital = 0, dolin = 0, waiting = 0;
        if (ready)
        {
            contract = ImportContract.Sign(ship.ImportUnits, ship.ImportUnits, ship.CoalPrice,
                ship.DepositShare, ship.MerchantCash + loan);
            if (input.CoalAtPort > 0)
            {
                contract = contract.Land(input.CoalAtPort, ship.CoalPrice - desired, ship.Tariff);
                // 试约中维廷根25、洛维恩35先履行。铎林40再从洛维恩换装，已进内陆的煤可能仍在车站。
                wit = Math.Min(25, contract.AtPort);
                capital = Math.Min(35, contract.AtPort - wit);
                int atTransfer = contract.AtPort - wit - capital;
                dolin = Math.Min(atTransfer, input.CapitalRail);
                waiting = atTransfer - dolin;
                contract = contract.Carry(wit + capital + atTransfer);
            }
        }

        // 施瓦茨坦两张不同订单。米伦施泰因的铁路仍通时，去下河船坞的水运可能停摆。
        var mill = Delivery.Route(40, input.MillRail, 0, .15m, 0);
        var yard = Delivery.Route(60, input.UpperFrozen ? 0 : 60, 0, .10m, 0);

        // 艾森格拉特到铎林。保留老路，只有实体验收合格的连续工段才能增加铁路供给。
        var section = BridgeBid with { Id = "ore-track", District = "铎林", Work = 50 };
        var office = new WorksOffice([BridgeCrew], new(new(30000, 30000), new(10000, 10000)));
        if (input.OreLine >= OreLinePhase.Started)
            office = office.Award(BridgeBid, true, true);
        if (input.OreLine >= OreLinePhase.BridgeOnly)
            office = Build(BridgeBid).Inspect(BridgeBid.Id, true);
        if (input.OreLine >= OreLinePhase.AwaitingInspection)
        {
            office = office.Award(section, true, true);
            office = Build(section);
            if (input.OreLine == OreLinePhase.Open) office = office.Inspect(section.Id, true);
        }
        bool connected = office.UsableRoute([BridgeBid.Id, section.Id]);
        var ore = Delivery.Route(100, connected ? 80 : 0, 40, 1, 3);

        return new(road, river, food, contract, ready ? loan : 0, wit, capital, dolin, waiting,
            mill, yard, office, ore);

        WorksOffice Build(WorksBid bid) => office.Work(bid.Id, (long)bid.Work * Academy.DayMinutes,
            new(bid.Work, bid.Work, bid.Work));
    }
}
