using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Linked;

/// <summary>两城各自带入上月结账状态。静态数据仅用于开局和外地常量，不存运行进度。</summary>
public static partial class FirmEngine
{
    private const int WorkMonth = 24;
    private const int LastMonth = 24;
    private const int CategoryCount = 5;
    private static readonly Plan Baseline = new(Story.Quiet, Policy.Wait, FinanceMode.Managed);
    private static readonly State Reference = new Empire(Baseline).Open();
    private static readonly Roster Mill = MakeRoster(Sites.ElmCity);
    private static readonly Roster Factory = MakeRoster(Sites.ForgeCity);

    private static int Target(string city) => city switch
    {
        Sites.ElmCity => (int)Industry.Milling - 1,
        Sites.ForgeCity => (int)Industry.Machinery - 1,
        _ => throw new ArgumentException("Unknown city.", nameof(city))
    };

    public static FirmState Open(string city)
    {
        _ = Target(city);
        return new(0, Reference.At(city), 0);
    }

    public static Roster GetRoster(string city) => city switch
    {
        Sites.ElmCity => Mill,
        Sites.ForgeCity => Factory,
        _ => throw new ArgumentException("Unknown city.", nameof(city))
    };

    private static Roster MakeRoster(string name)
    {
        var sector = Supply(Reference.At(name), 1, 0).Sectors[Target(name)];
        int count = PayrollBand.From(sector).Where(x => x.Temporary).Sum(x => x.Workers);
        return new(name, count, (int)decimal.Round(count / 5m), sector.StandardTemporary);
    }

    // 原市场只需外地的常态订货比例。将本城上月状态直接带入，不推进或加总其他城市。
    // 粮食按可供比例传入：供给单位归一到 1，缺货不再记作农业减产或额外停工。
    private static City Supply(City old, int month, decimal foodLoss)
    {
        var pulse = new Pulse(month, false, 0, 0, 0, 0, null, 0, 0);
        var grain = new FoodBalance(old.Name, 1, 1-foodLoss, 1-foodLoss, 0, 0, 0, foodLoss, 0);
        return Market.Produce(old, Reference, pulse, grain);
    }

    private static int CalendarMonth(int period) => (period - 1) % 12 + 1;

    private static void CheckStart(FirmState start, Directive d)
    {
        if (start.Month is < 0 or >= LastMonth || d.Month != start.Month + 1 || start.City.Name != d.City)
            throw new ArgumentException("A directive must apply to this city and its next month.");
        if (d.OffDays is < 0 or > WorkMonth || d.FoodLoss is < 0 or > 1 || d.ExtraFoodShare < 0 || d.ExtraFoodShare > 1 - d.FoodLoss ||
            d.WageFactor <= 0 || d.Defer is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(d));
        Elm.Ledger.Check(start.Payable, d.Relief.Heavy, d.Relief.Other, d.Mutual.Heavy, d.Mutual.Other);
        var city = start.City;
        if (city.Deposits.Length != 32 || city.Deposits.Sum() != city.Savings ||
            city.Counters.Length != (start.Month == 0 ? 0 : CategoryCount) ||
            city.Sectors.Length != (start.Month == 0 ? 0 : 16) ||
            start.Month == 0 && start.Payable != 0)
            throw new ArgumentException("Incomplete firm opening.");
        for (int k = 0; k < city.Counters.Length; k++)
        {
            var shop = city.Counters[k].Next;
            if (shop.Month != start.Month || shop.City != city.Name || shop.Category != (Counter)k)
                throw new ArgumentException("Wrong counter history.");
        }
    }

