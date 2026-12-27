using System.Collections.Immutable;
using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

/// <summary>整档按全部收入套用最高已达到的档，分段只按超过门槛的部分加税。</summary>
public sealed record TaxSchedule(bool Marginal, decimal First, decimal Second, decimal Third,
    decimal Rate1, decimal Rate2, decimal Rate3, decimal Rate4)
{
    public static readonly TaxSchedule Old = new(false, 1000000, 2500000, 5000000, .05m, .10m, .20m, .40m);
    public static readonly TaxSchedule A = Old with { Marginal = true };
    public static readonly TaxSchedule B = A with { Rate2 = .16m, Rate3 = .32m, Rate4 = .48m };

    public decimal Assess(decimal revenue)
    {
        Money.Require(revenue, nameof(revenue));
        if (First <= 0 || Second <= First || Third <= Second) throw new InvalidOperationException("Invalid tax bands.");
        Fraction(Rate1);
        Fraction(Rate2);
        Fraction(Rate3);
        Fraction(Rate4);
        if (!Marginal)
            return Post(revenue * (revenue < First ? Rate1 : revenue < Second ? Rate2 : revenue < Third ? Rate3 : Rate4));
        return Post(Math.Min(revenue, First) * Rate1
            + Math.Clamp(revenue - First, 0, Second - First) * Rate2
            + Math.Clamp(revenue - Second, 0, Third - Second) * Rate3
            + Math.Max(0, revenue - Third) * Rate4);
    }

    public TaxSchedule Indexed(decimal index)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(index);
        return this with { First = Post(First * index), Second = Post(Second * index), Third = Post(Third * index) };
    }
}

public sealed record TaxAct(TaxSchedule Proposal, bool Approved, bool NeedsFundingAct, bool FundingApproved,
    int FirstYear, bool PriceIndexed = false)
{
    public TaxSchedule InForce(int assessmentYear, decimal priceRatio = 1m) =>
        Approved && (!NeedsFundingAct || FundingApproved) && assessmentYear >= FirstYear
            ? PriceIndexed ? Proposal.Indexed(priceRatio) : Proposal
            : TaxSchedule.Old;
}

/// <summary>只有实缴超过年度计缴收入 5% 的部分才进入民生专款，跨次缴纳累计核对。</summary>
public readonly record struct Levy(decimal Base, decimal Due, decimal Paid = 0)
{
    public decimal Designated => Math.Max(0, Paid - Post(Base * .05m));
    public decimal Outstanding => Due - Paid;

    public Levy Pay(decimal amount)
    {
        Amounts(Base, Due, Paid, amount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, Outstanding);
        return this with { Paid = Paid + amount };
    }

    public bool Overdue(int day, int legalDeadline) => day > legalDeadline && Outstanding > 0;
}

public readonly record struct Receipts(decimal Land, decimal Commerce, decimal Property, decimal Other = 0,
    decimal Borrowing = 0, decimal CentralGrant = 0, decimal AssetSale = 0, decimal Custody = 0)
{
    public decimal Recurring => Land + Commerce + Property + Other;
    public decimal Available => Recurring + Borrowing + CentralGrant + AssetSale;

    public static Receipts Assess(DistrictSeed city, decimal taxableArea = 1, decimal sales = 1,
        decimal leases = 1, decimal collection = 1, decimal deferred = 0,
        int landIndex = 100, int tradeIndex = 100)
    {
        if (!ValidIndex(landIndex) || !ValidIndex(tradeIndex))
            throw new ArgumentOutOfRangeException(nameof(landIndex), "Ordinary changes use five-point steps from 80 to 120.");
        var (land, trade) = city.Region switch
        {
            TaxRegion.Capital => (10, 55), TaxRegion.Industry => (10, 70), TaxRegion.Port => (15, 55),
            TaxRegion.Farm => (55, 25), TaxRegion.Forest => (40, 35), TaxRegion.Frontier => (35, 35),
            _ => throw new ArgumentOutOfRangeException(nameof(city))
        };
        decimal unit = city.PriorRevenue / 100;
        decimal bill = Post(unit * land * Nonnegative(taxableArea) * landIndex / 100);
        Money.Require(deferred, nameof(deferred));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(deferred, bill);
        return new(Post((bill - deferred) * Fraction(collection)),
            Post(unit * trade * Nonnegative(sales) * tradeIndex / 100 * collection),
            Post(unit * (100 - land - trade) * Nonnegative(leases) * collection));

        static bool ValidIndex(int index) => index is >= 80 and <= 120 && index % 5 == 0;
    }
}

/// <summary>降低中央所需拨款和获得收入分开。地方承接须有议决，只按实际需要动用。</summary>
public readonly record struct WelfareOffset(decimal RevenueLoss, decimal PostSurplus,
    ImmutableArray<decimal> LocalCover, decimal Uncovered)
{
    public static WelfareOffset Calculate(decimal baseline, decimal proposed, decimal postal,
        params ReadOnlySpan<decimal> approvedLocal)
    {
        Amounts(baseline, proposed, postal);
        Amounts(approvedLocal);
        var loss = Math.Max(0, baseline - proposed);
        var spent = Math.Min(loss, postal);
        var local = Math.Min(loss - spent, approvedLocal.ToArray().Sum());
        return new(loss, spent, Split(local, approvedLocal), loss - spent - local);
    }
}
