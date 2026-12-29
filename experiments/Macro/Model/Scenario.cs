using System.Collections.Immutable;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Macro;

public enum Story { Quiet, Growth, Grain, Coal, Orders, Panic, Mixed, Required, Autumn, Upswing, Elm }
public enum Policy { Wait, Supply, Households, Clearing, Market }

/// <summary>所有月份从 1028 年 1 月起按 1 计。输入系数只用于反事实对照。</summary>
public sealed record Appropriation(int Freight, int Sales)
{
    public int Relief => 6 - Freight - Sales;
    public decimal UpFront => 10000m * (Freight + Sales);
}

public sealed record Plan(Story Story, Policy Policy, FinanceMode Mode,
    decimal Severity = 1, decimal Feedback = .35m, decimal Verified = .8m)
{
    public Appropriation? Draft { get; init; }
    public int Start => Story == Story.Required ? 69 : 34;
    public bool Expansion => Story is Story.Growth or Story.Autumn or Story.Upswing;
    public void Check()
    {
        if (Draft is { } a && (a.Freight is < 0 or > 6 || a.Sales is < 0 or > 6 || a.Relief < 0 ||
            Story is not (Story.Autumn or Story.Growth) || Policy != Policy.Wait))
            throw new ArgumentException("Invalid division of funds.");
        if (!Enum.IsDefined(Mode) || !Enum.IsDefined(Story) || !Enum.IsDefined(Policy)
            || Severity is < .5m or > 1.5m || Feedback is < 0 or > .75m || Verified is < 0 or > 1)
            throw new ArgumentException("Unsupported experiment.");
    }
}

public sealed record Sector(Industry Branch, int Jobs, decimal Orders, decimal Delivered, decimal Days,
    decimal Value, decimal Nominal, decimal Payroll, decimal Inputs, decimal Revenue, decimal Capacity, decimal TemporaryPay,
    decimal StandardTemporary, decimal StandardFixed, decimal TaxBase, decimal HoursRatio);

public sealed record City(DistrictPeriod Seed, PublicPurse Purse, Levy Levy, decimal RevenueYear, decimal CommerceYtd,
    decimal TaxDue, ImmutableArray<Levy> Past, Basket Prices, ProducerBasket Inputs, decimal NextOrder,
    decimal Reserve, decimal Savings, decimal Income, decimal Needs, decimal Unmet, decimal Given,
    decimal Real, decimal Nominal, decimal FuelLoss, decimal FoodLoss, decimal LocalLoss, decimal Retail,
    decimal WorkingDays, decimal WageIndex, decimal TempDays, decimal SkilledIndex, decimal Cost,
    int Hired, int OpenedPlaces, decimal Normal, decimal Stability, CreditReview Credit, RiskHistory Risk,
    ImmutableArray<Sector> Sectors)
{
    public ImmutableArray<decimal> Deposits { get; init; } = [.. Enumerable.Repeat(0m,32)];
    public decimal FarmIndex { get; init; } = 1;
    public decimal MissingGoods { get; init; }
    public ImmutableArray<Reorder> Counters { get; init; } = [];
    public decimal GoodsOrder { get; init; } = 1;
    public decimal FoodOrder { get; init; } = 1;
    public decimal ServiceOrder { get; init; } = 1;
    public decimal ShortOfCash => Unmet - MissingGoods;
    public decimal Withdrew { get; init; }
    public decimal NetSaved { get; init; }
    public decimal LocalInterest { get; init; }
    public decimal DrawnYtd { get; init; }
    public decimal InterestYtd { get; init; }
    public decimal LoanResidue { get; init; }
    public decimal TaxesPaid { get; init; }
    public decimal NewTaxes { get; init; }
    public decimal SectorPay => Sectors.Sum(s => s.Payroll);
    public string Name => Seed.Population.District.Name;
    public int Jobs => Seed.Population.Employed + Hired;
    public int Seeking => Seed.Population.Seeking - Hired;
    public int Residents => Seed.Population.Residents;
    public decimal RealWage => WageIndex * 100 / Cost;
    public static City Open(DistrictPeriod seed) => new(seed, seed.Purse, seed.Levy, 0, 0, 0, [], Basket.Base,
        ProducerBasket.Base, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 100, 24, 100, 100, 0, 0, 1, 100,
        default, default, []);
}

