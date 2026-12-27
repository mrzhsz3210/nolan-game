using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

/// <summary>合成城际运输输入。运量是按用途合并的批次，不追踪车辆或逐仓库存。</summary>
public sealed record WinterShipment(int FuelNeed, int DailyEquivalent, int ImportUnits, int RailCapacity,
    int YardDemand, int NormalService, int AddedService, int TimetableService, int DetourService,
    decimal CoalPrice, decimal DepositShare, decimal MerchantCash, decimal AvailableCredit,
    decimal Tariff, decimal FoodBaseline, decimal DelayExpense, decimal DetourCost, decimal LocalHandling,
    decimal OutputAtRisk, decimal PriceAtRisk, EconomicImpact Panic)
{
    /// <summary>扩建前全场日运量。NormalService 是原先给冬货留出的份额。</summary>
    public int LocalCapacity { get; init; } = NormalService;
}

public readonly record struct WinterDelivery(int FuelReceived, int Remaining, int ExtraDays, int HandlingDays,
    decimal Borrowed, decimal Prepaid, decimal FinalPayment, decimal Duty, decimal Food,
    EconomicImpact DirectLoss, EconomicImpact NetLoss, bool NeedsAction)
{
    public int ArrivalDay(int earliest) => checked(earliest + ExtraDays + HandlingDays);

    public static WinterDelivery Project(WinterShipment ship, FinanceMode mode, string supply, string route,
        bool warehouse, Discovery study, FinanceSafeguards protections)
    {
        if (ship.FuelNeed <= 0 || ship.DailyEquivalent <= 0 || ship.ImportUnits <= 0 ||
            ship.YardDemand < 0 || ship.RailCapacity < 0 || ship.NormalService < 0 || ship.LocalCapacity < 0 ||
            ship.AddedService < 0 || ship.TimetableService < 0 || ship.DetourService < 0)
            throw new ArgumentException("Invalid shipment capacity.");
        Amounts(ship.MerchantCash, ship.AvailableCredit, ship.CoalPrice, ship.FoodBaseline, ship.DelayExpense,
            ship.DetourCost, ship.LocalHandling);

        int arriving = 0;
        decimal borrowed = 0, paid = 0, balance = 0, tariff = 0;
        int fuel = Math.Max(0, ship.FuelNeed - study.Validate().FuelDaysSaved * ship.DailyEquivalent);
        if (supply == "import")
        {
            decimal required = Post(ship.CoalPrice * Fraction(ship.DepositShare));
            decimal gap = Math.Max(0, required - ship.MerchantCash);
            if (gap <= ship.AvailableCredit)
            {
                // 商号只借预付款缺额。后续交割取合同约定的已落实尾款，报价与担保本身不算到货。
                borrowed = gap;
                var signed = ImportContract.Sign(ship.ImportUnits, ship.ImportUnits, ship.CoalPrice,
                    ship.DepositShare, ship.MerchantCash + borrowed);
                var landed = signed.Land(ship.ImportUnits, ship.CoalPrice - required, ship.Tariff);
                var delivered = landed.Carry(landed.AtPort);
                arriving = delivered.Inland;
                paid = delivered.Deposit;
                balance = delivered.BalancePaid;
                tariff = delivered.Duty;
            }
        }
        else if (supply == "rail")
        {
            arriving = (int)Delivery.Route(fuel, ship.RailCapacity, 0, 0, 0).Delivered;
        }
        else if (supply != "wait")
        {
            // 尚未进入煤运事件时沿用此前的正常到货预估。
            arriving = fuel;
        }

        int missing = Math.Max(0, fuel - arriving);
        // 验收后未遇堵车，本批可按全场日运量排车。遇堵时按原份额加扩建增量，再执行调度。
        bool detour = warehouse && route == "reroute";
        int available = warehouse && route == "" ? ship.LocalCapacity : ship.NormalService;
        int handled = checked(available + (warehouse ? ship.AddedService : 0));
        int rescheduled = detour ? ship.DetourService : warehouse && route == "stagger" ? ship.TimetableService : 0;
        var logistics = Delivery.Route(ship.YardDemand, handled, rescheduled, 0, 0);
        int handling = (int)decimal.Ceiling(logistics.Outstanding / ship.DailyEquivalent);
        int days = (int)decimal.Ceiling(missing / (decimal)ship.DailyEquivalent);
        decimal additional = !warehouse ? ship.LocalHandling : detour && logistics.Detour > 0 ? ship.DetourCost : 0;
        var food = ship.FoodBaseline + days * ship.DelayExpense + additional;

        decimal share = missing / (decimal)ship.FuelNeed;
        var physical = new EconomicImpact(0, -ship.OutputAtRisk * share, ship.PriceAtRisk * share);
        // 只有原定供给全部中断才触发该次试演的紧急情节。实体冲击与银行恐慌分别结算。
        bool emergency = missing >= ship.FuelNeed;
        var participation = FinanceParticipation.Unopened.Select(mode);
        var net = protections.Combine(participation, emergency ? [ship.Panic] : [], physical);
        return new(arriving, missing, days, handling, borrowed, paid, balance, tariff, food, physical, net, emergency);
    }
}
