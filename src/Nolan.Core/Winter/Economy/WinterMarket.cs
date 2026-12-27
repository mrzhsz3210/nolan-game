using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.Settlement;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

/// <summary>DayMinute 为当日已过分钟。关账传 1440 只计足持续费用，次日交易和成果仍须等到次日。</summary>
public sealed record MarketInput(int Day, string Mode, string Study, bool Built, string Route, string Roster,
    bool Credit, string Coal, string Tax, bool TaxEffective, int DayMinute = 0);

public sealed record CityLine(string Name, int Population, decimal BaseRevenue, decimal Estimate, decimal Due,
    decimal Proposed, decimal Settled, string Trade);

public sealed record MarketView(CityLine[] Cities, int Workdays, decimal Wages, int ShortHomes, decimal Deficit,
    decimal Receipts, decimal OnCredit, decimal OutputChange, decimal PriceChange, int ArrivalDay,
    decimal ResearchCost, bool AuditBoost, decimal Food, decimal PaidTax, decimal ForecastTax, decimal NewTax,
    bool Emergency);

/// <summary>
/// 同一份历史的纯计算投影，无增量写账。仅供核心查询，包含年末实收推算值和全样本实况。
/// 对角色发放报告时须按时点、已收到的证据过滤；市府清册另有独立的资格认定范围。
/// </summary>
public static partial class WinterMarket
{
    private static readonly FinanceSafeguards Guard = new(.25m, .5m);
    private static readonly TaxSchedule[] Laws = [TaxSchedule.Old, TaxSchedule.A, TaxSchedule.B];
    private static readonly CityLine[][] Tables = [.. Laws.SelectMany(law =>
        new[] { Compile(law, TaxSchedule.Old), Compile(law, law) })];

    // 保留各日零时的研究状态和未舍入的经费分子。日内查询只推进该日，反复刷新不累计写账。
    private static readonly IReadOnlyDictionary<string, (Academy State, Discovery Result)[]> Research =
        FieldStudies.ToDictionary(item => item.Id, Precompute);

    private static (Academy, Discovery)[] Precompute(Study study)
    {
        int start = Day(5);
        var academy = new Academy(FieldStudies, Patron.Emperor, start * Academy.DayMinutes)
            .Assign((int)study.Subject, study.Id);
        var list = new (Academy, Discovery)[Day(8) - start + 1];
        for (int offset = 0; offset < list.Length; offset++)
        {
            academy = academy.AdvanceTo((start + offset) * Academy.DayMinutes);
            list[offset] = (academy, academy.Benefits);
        }
        return list;
    }

    private static (decimal, Discovery) ResearchAt(MarketInput input)
    {
        int offset = input.Day - Day(5);
        if (offset < 0 || !Research.TryGetValue(input.Study ?? "", out var study)) return default;
        var (opening, benefits) = study[Math.Min(offset, study.Length - 1)];
        if (offset >= study.Length - 1 || input.DayMinute == 0) return (opening.Ledger.Expense, benefits);
        // 月末最后一分钟的费用归本月，次日零时的结题通知与成果不提前发放。
        if (input.DayMinute == Academy.DayMinutes)
            return (study[offset + 1].State.Ledger.Expense, benefits);
        var current = opening.AdvanceTo(opening.Minute + input.DayMinute);
        return (current.Ledger.Expense, current.Benefits);
    }

    private static void CheckDayMinute(int dayMinute)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dayMinute);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dayMinute, Academy.DayMinutes);
    }

    public static MarketView Evaluate(MarketInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegative(input.Day);
        CheckDayMinute(input.DayMinute);
        var mode = input.Mode switch
        {
            "full" => FinanceMode.Manual, "assisted" => FinanceMode.Guided, _ => FinanceMode.Managed
        };
        int plan = input.Tax switch { "a" => 1, "b" => 2, _ => 0 };
        CityLine[] cities = [.. Tables[plan * 2 + (input.TaxEffective ? 1 : 0)]];
        int quarters = (input.Day >= Day(2) ? 1 : 0) + (input.Day >= Day(5) ? 1 : 0)
            + (input.Day >= Day(8) ? 1 : 0) + (input.Day >= Day(11) ? 1 : 0);
        var (cost, benefit) = ResearchAt(input);

        // 九月的调度令先留档。四十五日工期结束、验收时才按已确定的车次安排冬货和场外派工。
        bool open = input.Built && input.Day >= Day(10, 16);
        bool shifts = open && input.Roster is "share" or "focus";
        decimal productivity = OutputPerDay * (1 + benefit.Productivity);
        var order = shifts ? Production.Supply(WoodOrder, WoodInputs, productivity, DailyPay, 400, WoodOrder,
            WoodOrder, WoodOrder, WoodOrder, prepaid: WoodOrder) : default;
        var roll = WorkRoll.Assign(SampleSize, OriginalDays, order.Workdays,
            shifts && input.Roster == "focus" ? FocusedWorkers : SampleSize, DailyPay);

        var source = input.Day >= Day(9, 25) ? input.Coal : "";
        var shipment = WinterDelivery.Project(WinterFreight, mode, source, open ? input.Route : "",
            open, benefit, Guard);
        var food = shipment.Food;
        var spending = roll.Spend(OtherNeeds + food, input.Credit ? OtherNeeds + food : 0);
        var impact = shipment.NetLoss;
        return new(cities, roll.Days, roll.Wages, spending.ShortHomes, spending.Deficit, spending.Receipts,
            spending.OnCredit, Post(impact.OutputPercent), Post(impact.PricePercent), shipment.ArrivalDay(Day(12, 18)),
            cost, benefit.Verification > 0, food, cities.Sum(x => Post(x.Due * quarters / 4m)),
            cities.Sum(x => x.Proposed), cities.Sum(x => x.Settled),
            shipment.NeedsAction && input.Day >= Day(10) && input.Day < Day(10, 8));
    }

    private static CityLine[] Compile(TaxSchedule proposal, TaxSchedule active) =>
        [.. Cities.Select(city => new CityLine(city.Name, city.Population, city.PriorRevenue, city.OctoberEstimate,
            TaxSchedule.Old.Assess(city.PriorRevenue), proposal.Assess(city.OctoberEstimate),
            active.Assess(city.ClosingRevenue), city.Trade))];
}
