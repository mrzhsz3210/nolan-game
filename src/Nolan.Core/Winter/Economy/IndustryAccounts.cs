using System.Collections.Immutable;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

/// <summary>七类投入按本期实际依赖分摊。建筑已经是综合报价，不再叠加其中的能源和运费。</summary>
public readonly record struct ProducerBasket(decimal Farm, decimal Industrial, decimal Fuel, decimal Arcane,
    decimal Machines, decimal Freight, decimal Building)
{
    public static readonly ProducerBasket Base = new(100, 100, 100, 100, 100, 100, 100);

    public decimal this[ProducerPrice category] => category switch
    {
        ProducerPrice.FarmInputs => Farm, ProducerPrice.IndustrialInputs => Industrial,
        ProducerPrice.Fuel => Fuel, ProducerPrice.SpellMaterials => Arcane,
        ProducerPrice.Machinery => Machines, ProducerPrice.Transport => Freight,
        ProducerPrice.Building => Building, _ => throw new ArgumentOutOfRangeException(nameof(category))
    };

    public decimal InputCost(Industry industry) => industry switch
    {
        Industry.Crops or Industry.Livestock or Industry.Forestry => .70m * Farm + .20m * Machines + .10m * Freight,
        Industry.Mining or Industry.Machinery => .5m * Industrial + .35m * Fuel + .15m * Freight,
        Industry.Milling => .60m * Farm + .20m * Fuel + .20m * Freight,
        Industry.LightIndustry => .5m * Farm + .25m * Industrial + .25m * Freight,
        Industry.ArcaneManufacture => .60m * Arcane + .25m * Machines + .15m * Fuel,
        Industry.Construction => Building,
        Industry.Transport => .65m * Fuel + .35m * Machines,
        _ => Freight
    };

    public ProducerBasket Close(decimal harvestGap, decimal fuelGap, decimal laborGap,
        decimal financingCost = 0, decimal currencyLoss = 0)
    {
        Fraction(harvestGap);
        Fraction(fuelGap);
        Fraction(laborGap);
        var raw = Update(Farm, harvestGap, 100);
        var ore = Update(Industrial, laborGap, 100);
        var fuel = Update(Fuel, fuelGap, 100, PricePace.FoodOrEnergy);
        var goods = Update(Arcane, laborGap, 100);
        var tools = Update(Machines, laborGap, .5m * Industrial + .5m * Fuel);
        var delivery = Update(Freight, fuelGap, .65m * Fuel + .35m * Machines);
        var construction = Update(Building, laborGap, .4m * Industrial + .3m * Machines + .3m * Freight);
        return new(raw, ore, fuel, goods, tools, delivery, construction);

        decimal Update(decimal price, decimal shortage, decimal priorInputs, PricePace pace = PricePace.Ordinary)
        {
            var cost = (priorInputs * (1 + financingCost) - price) / price;
            return decimal.Round(Prices.Next(price, cost, 1, 1 - shortage, pace,
                uncoveredCurrencyLoss: currencyLoss), 6, MidpointRounding.ToEven);
        }
    }
}

public enum OrderKind { LongTerm, Consumer, Construction }
public sealed record Sale(string Id, OrderKind Kind, decimal Total, decimal Delivered = 0, decimal Collected = 0,
    decimal Transferred = 0, decimal Cancelled = 0)
{
    public decimal Outstanding => Total - Delivered - Transferred - Cancelled;
    public decimal Receivable => Math.Max(0, Delivered - Collected);
    public decimal Advance => Math.Max(0, Collected - Delivered);
}

/// <summary>用实际订单和付款解释盈利、应收与现金短缺并存。每次提交累计交付和回款，避免回执重放。</summary>
public sealed record FirmAccount(decimal OpeningCash)
{
    public ImmutableDictionary<string, Sale> Orders { get; private init; } = ImmutableDictionary<string, Sale>.Empty;
    public decimal Costs { get; private init; }
    public decimal Payroll { get; private init; }
    public decimal Cash => OpeningCash + Orders.Values.Sum(x => x.Collected) - Costs - Payroll;
    public decimal Receivable => Orders.Values.Sum(x => x.Receivable);
    public decimal AddedValue => Orders.Values.Sum(x => x.Delivered) - Costs;
    public decimal Surplus => AddedValue - Payroll;

    public FirmAccount Accept(string id, OrderKind kind, decimal total, decimal prepaid = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Amounts(OpeningCash, total, prepaid);
        if (total <= 0 || prepaid > total || Orders.ContainsKey(id))
            throw new InvalidOperationException("Order unavailable.");
        return this with { Orders = Orders.Add(id, new(id, kind, total, Collected: prepaid)) };
    }

    public FirmAccount Deliver(string id, decimal cumulative, decimal newInputs, decimal newWages)
    {
        Amounts(cumulative, newInputs, newWages);
        var order = Orders[id];
        if (cumulative == order.Delivered) return this;
        if (cumulative < order.Delivered || cumulative - order.Delivered > order.Outstanding ||
            newInputs + newWages > Cash) throw new InvalidOperationException("Insufficient order or operating cash.");
        return this with
        {
            Orders = Orders.SetItem(id, order with { Delivered = cumulative }),
            Costs = Costs + newInputs, Payroll = Payroll + newWages
        };
    }

    public FirmAccount Collect(string id, decimal cumulative)
    {
        Amounts(cumulative);
        var order = Orders[id];
        if (cumulative == order.Collected) return this;
        if (cumulative < order.Collected || cumulative > order.Delivered)
            throw new InvalidOperationException("Invoice not payable.");
        return this with { Orders = Orders.SetItem(id, order with { Collected = cumulative }) };
    }

    public (FirmAccount From, FirmAccount To) Reassign(string id, string newId, FirmAccount recipient, decimal amount)
    {
        var order = Orders[id];
        Amounts(amount);
        if (ReferenceEquals(this, recipient) || amount > order.Outstanding - order.Advance)
            throw new InvalidOperationException("Cannot reassign an already funded or fulfilled order.");
        var next = order with { Transferred = order.Transferred + amount };
        return (this with { Orders = Orders.SetItem(id, next) }, recipient.Accept(newId, order.Kind, amount));
    }

    public FirmAccount CloseOrdinaryDemand(string id)
    {
        var order = Orders[id];
        if (order.Kind != OrderKind.Consumer || order.Advance > 0)
            throw new InvalidOperationException("Contract obligations remain.");
        return this with
        {
            Orders = Orders.SetItem(id, order with { Cancelled = order.Cancelled + order.Outstanding })
        };
    }

    public static (decimal Wages, decimal Secured, decimal Ordinary, decimal Owners) Distribute(
        decimal available, decimal protectedWages, decimal security, decimal ordinary)
    {
        Amounts(available, protectedWages, security, ordinary);
        var staff = Math.Min(protectedWages, available);
        var pledged = Math.Min(security, available - staff);
        var payables = Math.Min(ordinary, available - staff - pledged);
        return (staff, pledged, payables, available - staff - pledged - payables);
    }
}
