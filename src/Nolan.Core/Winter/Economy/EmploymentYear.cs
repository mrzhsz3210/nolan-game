using System.Collections.Immutable;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

public enum PayBasis { Monthly, Shift, Piece }

/// <summary>一名工人当月的班簿。月薪按雇约约定的停工比例结算，计件只认验收合格的件数。</summary>
public readonly record struct Timesheet(int Scheduled, int Worked, int Stopped, int PaidLeave = 0,
    int Made = 0, int Rejected = 0)
{
    private void Validate()
    {
        if (Scheduled <= 0 || Worked < 0 || Stopped < 0 || PaidLeave < 0 ||
            (long)Worked + Stopped + PaidLeave != Scheduled || Made < 0 || Rejected < 0 ||
            Rejected > Made || Made > 0 && Worked == 0)
            throw new ArgumentException("班簿期间或件数有误。");
    }

    public decimal Pay(PayBasis basis, decimal rate, decimal paidStoppage = 0)
    {
        Validate();
        Amounts(rate);
        Fraction(paidStoppage);
        if (basis != PayBasis.Monthly && paidStoppage != 0)
            throw new ArgumentException("该停工条款只适用于月薪雇约。");
        return basis switch
        {
            PayBasis.Monthly => Post(rate * (Worked + PaidLeave + Stopped * paidStoppage) / Scheduled),
            PayBasis.Shift => Post(rate * Worked),
            PayBasis.Piece => Post(rate * (Made - Rejected)),
            _ => throw new ArgumentOutOfRangeException(nameof(basis))
        };
    }

    public Workload Classify(int previousCoveredDays, bool overload = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(previousCoveredDays);
        Validate();
        return new WageGroup(1, Worked + PaidLeave, 0).Classify(previousCoveredDays, overload);
    }
}

public sealed record Earning(string Id, int Month, Livelihood Source, decimal Amount);

/// <summary>同一劳动者的收入凭据。主业按最近十二个月复核，原凭据仍在发生月。平手时暂沿用原分类。</summary>
public sealed record IncomeYear(Livelihood Primary)
{
    public ImmutableDictionary<string, Earning> Receipts { get; private init; } = ImmutableDictionary<string, Earning>.Empty;
    public int ClosedThrough { get; private init; }

    public IncomeYear Record(Earning item)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.Id);
        Amounts(item.Amount);
        if (Receipts.TryGetValue(item.Id, out var prior))
            return prior == item ? this : throw new InvalidOperationException("同一笔工钱有不同记录。");
        if (!Enum.IsDefined(item.Source) || item.Month <= ClosedThrough)
            throw new ArgumentException("收入来源或发生月份有误。");
        return this with { Receipts = Receipts.Add(item.Id, item) };
    }

    public decimal InMonth(int month) => Receipts.Values.Where(r => r.Month == month).Sum(r => r.Amount);

    public IncomeYear Close(int month)
    {
        if (month == ClosedThrough && month > 0) return this;
        if (month != ClosedThrough + 12 || !Enum.IsDefined(Primary))
            throw new InvalidOperationException("须逐年复核。");
        var leader = Receipts.Values.Where(i => i.Month > month - 12 && i.Month <= month && i.Amount > 0)
            .GroupBy(i => i.Source).OrderByDescending(g => g.Sum(i => i.Amount))
            .ThenByDescending(g => g.Key == Primary).ThenBy(g => g.Key)
            .Select(g => (Livelihood?)g.Key).FirstOrDefault();
        return this with { Primary = leader ?? Primary, ClosedThrough = month };
    }
}

public readonly record struct AgeCounts(int Children, int WorkingAge, int Seniors)
{
    public int Total => checked(Children + WorkingAge + Seniors);
    internal bool Valid => Children >= 0 && WorkingAge >= 0 && Seniors >= 0;
}

public readonly record struct CityOrigin(int Human, int Elf, int Demon)
{
    public int Total => checked(Human + Elf + Demon);
    internal bool Valid => Human >= 0 && Elf >= 0 && Demon >= 0;
    internal CityOrigin Apply(CityOrigin other, int sign) => checked(new(Human + sign * other.Human,
        Elf + sign * other.Elf, Demon + sign * other.Demon));
}

