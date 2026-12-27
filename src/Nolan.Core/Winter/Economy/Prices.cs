using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

public enum ProducerPrice { FarmInputs, IndustrialInputs, Fuel, SpellMaterials, Machinery, Transport, Building }
public enum PricePace { Ordinary, FoodOrEnergy, Rent }

public readonly record struct Basket(decimal Food, decimal Housing, decimal Heating, decimal Clothing, decimal Services)
{
    public static readonly Basket Base = new(100, 100, 100, 100, 100);
    public static Basket Weights(Livelihood group) => group switch
    {
        Livelihood.Smallholder => new(35, 15, 15, 20, 15),
        Livelihood.Employer or Livelihood.Rentier => new(20, 25, 10, 20, 25),
        Livelihood.Professional or Livelihood.CivilServant or Livelihood.Soldier => new(28, 27, 12, 15, 18),
        _ => new(35, 30, 15, 12, 8)
    };

    public decimal Index(Basket weights)
    {
        decimal total = Nonnegative(weights.Food) + Nonnegative(weights.Housing) + Nonnegative(weights.Heating)
            + Nonnegative(weights.Clothing) + Nonnegative(weights.Services);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(total);
        return (Food * weights.Food + Housing * weights.Housing + Heating * weights.Heating
            + Clothing * weights.Clothing + Services * weights.Services) / total;
    }
}

public readonly record struct PriceControl(decimal Posted, decimal Available, decimal Missing, decimal SubsidyCost)
{
    public static PriceControl Apply(decimal normal, decimal ceiling, decimal supply, decimal demand,
        bool enforceable, decimal authorizedSubsidy)
    {
        Amounts(normal, ceiling, authorizedSubsidy);
        Nonnegative(supply);
        Nonnegative(demand);
        if (ceiling < normal && !enforceable) throw new InvalidOperationException("A price ceiling requires legal authority.");
        decimal price = Math.Min(normal, ceiling);
        var purchased = Math.Min(supply, demand);
        return new(price, purchased, demand - purchased,
            Math.Min(authorizedSubsidy, Post(purchased * (normal - price))));
    }
}

public readonly record struct Investment(int BusyQuarters, int LossQuarters, decimal Pending, decimal Installed)
{
    /// <summary>工业扩建既要持续订单，也要可用资金。签约产生建设需求，实际交付后才增加产能。</summary>
    public Investment Review(decimal utilization, decimal earnings, bool continuingOrders, decimal fundsAfterDebt,
        decimal projectCost, decimal capacityGain)
    {
        Fraction(utilization);
        Amounts(projectCost);
        Nonnegative(capacityGain);
        int busy = utilization > .85m ? BusyQuarters + 1 : 0;
        int loss = utilization < .60m && earnings < 0 ? LossQuarters + 1 : 0;
        bool expand = busy >= 2 && continuingOrders && fundsAfterDebt >= projectCost && Pending == 0;
        return this with
        {
            BusyQuarters = expand ? 0 : busy, LossQuarters = loss,
            Pending = expand ? capacityGain : Pending,
            Installed = loss >= 3 ? Installed * .95m : Installed
        };
    }

    public Investment Deliver(decimal installed)
    {
        Nonnegative(installed);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(installed, Pending);
        return this with { Installed = Installed + installed, Pending = Pending - installed };
    }
}

public static class Prices
{
    public static decimal Next(decimal current, decimal costChange, decimal demand, decimal supply, PricePace pace,
        bool locked = false, decimal uncoveredCurrencyLoss = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(current);
        Nonnegative(demand);
        Nonnegative(supply);
        Nonnegative(uncoveredCurrencyLoss);
        if (locked) return current;
        decimal denominator = Math.Max(demand, supply);
        var pressure = denominator == 0 ? 0 : (demand - supply) / denominator;
        var limit = pace switch { PricePace.FoodOrEnergy => .08m, PricePace.Rent => .02m, _ => .04m };
        var change = Math.Clamp(.50m * costChange + .20m * pressure, -limit, limit) + uncoveredCurrencyLoss;
        return current * (1 + change);
    }

    public static decimal Wage(decimal prior, decimal requestedChange, bool temporary, int month, bool renewed = false)
    {
        Amounts(prior);
        ArgumentOutOfRangeException.ThrowIfLessThan(month, 1);
        if (!temporary && month % 3 != 0 && !renewed) return prior;
        return Post(prior * (1 + Math.Clamp(requestedChange, -.03m, .03m)));
    }

    public static decimal RealValueAdded(decimal output, decimal inputs, decimal outputIndex, decimal inputIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputIndex);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(inputIndex);
        return output * 100 / outputIndex - inputs * 100 / inputIndex;
    }

    public static decimal Stability(decimal needsMet, decimal normalLoad, decimal services, decimal modifier = 0) =>
        Math.Clamp(50 * Fraction(needsMet) + 30 * Fraction(normalLoad) + 20 * Fraction(services) + modifier, 0, 100);
}

/// <summary>季末才判定，材料不足不宣告转段。记录只供概览主动查询，不产生通知。</summary>
public readonly record struct Prosperity(int Deteriorations, int Improvements, bool Gilded)
{
    public Prosperity Quarter(bool golden, decimal? realGrowth, decimal? previousGap, decimal? gap,
        decimal? perCapitaIncome, decimal? overloadChange)
    {
        if (!golden) return default;
        if (realGrowth == null || previousGap == null || gap == null || perCapitaIncome == null || overloadChange == null)
            return new(0, 0, Gilded);
        bool wider = previousGap > 0 ? gap >= previousGap * 1.10m : gap >= perCapitaIncome * .1m;
        var bad = realGrowth >= .04m && wider && overloadChange >= .03m ? Deteriorations + 1 : 0;
        var good = gap < previousGap && overloadChange < 0 ? Improvements + 1 : 0;
        return new(bad, good, bad >= 2 || Gilded && good < 2);
    }
}
