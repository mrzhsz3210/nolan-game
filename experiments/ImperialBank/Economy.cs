using System.Collections.Immutable;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace ImperialBank;

/// <summary>独立的企业票据，仅用公开的承销回单。不会把企业债务写进国库。</summary>
internal sealed record Refinancing(decimal Policy, decimal Quote, decimal Accepted, decimal CashPrincipal,
    decimal Cash, decimal Interest, BondSeries NewNote, BondSeries Existing)
{
    internal const int Due = 120_000, OpeningCash = 40_000;
    internal static BondSeries Old => Note("warehouse", Due, .06m, 33);
    internal static BondSeries Fixed => Note("lease", 40_000, .054m, 45);
    private static BondSeries Note(string id, int principal, decimal rate, int end) =>
        new(id, "warehouse-firm", "loran", end == 33 ? Maturity.Short : Maturity.Medium, principal, rate, 21, end, [principal, 0, 0, 0, 0, 0]);

    internal static Refinancing Sign(int direction)
    {
        if (direction is < -1 or > 1) throw new InvalidOperationException("仅可调整半个百分点。");
        var policy = .03m + .005m * direction;
        var rate = new CreditReview(CreditStanding.Normal).Rate(Borrower.Business, Maturity.Short, policy)!.Value;
        // 认购书按票面利率分档。余款只能动用本商号实有现金，原有长约继续计息。
        var accepted = rate >= .065m ? 120_000 : rate >= .060m ? 110_000 : 90_000;
        var sepInterest = Old.Interest(1, 1).Posted + Fixed.Interest(1, 1).Posted;
        var deal = Old.Rollover(33, OpeningCash - sepInterest, accepted, rate, 12);
        if (deal.Unpaid != null || deal.New == null || deal.New.Principal + deal.CashPaid != Due)
            throw new InvalidOperationException("存在未偿本金。");
        return new(policy, rate, accepted, deal.CashPaid, OpeningCash - sepInterest - deal.CashPaid,
            sepInterest, deal.New, Fixed);
    }

    public decimal NewInterest => NewNote.Interest(1, 1).Posted;
    public decimal OldInterest => Existing.Interest(1, 1).Posted;
    internal Refinancing Advance()
    {
        var cost = NewInterest + OldInterest;
        if (cost > Cash) throw new InvalidOperationException("商号备付不够。");
        return this with { Cash = Cash - cost, Interest = cost };
    }
}

internal sealed record MerchantClose(ImmutableArray<decimal> Held, decimal Sales, decimal Funded, decimal PriceGap,
    decimal EarlierPay, decimal FollowingPay, decimal FollowingDays)
{
    public decimal Frozen => Held.Sum();
}

/// <summary>两个独立年代。按月重用原模型。只在 1033 年九月的实际截单时替换补单信号。</summary>
internal static class Economy
{
    public static readonly Appropriation Suggested = new(2, 2);
    private static readonly Lazy<ImmutableArray<State>> Summer = new(() => Through(Story.Autumn, 32));
    private static readonly Lazy<ImmutableArray<State>> BeforeRun = new(() => Through(Story.Quiet, 68));

    private static ImmutableArray<State> Through(Story scenario, int through)
    {
        var model = new Empire(new(scenario, Policy.Wait, FinanceMode.Managed));
        var ledger = ImmutableArray.CreateBuilder<State>(through);
        var now = model.Open();
        for (var month = 1; month <= through; month++)
        {
            now = model.Next(now);
            ledger.Add(now);
        }
        return ledger.MoveToImmutable();
    }

    public static ImmutableArray<State> Prior(bool ordinary) => ordinary ? Summer.Value : BeforeRun.Value;

    public static Appropriation Draft(FinanceMode mode, int? a, int? b) => mode switch
    {
        FinanceMode.Managed when a == null && b == null => Suggested,
        FinanceMode.Guided when b == null => a switch
        {
            0 => Suggested, 1 => new(4, 1), 2 => new(1, 4), 3 => new(1, 1),
            _ => throw new InvalidOperationException("请选择现有的方向。")
        },
        FinanceMode.Manual when a is >= 0 and <= 6 && b is >= 0 and <= 6 && a + b <= 6 => new(a.Value, b.Value),
        _ => throw new InvalidOperationException("三项安排须在 6 万洛朗授权以内。")
    };

    public static State Next(State state, FinanceMode mode, Appropriation? draft = null)
    {
        // 试验分支的首笔可选支出在第 33 月。换档只动后续办理人，前账原样带入。
        var plan = state.Trial with { Mode = mode, Draft = draft };
        return new Empire(plan).Next(state with { Trial = plan });
    }

    internal static (State Closed, State Following, MerchantClose Report) Cutoff(State last, Clearing cash, FinanceMode mode)
    {
        if (last.Month != 68 || last.Trial.Story != Story.Quiet) throw new InvalidOperationException("截单月份不符。");
        var sep = Next(last, mode);
        var town = sep.At("白榆");
        var originals = town.Counters;
        // 取九月已成交中的十万营业款。结算行的冻结款只限制预付能力，顾客没有欠商户第二笔钱。
        int[] mix = [3, 0, 0, 4, 3];
        var held = Split(cash.BlockedSales, mix.Select(x => (decimal)x).ToArray());
        var due = Split(100_000, mix.Select(x => (decimal)x).ToArray());
        var costs = town.Prices;
        decimal[] price = [costs.Food, costs.Housing, costs.Heating, costs.Clothing, costs.Services];
        var adjusted = ImmutableArray.CreateBuilder<Reorder>(5);
        for (var i = 0; i < originals.Length; i++)
        {
            var row = originals[i];
            if (due[i] > row.Collected || held[i] > due[i])
                throw new InvalidOperationException("被冻结的金额超出原始回单。");
            var usable = (row.Collected - held[i]) * 100 / price[i];
            adjusted.Add(row with { Funded = Math.Min(usable, row.RealSales) });
        }
        var counters = adjusted.MoveToImmutable();
        var feedback = sep.Trial.Feedback;
        var wanted = counters.Sum(x => x.RealSales + x.CannotAfford);
        var signal = wanted == 0 ? 1 : 1 - feedback * (1 - counters.Sum(x => x.Funded) / wanted);
        var revised = town with
        {
            Counters = counters, NextOrder = signal, GoodsOrder = counters[(int)Counter.Goods].Signal(feedback),
            FoodOrder = counters[(int)Counter.Food].Signal(feedback),
            ServiceOrder = counters[(int)Counter.Services].Signal(feedback)
        };
        var closed = sep with { Cities = sep.Cities.Replace(town, revised) };
        var oct = Next(closed, mode);
        static Sector Service(City city) => city.Sectors.Single(s => s.Branch == Industry.HouseholdServices);
        var service = Service(oct.At("白榆"));
        return (closed, oct, new(held, town.Retail, counters.Sum(q => q.Funded), town.MissingGoods,
            Service(town).TemporaryPay, service.TemporaryPay, service.Days));
    }
}