/// <summary>年度人口增减。出生、死亡与跨境迁入按来源核对，年内已有记录按同一编号去重。</summary>
public sealed record PopulationEntry(string Id, int Births = 0, AgeCounts Deaths = default,
    int CameOfAge = 0, int Retired = 0, AgeCounts Arrivals = default, CityOrigin OriginChange = default,
    string? From = null, bool Registered = false);

/// <summary>城市两种统计口径分别配平。只到年龄段与辖区族群人数，工资、岗位均不按族群拆分。</summary>
public sealed record ResidentBook
{
    public AgeCounts Ages { get; private init; }
    public CityOrigin Origins { get; private init; }
    public ImmutableDictionary<string, PopulationEntry> Events { get; private init; } =
        ImmutableDictionary<string, PopulationEntry>.Empty;

    public ResidentBook(AgeCounts ages, CityOrigin origins)
    {
        Validate(ages, origins);
        Ages = ages;
        Origins = origins;
    }

    private static void Validate(AgeCounts ages, CityOrigin origins)
    {
        if (!ages.Valid || !origins.Valid || ages.Total != origins.Total)
            throw new ArgumentException("辖区人数未配平。");
    }

    public ResidentBook Apply(PopulationEntry item)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.Id);
        if (Events.TryGetValue(item.Id, out var prior))
            return prior == item ? this : throw new InvalidOperationException("登记号存在冲突。");
        var arrivals = item.Arrivals;
        long[] changes = [item.OriginChange.Human, item.OriginChange.Elf, item.OriginChange.Demon];
        if (item.Births < 0 || item.CameOfAge < 0 || item.Retired < 0 || !item.Deaths.Valid || !arrivals.Valid ||
            item.CameOfAge > Ages.Children - item.Deaths.Children ||
            item.Retired > Ages.WorkingAge - item.Deaths.WorkingAge || item.Deaths.Seniors > Ages.Seniors ||
            changes.Sum(x => Math.Max(x, 0)) > (long)item.Births + arrivals.Total ||
            changes.Sum(x => Math.Max(-x, 0)) > item.Deaths.Total ||
            arrivals.Total > 0 && (string.IsNullOrWhiteSpace(item.From) || !item.Registered))
            throw new ArgumentException("人口变动缺少有效登记。");
        var changed = checked(new AgeCounts(
            Ages.Children - item.Deaths.Children - item.CameOfAge + item.Births + arrivals.Children,
            Ages.WorkingAge - item.Deaths.WorkingAge + item.CameOfAge - item.Retired + arrivals.WorkingAge,
            Ages.Seniors - item.Deaths.Seniors + item.Retired + arrivals.Seniors));
        var origins = Origins.Apply(item.OriginChange, 1);
        Validate(changed, origins);
        return this with { Ages = changed, Origins = origins, Events = Events.Add(item.Id, item) };
    }

    public (ResidentBook Source, ResidentBook Destination) MoveTo(ResidentBook other, Migration flow,
        AgeCounts ages, CityOrigin? recorded = null)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (ReferenceEquals(this, other) || !ages.Valid || ages.Total != flow.Movers || flow.Workers < 0 ||
            flow.Relatives < 0 || flow.Workers > ages.WorkingAge || Ages.Total - ages.Total != flow.SourceAfter ||
            checked(other.Ages.Total + ages.Total) != flow.DestinationAfter)
            throw new ArgumentException("迁居人数与原统计不一致。");
        CityOrigin travel;
        if (recorded.HasValue) travel = recorded.Value;
        else
        {
            var shares = People(flow.Movers, Origins.Human, Origins.Elf, Origins.Demon);
            travel = new(shares[0], shares[1], shares[2]);
        }
        Validate(ages, travel);
        return (Shift(this, -1), Shift(other, 1));

        ResidentBook Shift(ResidentBook book, int sign)
        {
            var after = checked(new AgeCounts(book.Ages.Children + sign * ages.Children,
                book.Ages.WorkingAge + sign * ages.WorkingAge, book.Ages.Seniors + sign * ages.Seniors));
            var origins = book.Origins.Apply(travel, sign);
            Validate(after, origins);
            return book with { Ages = after, Origins = origins };
        }
    }
}
