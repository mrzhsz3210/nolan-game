using System.Collections.Immutable;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Macro;

/// <summary>同城同业里，临工按班、固定合约按薪。只拆既有工日和工资，不另发薪。</summary>
public sealed record PayrollBand(bool Temporary, int Workers, decimal Workdays, decimal Paid)
{
    public decimal DaysEach => Workdays / Workers;
    public decimal MeanPay => Paid / Workers;

    // 试验没有逐人名册。按基期工资份额估人数，临工先排整轮，尾数单记为折合工日。
    // 用于交出一张可核对的班表。另案的仓场班簿有确数，直接读 WorkRoll。
    private static (int Workers, decimal Days) TemporaryRoll(Sector sector)
    {
        if (sector.Jobs < 2 || sector.StandardTemporary + sector.StandardFixed <= 0)
            throw new ArgumentException("Two distinct contract groups are required.");
        var n = Math.Clamp((int)decimal.Round(sector.Jobs * sector.StandardTemporary /
            (sector.StandardTemporary + sector.StandardFixed)), 1, sector.Jobs - 1);
        return (n,decimal.Round(n * sector.HoursRatio * 24, 12));
    }

    public static int NormalCount(Sector sector)
    {
        if (sector.Jobs == 0) return 0;
        var (n,total) = TemporaryRoll(sector);
        // 试算最多排 24 天，临工先排整轮。余数不满一班者不能提前计入满 22 天。
        int normal = (int)decimal.Floor(Math.Clamp(total-21*n,0,n));
        return normal + (sector.HoursRatio*24 >= 22 ? sector.Jobs-n : 0);
    }

    public static ImmutableArray<PayrollBand> From(Sector sector)
    {
        if (sector.Jobs == 0) return [];
        var (n,total) = TemporaryRoll(sector);
        var baseDays = decimal.Floor(total / n);
        var rest = total - baseDays * n;
        var extra = (int)decimal.Floor(rest);
        var fraction = rest - extra;
        int partial = fraction == 0 ? 0 : 1;
        int ordinary = n - extra - partial;
        decimal first = ordinary * baseDays;
        decimal second = extra * (baseDays + 1);
        decimal third = partial == 0 ? 0m : baseDays + fraction;
        var split = Split(sector.TemporaryPay,first,second,third);
        var groups = ImmutableArray.CreateBuilder<PayrollBand>();
        if (ordinary != 0) groups.Add(new(true,ordinary,first,split[0]));
        if (extra != 0) groups.Add(new(true,extra,second,split[1]));
        if (partial != 0) groups.Add(new(true,1,third,split[2]));
        groups.Add(new(false,sector.Jobs-n,sector.Days-total,sector.Payroll-sector.TemporaryPay));
        return groups.ToImmutable();
    }
}

/// <summary>同笔现金的累计进度，单位为洛朗。到站和领款分别凭证，不把应领额当成现金。</summary>
public sealed record ReliefBatch(decimal Eligible, decimal Verified, decimal Approved, decimal Dispatched,
    decimal Arrived, decimal Claimed)
{
    public decimal InTransit => Dispatched - Arrived;
    public decimal Waiting => Arrived - Claimed;
    public decimal Undisbursed => Approved - Dispatched;

    public ReliefBatch Check()
    {
        decimal upper = decimal.MaxValue;
        foreach (var amount in new[]{Eligible,Verified,Approved,Dispatched,Arrived,Claimed})
        {
            if (amount < 0 || amount != Post(amount) || amount > upper)
                throw new ArgumentException("A relief stage has no corresponding earlier funds.");
            upper = amount;
        }
        return this;
    }

    public ReliefBatch Deliver(decimal arrival, decimal pickup)
    {
        Check();
        if (arrival < 0 || pickup < 0) throw new ArgumentOutOfRangeException(nameof(arrival));
        return (this with { Arrived = Arrived + arrival, Claimed = Claimed + pickup }).Check();
    }
}

public sealed record ReceiptCase(string Stage, decimal Wages, ReliefBatch Batch, decimal Sales, decimal Saved,
    decimal Gap, int ShortHomes, decimal NextOrder)
{
    public decimal Income => Wages + Batch.Claimed;
}

public sealed record RegistryCheck(int Eligible, int Listed, int Collected)
{
    public decimal Report => 100m * Collected / Listed;
    public decimal Coverage => 100m * Collected / Eligible;
    public int Unserved => Eligible - Collected;
}

// 独立验收。固定第 06 章乙班表，以同一份已付工资考查现金实际去向。
// 两组分配只供复核，不向正篇追加政策。既有 Spend 会把救济限制到缺口，因此这里按实领现金核算。
public static class ReceiptTest
{
    public static RegistryCheck[] Registers() => [new(1000,950,900),new(1000,800,800)];

    public static ReceiptCase[] Compare()
    {
        var roll = WorkRoll.Assign(100,20,400,80,1m);
        var approved = new ReliefBatch(80,80,80,0,0,0).Check();
        var sent = (approved with { Dispatched = 80 }).Check();
        var arrived = sent.Deliver(80,0);
        var first = arrived.Deliver(0,40);
        var full = first.Deliver(0,40);
        return [
            Close("已批准，钱未出库",approved),
            Close("国库已付，尚在路上",sent),
            Close("地方收讫，尚未领走",arrived),
            Close("十户各领四洛朗",first),
            Close("二十户各领四洛朗",full),
            Close("另案 · 百户各领八十赫勒",full,true)
        ];

        ReceiptCase Close(string stage, ReliefBatch cash, bool all = false)
        {
            int shortHomes = 0;
            decimal paid = 0, sales = 0, saved = 0, missing = 0;
            foreach (var g in roll.Groups)
            {
                decimal wage = g.Days * g.DailyPay;
                for (int i = 0; i < g.Homes; i++)
                {
                    decimal grant = all ? cash.Claimed / roll.Jobs :
                        Math.Min(Math.Max(0,24-wage),cash.Claimed-paid);
                    decimal wallet = wage + grant;
                    paid += grant;
                    sales += Math.Min(24,wallet);
                    saved += Math.Max(0,wallet-24);
                    missing += Math.Max(0,24-wallet);
                    if (wallet < 24) shortHomes++;
                }
            }
            if (paid != cash.Claimed || sales + saved != roll.Wages + paid || sales + missing != 2400)
                throw new InvalidOperationException("Cash or receipt mismatch.");
            var p = new Purchase("白榆",1,Counter.Goods,100,sales,sales,0,0,missing,0);
            var shop = new Shop("白榆",Counter.Goods).Close(p,1);
            return new(stage,roll.Wages,cash,sales,saved,missing,shortHomes,shop.Funded);
        }
    }
}