    public static Output Produce(FirmState previous, Directive policy)
    {
        CheckStart(previous, policy);
        var roster = GetRoster(policy.City);
        int index = Target(policy.City);
        var city = Supply(previous.City, policy.Month, policy.CommonFoodLoss);
        var before = city.Sectors[index];
        var casual = PayrollBand.From(before).Where(x => x.Temporary).ToArray();
        if (casual.Sum(x => x.Workers) != roster.Workers)
            throw new InvalidOperationException("The contract requires the opening workforce.");

        // OffDays 已合并减班与停工。只能失去原本排到的班，固定工继续按原合约出勤、领薪。
        decimal scheduled = casual.Sum(x => x.Workdays);
        decimal lost = Math.Min(scheduled, roster.Workers * policy.OffDays);
        decimal actual = scheduled - lost;
        decimal ratio = actual / (roster.Workers * WorkMonth);
        decimal earned = Post(before.StandardTemporary * ratio * policy.WageFactor);
        decimal deferred = Post(earned * policy.Defer);
        decimal received = earned - deferred + previous.Payable;
        var sector = Adjust(before, previous.City, city, policy.Month, ratio, lost, earned);
        decimal lostOutput = before.Value - sector.Value;
        int full = PayrollBand.From(sector).Where(x => x.DaysEach >= 22).Sum(x => x.Workers);
        var produced = city with
        {
            Sectors = city.Sectors.SetItem(index, sector),
            Real = city.Real - lostOutput,
            Nominal = city.Nominal + sector.Nominal - before.Nominal,
            WorkingDays = city.WorkingDays - lost,
            LocalLoss = city.LocalLoss + lost / (WorkMonth * city.Jobs),
            Normal = (decimal.Round(city.Normal * city.Jobs) - PayrollBand.NormalCount(before) + full) / city.Jobs,
            WageIndex = policy.WageFactor * 100,
            TempDays = actual / roster.Workers
        };
        var input = Offer(roster, policy, produced, actual, received, sector.StandardTemporary);
        return new(previous, produced, input, earned, deferred, previous.Payable, lost, lostOutput);
    }

    private static Sector Adjust(Sector before, City old, City city, int period, decimal temporaryRatio,
        decimal lostDays, decimal earned)
    {
        // 生产账按应付计成本。补旧欠和本期延付只改变企业欠薪与居民手头现金。
        var current = before with
        {
            TemporaryPay = earned,
            Payroll = before.Payroll - before.TemporaryPay + earned,
            Days = before.Days - lostDays,
            HoursRatio = temporaryRatio
        };
        if (lostDays == 0) return current;

        // 试排假设两类工种每工日产能相等。交货按全行业可用工日，HoursRatio 留给临工班表。
        // 两个目标行业都按原工业口径，以原有效出厂价、新投入价计算，产出与中间投入分别折算。
        int j = (int)before.Branch - 1;
        decimal delivered = before.Delivered - before.Capacity * lostDays / (before.Jobs * WorkMonth);
        decimal value = Post(Period(old.Seed.Potential[j], CalendarMonth(period)) * delivered);
        decimal baseInputs = Post(value * .5m);
        decimal tag = old.Prices.Clothing;
        decimal inputPrice = city.Inputs.InputCost(before.Branch);
        decimal revenue = (value + baseInputs) * tag / 100;
        decimal used = baseInputs * inputPrice / 100;
        return current with
        {
            Delivered = delivered, Revenue = Post(revenue), Inputs = Post(used),
            Nominal = Post(revenue) - Post(used),
            Value = Post(Prices.RealValueAdded(revenue, used, tag, inputPrice))
        };
    }

    private static HomeInput Offer(Roster roster, Directive policy, City city, decimal days,
        decimal cash, decimal standard)
    {
        // 按原 Households 同一组同一篮子给出可购上限。先分摊在架部分，再把食品短缺补回需要。
        var b = city.Prices;
        var w = Basket.Weights(Livelihood.IndustrialWorker);
        decimal need = Post(standard * b.Index(w) / 100);
        decimal missing = Math.Min(need, Post(standard * w.Food * b.Food * policy.FoodLoss / 10000));
        var shelf = Split(need - missing, w.Food * b.Food * (1 - policy.FoodLoss), w.Housing * b.Housing,
            w.Heating * b.Heating, w.Clothing * b.Clothing, w.Services * b.Services).ToArray();
        decimal[] needs = [.. shelf];
        needs[0] += missing;
        return new(roster, policy, days, cash, needs, shelf, [b.Food,b.Housing,b.Heating,b.Clothing,b.Services]);
    }
}