public sealed record State(Plan Trial, int Month, ImmutableArray<City> Cities, PublicPurse Treasury, DebtBook Debt,
    decimal Received, decimal Welfare, decimal Spending, decimal Interest, decimal InterestCarry,
    decimal AnnualInterest, decimal Optional, decimal SupplyTons, decimal FreeGrain, decimal UnservedTons,
    decimal Banking, FinanceResponse? Response, RiskHistory WorkRisk, RiskHistory FoodRisk, int RequiredEntries)
{
    public Tender? Tender { get; init; }
    public ReliefBatch Relief { get; init; } = new(0,0,0,0,0,0);
    public decimal Prepared { get; init; }
    public decimal Restricted { get; init; }
    public decimal ReliefAdvanced { get; init; }
    public decimal FreeCash => Treasury.Cash - Restricted;
    public ImmutableArray<FoodBalance> Harvest { get; init; } = [];
    public int Year => 1028 + (Month - 1) / 12;
    public decimal Real => Cities.Sum(c => c.Real);
    public decimal Nominal => Cities.Sum(c => c.Nominal);
    public decimal Work => Cities.Sum(c => c.WorkingDays);
    public decimal Gap => Cities.Sum(c => c.Unmet);
    public decimal Stability => Cities.Sum(c => c.Stability * c.Residents) / Cities.Sum(c => c.Residents);
    public decimal Cost => Cities.Sum(c => c.Cost * c.Retail) / Cities.Sum(c => c.Retail);
    public City At(string name) => Cities.Single(c => c.Name == name);
}

// 本组合约约定 60,000 洛朗是当年机动费中可不动用的一笔。筹备未付款不得产生收益。
internal readonly record struct Pulse(int Time, bool Expansion, decimal CropLoss, decimal CoalDelay,
    decimal SalesLost, decimal CreditShock, FinanceResponse? Response, decimal Supply, decimal NewBuyer)
{
    public static Pulse Make(Plan p, State old, decimal paid)
    {
        int t = old.Month + 1, offset = t - p.Start;
        bool active = offset is 0 or 1;
        decimal supply = p.Draft != null ? (paid >= p.Draft.UpFront ? p.Draft.Freight / 6m : 0)
            : p.Policy == Policy.Supply && paid == Empire.Envelope ? 1 : 0;
        decimal sales = p.Draft != null ? (paid >= p.Draft.UpFront ? p.Draft.Sales / 6m : 0)
            : p.Policy == Policy.Market && paid == Empire.Envelope ? 1 : 0;
        bool clearing = p.Policy == Policy.Clearing && paid == Empire.Envelope;
        bool crop = p.Story is Story.Grain or Story.Autumn && offset == 0;
        decimal lost = crop ? .10m * p.Severity : 0;
        decimal fuel = active && p.Story is Story.Coal or Story.Mixed or Story.Autumn
            ? Delivery.Loss(.40m * p.Severity, supply * .5m) : 0;
        decimal orders = active && p.Story == Story.Orders ? .20m * p.Severity : 0;
        bool required = p.Story == Story.Required;
        bool bank = active && p.Story is Story.Panic or Story.Mixed or Story.Required or Story.Upswing;
        var participation = FinanceParticipation.Unopened.Select(p.Mode);
        decimal raw = bank ? (p.Story == Story.Upswing ? .04m : -.08m) * p.Severity : 0;
        // 先有正负冲击，再核既有承诺能否保护周转。普通市场风险沿用三档保障，剧情另算。
        if (clearing && raw < 0) raw *= .05m;
        var impact = new EconomicImpact(0, raw * 100, 0);
        var actual = required ? impact : new FinanceSafeguards(.25m, .5m).Combine(participation, [impact]);
        FinanceResponse? reaction = bank ? participation.RespondTo(required ? FinanceOrigin.RequiredStory :
            FinanceOrigin.Market, required ? FinanceSeverity.Major : FinanceSeverity.Moderate, true) : null;
        return new(t, p.Expansion && offset >= -3, lost, fuel, orders, actual.OutputPercent / 100,
            reaction, supply, offset is >= 1 and <= 6 ? sales : 0);
    }
}
