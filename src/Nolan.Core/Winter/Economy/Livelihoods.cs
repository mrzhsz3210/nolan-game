using System.Collections.Immutable;
using System.Text.Json.Serialization;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

public readonly record struct FarmTenure(decimal Family, decimal Rented, decimal Consolidated)
{
    public decimal Area => Nonnegative(Family) + Nonnegative(Rented) + Nonnegative(Consolidated);
    public decimal Rent(decimal perArea) => Post(Nonnegative(Rented) * Nonnegative(perArea));
    public FarmTenure Redistribute(decimal toFamily, decimal toLease)
    {
        var next = new FarmTenure(Family + toFamily, Rented + toLease, Consolidated - toFamily - toLease);
        if (Area != next.Area) throw new InvalidOperationException("Land transfer does not balance.");
        return next;
    }
}

/// <summary>农时按开工、在田和收获计产值，收获前不能交割实物。相同天气事件只影响一次。</summary>
public sealed record CropYear
{
    public decimal Expected { get; private init; }
    [JsonInclude] public decimal Actual { get; private init; }
    [JsonInclude] public decimal Booked { get; private init; }
    [JsonInclude] public int Month { get; private init; }
    public bool ColdZone { get; private init; }
    [JsonInclude] public ImmutableHashSet<string> Events { get; private init; } = ImmutableHashSet<string>.Empty;
    public bool Harvested => Month >= (ColdZone ? 11 : 10);
    public decimal Available => Harvested ? Actual : 0;

    public CropYear(decimal expected, bool coldZone = false)
    {
        Expected = Actual = Nonnegative(expected);
        ColdZone = coldZone;
    }

    public CropYear Affect(string source, decimal loss, decimal improvement = 0, decimal coverage = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        if (Events.Contains(source)) return this;
        if (Harvested) throw new InvalidOperationException("This crop is already harvested.");
        var actual = Actual * (1 - Fraction(loss) + Nonnegative(improvement) * Fraction(coverage));
        return this with { Actual = actual, Events = Events.Add(source) };
    }

    public CropYear CloseNext()
    {
        if (Month >= 12) throw new InvalidOperationException("Year already closed.");
        int next = Month + 1;
        int stage = next - (ColdZone ? 1 : 0);
        var cumulative = stage switch
        {
            < 3 => 0,
            <= 5 => Expected * (stage - 2) * .2m / 3,
            <= 8 => Expected * (.2m + (stage - 5) * .1m),
            9 => Expected * .75m,
            _ => Actual
        };
        return this with { Month = next, Booked = cumulative };
    }

    public decimal Marketable(decimal seed, decimal feed, decimal processed, decimal losses, decimal kept)
    {
        decimal rest = Available - Nonnegative(seed) - Nonnegative(feed) - Nonnegative(processed)
            - Nonnegative(losses) - Nonnegative(kept);
        return rest >= 0 ? rest : throw new InvalidOperationException("Cannot use unharvested grain.");
    }
}

/// <summary>只计算一城的覆盖与缓冲，已用的缓冲不能在下一期再次调用。</summary>
public readonly record struct FoodCover(decimal Local, decimal Released, decimal Mutual, decimal Domestic,
    decimal Imported, decimal Shortage, decimal BufferLeft)
{
    public decimal Supplied => Local + Released + Mutual + Domestic + Imported;

    public static FoodCover Allocate(decimal need, decimal marketable, decimal buffer, decimal mutual = 0,
        decimal domestic = 0, decimal imported = 0)
    {
        decimal remain = Nonnegative(need);
        decimal Use(decimal supply)
        {
            var amount = Math.Min(remain, Nonnegative(supply));
            remain -= amount;
            return amount;
        }
        decimal own = Use(marketable), used = Use(buffer), shared = Use(mutual), shipped = Use(domestic), foreign = Use(imported);
        return new(own, used, shared, shipped, foreign, remain, buffer - used);
    }
}

public readonly record struct ServiceAccess(int Required, int Available, int Served)
{
    public int Missing => Required - Served;

    public static ServiceAccess Match(int need, int places, int staffCapacity, int reachable, int affordable,
        bool authorized)
    {
        foreach (var count in new[] { need, places, staffCapacity, reachable, affordable })
            ArgumentOutOfRangeException.ThrowIfNegative(count);
        var available = authorized ? Math.Min(places, staffCapacity) : 0;
        return new(need, available, Math.Min(need, Math.Min(available, Math.Min(reachable, affordable))));
    }

    public static (decimal Contract, decimal Grant, decimal Household) CareCosts(decimal expense,
        decimal insurance, decimal relief)
    {
        Amounts(expense, insurance, relief);
        var paid = Math.Min(expense, insurance);
        var aid = Math.Min(expense - paid, relief);
        return (paid, aid, expense - paid - aid);
    }
}

public readonly record struct ReliefDelivery(int Qualified, int Registered, int Released, int Received)
{
    public int Missing => Qualified - Received;
    public decimal? ReportedRate => Registered == 0 ? null : Post(100m * Released / Registered);
    public decimal? ActualRate => Qualified == 0 ? null : Post(100m * Received / Qualified);

    public static ReliefDelivery Allocate(int qualified, int verified, int funded, int delivered,
        int reachable)
    {
        foreach (int quantity in new[] { qualified, verified, funded, delivered, reachable })
            ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        var listed = Math.Min(qualified, verified);
        var released = Math.Min(listed, Math.Min(funded, delivered));
        return new(qualified, listed, released, Math.Min(released, reachable));
    }
}

public readonly record struct ReliefAccount(decimal Appropriation, decimal Diverted, decimal Recovered = 0,
    decimal Reissued = 0)
{
    public decimal OutstandingLoss => Diverted - Recovered;
    public decimal HeldByCity => Recovered - Reissued;
    public decimal PaidToHomes => Appropriation - Diverted + Reissued;

    public ReliefAccount Recover(decimal amount)
    {
        Validate(amount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, OutstandingLoss);
        return this with { Recovered = Recovered + amount };
    }

    public ReliefAccount Reissue(decimal amount)
    {
        Validate(amount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(amount, HeldByCity);
        return this with { Reissued = Reissued + amount };
    }

    private void Validate(decimal amount)
    {
        Amounts(Appropriation, Diverted, Recovered, Reissued, amount);
        if (Diverted > Appropriation || Recovered > Diverted || Reissued > Recovered)
            throw new InvalidOperationException("Invalid relief account.");
    }
}
