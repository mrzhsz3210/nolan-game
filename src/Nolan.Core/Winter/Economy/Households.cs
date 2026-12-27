using System.Collections.Immutable;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

public enum Workload { LongUnderemployment, Reduced, Normal, Overworked }

public sealed record WageGroup(int Homes, int Days, decimal DailyPay)
{
    public decimal Pay => Homes * Days * DailyPay;
    public Workload Classify(int previousDays, bool overload = false) =>
        overload || Days > 26 ? Workload.Overworked :
        Days < 12 && previousDays < 12 ? Workload.LongUnderemployment :
        Days < 22 ? Workload.Reduced : Workload.Normal;
}

/// <summary>临时工按实际整班计薪。先在取得班次的一组内排满整轮，再把余班各排给一人。</summary>
public sealed record WorkRoll(ImmutableArray<WageGroup> Groups)
{
    public int Jobs => Groups.Sum(x => x.Homes);
    public int Days => Groups.Sum(x => x.Homes * x.Days);
    public decimal Wages => Groups.Sum(x => x.Pay);

    public static WorkRoll Assign(int workers, int regularDays, int extraDays, int eligible, decimal dailyPay)
    {
        if (workers < 1 || eligible < 1 || eligible > workers)
            throw new ArgumentOutOfRangeException(nameof(eligible));
        ArgumentOutOfRangeException.ThrowIfNegative(regularDays);
        ArgumentOutOfRangeException.ThrowIfNegative(extraDays);
        Amounts(dailyPay);
        int days = checked(regularDays + extraDays / eligible);
        int plusOne = extraDays % eligible;
        var groups = ImmutableArray.CreateBuilder<WageGroup>();
        if (plusOne > 0) groups.Add(new(plusOne, checked(days + 1), dailyPay));
        groups.Add(new(eligible - plusOne, days, dailyPay));
        if (workers > eligible && extraDays > 0) groups.Add(new(workers - eligible, regularDays, dailyPay));
        if (workers > eligible && extraDays == 0) groups[0] = new(workers, regularDays, dailyPay);
        return new(groups.ToImmutable());
    }

    public Spending Spend(decimal needs, decimal creditPerHome, decimal savingsPerHome = 0,
        decimal grantPerHome = 0, decimal goodsPerHome = 0)
    {
        Amounts(needs, creditPerHome, savingsPerHome, grantPerHome, goodsPerHome);
        int shortHomes = 0;
        decimal deficit = 0, cash = 0, onCredit = 0, addedSavings = 0, withdrawals = 0, benefits = 0, unmet = 0;
        foreach (var group in Groups)
        {
            var pay = group.DailyPay * group.Days;
            var required = Math.Max(0, needs - goodsPerHome);
            var afterIncome = Math.Max(0, required - pay);
            var savings = Math.Min(savingsPerHome, afterIncome);
            var grant = Math.Min(grantPerHome, afterIncome - savings);
            var gap = afterIncome - savings - grant;
            var borrowed = Math.Min(gap, creditPerHome);
            if (gap > 0) shortHomes += group.Homes;
            deficit += gap * group.Homes;
            cash += (required - gap) * group.Homes;
            onCredit += borrowed * group.Homes;
            addedSavings += Math.Max(0, pay - required) * group.Homes;
            withdrawals += savings * group.Homes;
            benefits += (grant + Math.Min(goodsPerHome, needs)) * group.Homes;
            unmet += (gap - borrowed) * group.Homes;
        }
        return new(shortHomes, deficit, cash, onCredit, addedSavings, withdrawals, benefits, unmet);
    }
}

public readonly record struct Spending(int ShortHomes, decimal Deficit, decimal Receipts, decimal OnCredit,
    decimal AddedSavings, decimal Withdrawals, decimal Benefits, decimal Unmet)
{
    public decimal Sales => Receipts + OnCredit;

    /// <summary>赊销计入消费数量，偿还旧账只增加下月可用周转金。价格指数以 100 为基期。</summary>
    public decimal NextOrder(decimal prices, decimal procurementShare, decimal otherFunds = 0,
        decimal repaid = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prices);
        Amounts(otherFunds, repaid);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(repaid, OnCredit);
        var desired = Sales * Fraction(procurementShare);
        return Post(Math.Min(desired, Receipts + repaid + otherFunds) * 100m / prices);
    }
}

public readonly record struct Production(decimal Amount, decimal Delivered, decimal Collected, decimal Inputs,
    int Workdays, decimal Payroll)
{
    public decimal Receivable => Delivered - Collected;
    public decimal Backlog => Amount - Delivered;
    public decimal AddedValue => Delivered - Inputs;
    public decimal Residual => AddedValue - Payroll;

    public static Production Supply(decimal order, decimal inputs, decimal outputPerDay, decimal payPerDay,
        int daysAvailable, decimal equipment, decimal availableMaterial, decimal transport, decimal funded,
        decimal prepaid = 0)
    {
        Amounts(order, inputs, payPerDay, prepaid);
        ArgumentOutOfRangeException.ThrowIfNegative(daysAvailable);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputPerDay);
        var capacity = Math.Min(daysAvailable * outputPerDay, Math.Min(Nonnegative(equipment),
            Math.Min(Nonnegative(availableMaterial), Math.Min(Nonnegative(transport), Nonnegative(funded)))));
        var done = Math.Min(order, decimal.Floor(capacity * 100m) / 100m);
        int days = (int)decimal.Ceiling(done / outputPerDay);
        var used = order == 0 ? 0 : Post(inputs * done / order);
        return new(order, done, Math.Min(done, prepaid), used, days, days * payPerDay);
    }
}
