using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

/// <summary>同一份需求先履约后改道。港口或上一站仍在途的货不增加内陆供应。</summary>
public readonly record struct Delivery(decimal Primary, decimal Detour, decimal Freight, decimal Outstanding)
{
    public decimal Delivered => Primary + Detour;

    public static Delivery Route(decimal demand, decimal firstAvailable, decimal alternateAvailable,
        decimal primaryRate, decimal alternateRate)
    {
        var first = Math.Min(Nonnegative(demand), Nonnegative(firstAvailable));
        var other = Math.Min(demand - first, Nonnegative(alternateAvailable));
        return new(first, other, Post(first * Nonnegative(primaryRate) + other * Nonnegative(alternateRate)),
            demand - first - other);
    }

    public static decimal Loss(decimal blockedShare, decimal substitution) =>
        Fraction(blockedShare) * (1 - Fraction(substitution));
}

public readonly record struct ForeignAccount(decimal Private, decimal ClientCustody, decimal Official)
{
    public (ForeignAccount Balance, decimal Allocated) Buy(decimal requested, decimal approvedReserve)
    {
        Amounts(requested, approvedReserve, Private, ClientCustody, Official);
        var own = Math.Min(Private, requested);
        var reserve = Math.Min(approvedReserve, Math.Min(Official, requested - own));
        return (this with { Private = Private - own, Official = Official - reserve }, own + reserve);
    }

    public static decimal Rate(decimal prior, decimal demand, decimal supply)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prior);
        var total = Math.Max(Nonnegative(demand), Nonnegative(supply));
        return total == 0 ? prior : prior * (1 + Math.Clamp((demand - supply) / total, -.03m, .03m));
    }

    public static (decimal Debt, decimal Essentials, decimal Other, decimal Remaining) Prioritize(
        decimal available, decimal due, decimal foodAndFuel, decimal other)
    {
        Amounts(available, due, foodAndFuel, other);
        var debt = Math.Min(available, due);
        var essential = Math.Min(available - debt, foodAndFuel);
        var ordinary = Math.Min(available - debt - essential, other);
        return (debt, essential, ordinary, available - debt - essential - ordinary);
    }
}

/// <summary>
/// 合同价格、定金和尾款以合同币计。税费和本币支出按各次实际兑换折算。
/// 到港和入城均提交累计交付量，以便运输回执重送时不重复交割。
/// </summary>
public sealed record ImportContract
{
    public int Units { get; private init; }
    public int AtPort { get; private init; }
    public int Inland { get; private init; }
    public int QuotaLeft { get; private init; }
    public decimal Price { get; private init; }
    public decimal Deposit { get; private init; }
    public decimal BalancePaid { get; private init; }
    public decimal LocalSpent { get; private init; }
    public decimal Duty { get; private init; }
    public decimal? FixedRate { get; private init; }
    public bool Cancelled { get; private init; }
    public decimal RefundDue => Cancelled ? UnusedPrepayment : 0;
    public decimal UnusedPrepayment => Deposit - Post(Price * AtPort / Units) + BalancePaid;
    public decimal Remaining => Cancelled ? 0 : Price - Deposit - BalancePaid;

    private ImportContract() { }

    public static ImportContract Sign(int units, int quota, decimal price, decimal advanceShare,
        decimal paymentCapacity, bool localCurrency = true, decimal exchange = 1, bool lockedRate = false)
    {
        Amounts(price, paymentCapacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(units);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(exchange);
        if (units > quota) throw new InvalidOperationException("Insufficient import quota.");
        var deposit = Post(price * Fraction(advanceShare));
        if (paymentCapacity < deposit) throw new InvalidOperationException("Deposit has not been funded.");
        var rate = localCurrency ? 1 : exchange;
        return new()
        {
            Units = units, QuotaLeft = quota - units, Price = price, Deposit = deposit,
            FixedRate = localCurrency || lockedRate ? rate : null, LocalSpent = Post(deposit * rate)
        };
    }

    public ImportContract Land(int totalReceived, decimal funds, decimal tariff, decimal exchange = 1)
    {
        if (Cancelled || totalReceived < AtPort || totalReceived > Units)
            throw new InvalidOperationException("Invalid port receipt.");
        if (totalReceived == AtPort) return this;
        Amounts(funds);
        var rate = FixedRate ?? exchange;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rate);
        decimal settled = Post(Price * totalReceived / Units);
        // 先舍入累计货值，再按定金占比分开。分别舍入两个累计比例可能令尾款倒退一赫勒。
        decimal paid = Price == 0 ? 0 : Post(settled * (Price - Deposit) / Price);
        decimal bill = paid - BalancePaid;
        if (funds < bill) throw new InvalidOperationException("Insufficient settlement currency.");
        var landed = settled - Post(Price * AtPort / Units);
        return this with
        {
            AtPort = totalReceived, BalancePaid = paid, LocalSpent = LocalSpent + Post(bill * rate),
            Duty = Duty + Post(landed * rate * Nonnegative(tariff))
        };
    }

    public ImportContract Carry(int totalInland)
    {
        if (totalInland < Inland || totalInland > AtPort) throw new InvalidOperationException("No cargo available.");
        return this with { Inland = totalInland };
    }

    public ImportContract Cancel()
    {
        if (Cancelled || AtPort == Units) return this;
        return this with { Cancelled = true, QuotaLeft = QuotaLeft + Units - AtPort };
    }
}

public readonly record struct ExportAccount(decimal Capacity, decimal Shipped = 0,
    decimal Receivable = 0, decimal Settled = 0)
{
    public ExportAccount Dispatch(decimal quantity, decimal value)
    {
        Amounts(value);
        if (quantity <= 0 || quantity > Capacity - Shipped) throw new InvalidOperationException("No export capacity.");
        return this with { Shipped = Shipped + quantity, Receivable = Receivable + value };
    }

    public ExportAccount Collect(decimal amount)
    {
        Amounts(amount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, Receivable);
        return this with { Receivable = Receivable - amount, Settled = Settled + amount };
    }
}
