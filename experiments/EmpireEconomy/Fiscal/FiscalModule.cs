using Nolan.Core.Winter.Economy;

namespace Nolan.EmpireEconomy;

/// <summary>期初提出资金与实物需求，期末按国库、市库、银行和供货方的真实收付结账。</summary>
public sealed partial class FiscalModule : IModule
{
    // decimal 的负零数值等于 0，但通用 ThrowIfNegative 会检查符号位。仅归一零，不掩盖真赤字。
    private static decimal Zero(decimal x) => x == 0m ? 0m : x;
    private static decimal Round(decimal x) => Zero(Book.Round(x));
    private static System.Collections.Immutable.ImmutableArray<decimal> Divide(decimal amount, params decimal[] weights)
    {
        if (weights.Any(decimal.IsNegative)) weights = weights.Select(Zero).ToArray();
        return Settlement.Split(Zero(amount), weights);
    }

    // 所有私有滚动量均在 Book.Extra。这个视图只在一次调用内使用。
    private sealed class Fund(Book book, Town? city = null)
    {
        public Book B => book;
        public Town? City => city;
        public string Account { get; } = city == null ? Acct.Central : Acct.Local(city.Id);
        private readonly string prefix = city == null ? "Fiscal.C." : $"Fiscal.{city.Id}.";
        public decimal this[string key]
        {
            get => Zero(book.Get(prefix + key));
            set => book.Set(prefix + key, Zero(value));
        }
        public void Remove(string key) => book.Extra.Remove(prefix + key);
        public decimal Cash => Zero(book.Balance(Account));
        public decimal Free => Zero(Cash - this["Restricted"]);
        public decimal Spendable => Math.Max(0, Free - this["SetAside"]);
        public decimal WelfareCash => Spendable + this["Restricted"];
        public decimal Debt => Zero(city?.LocalDebt ?? book.State.PublicDebt);
        public decimal Limit => city?.LocalLimit ?? book.State.PublicLimit;
        public decimal Borrowed => city?.LocalBorrowed ?? book.State.Borrowed;
        public decimal Need => city?.LocalBorrowNeed ?? book.State.BorrowNeed;
        public void Note(string message) => book.Note(city?.Id ?? -1, -1, "Fiscal", message);
    }

    public void Step(Book b, Phase phase)
    {
        if (phase is not (Phase.Init or Phase.FiscalOpen or Phase.FiscalClose)) return;
        if (phase == Phase.Init)
        {
            if (b.Month != 0) throw new InvalidOperationException("不能用期初覆盖在办财政。");
            if (b.Extra.ContainsKey("Fiscal.Closed")) return;
            StartDebt(new(b));
            foreach (var city in b.Cities) StartDebt(new(b, city));
            b.Set("Fiscal.Closed", 0);
            return;
        }

        var closed = b.Get("Fiscal.Closed", -1);
        if (closed == b.Month && closed > 0) return;
        if (b.Month < 1 || closed != b.Month - 1) throw new InvalidOperationException("财政期号不连续。");
        var central = new Fund(b);
        var towns = b.Cities.Select(t => new Fund(b, t)).ToArray();
        if (phase == Phase.FiscalOpen)
        {
            if (b.Get("Fiscal.Opened") == b.Month) return;
            foreach (var town in towns) PrepareLevy(town);
            PrepareBudget(central);
            foreach (var town in towns) PrepareBudget(town);
            PlanOrders(b, central, towns);
            b.Set("Fiscal.Opened", b.Month);
            return;
        }

        if (b.Get("Fiscal.Opened") != b.Month) throw new InvalidOperationException("未编本期财政计划。");
        AcceptLoan(central);
        foreach (var town in towns)
        {
            AcceptLoan(town);
            Collect(town);
            Remit(town, central);
        }
        CollectCentral(b);
        b.State.Revenue = b.State.ExternalRevenue + towns.Sum(g => g.City!.Remitted);
        foreach (var g in towns) CutOff(g);
        Deliver(b, central, towns);
        foreach (var town in towns) CloseBudget(town);
        CloseBudget(central);
        b.Set("Fiscal.Closed", b.Month);
    }

    private static decimal MonthPart(decimal annual, int month) =>
        Round(annual * month / 12) - Round(annual * (month - 1) / 12);

    private static void PrepareBudget(Fund g)
    {
        var b = g.B;
        int m = b.Calendar;
        if (m == 1)
        {
            // 开局各市经常预算含存量息。以后使用上年决算逐步调整，保留固定服务支出。
            if (g.City is { } t)
            {
                decimal initial = t.BaseRevenue - TaxSchedule.Old.Assess(Zero(t.BaseRevenue));
                g["Budget"] = b.Month == 1 ? initial :
                    Round(.65m * initial + .35m * (t.LastRevenue - g["Assessed"]));
                g["Social"] = Round(g["Budget"] * .05m);
                g["CouponRoom"] = Round(t.BaseRevenue * .01m);
            }
            else
            {
                // 试行年度决议：只从上年确有的民生结余中安排，先保留一季，最多授权半年常规民生额。
                g["WinterAuthority"] = Math.Clamp(g["Restricted"] - 1_271_000m, 0, 2_542_000m);
                g["Budget"] = 8_000_000m + g["WinterAuthority"];
                g["Social"] = 5_084_000m + g["WinterAuthority"];
                g["CouponRoom"] = 100_000m;
                g["Advance"] = 0; // 先垫付当年民生。往年未用的专款仍受限制。
            }
            g["SpentYtd"] = g["InterestYtd"] = g["SocialYtd"] = g["Excess"] = 0;
        }

        Service(g);
        decimal social = MonthPart(g["Social"] - g["WinterAuthority"], m);
        // 另核一、二月两批现金冬赈。以尚在专户的现金为限，不把额度计为收入。
        decimal winter = m <= 2 ? Settlement.Period(g["WinterAuthority"], m, 2) : 0;
        g["WinterPlan"] = Math.Min(g["Restricted"], Round(winter * Math.Min(1, b.Active ? b.Policy.Aid : 1)));
        social += g["WinterPlan"];
        decimal ordinary = MonthPart(g["Budget"] - g["Social"] - g["CouponRoom"], m);
        // 实际利息占用利息预留，超额先缓办未签约普通项目，不重复扣一份基准利息。
        decimal gap = g["Excess"] + g["InterestPaid"] - MonthPart(g["CouponRoom"], m);
        decimal pause = Math.Clamp(gap, 0, ordinary);
        g["Excess"] = gap - pause;
        decimal room = Math.Max(0, g["Budget"] - g["SpentYtd"]);
        g["SocialPlan"] = Math.Min(social, room);
        g["OrdinaryPlan"] = Math.Min(ordinary - pause, room - g["SocialPlan"]);
        g["Planned"] = g["SocialPlan"] + g["OrdinaryPlan"];
        RequestLoan(g);
    }

    private static void CloseBudget(Fund g)
    {
        decimal paid = g["Bought"] + g["Granted"];
        g["SpentYtd"] += paid;
        g["Unfilled"] = g["Planned"] - paid;
        g["Revenue"] = g.City?.Revenue ?? g.B.State.Revenue;
        g["Unassigned"] = g["AidCap"] - g["ApprovedAid"];
        if (g.Free < 0 || g["Unfilled"] < 0 || g["SocialYtd"] > g["Social"] ||
            g.Debt != g["Performing"] + g["PrincipalDue"] ||
            g["Unfilled"] != g["Unavailable"] + g["NoFunds"] + g["Unassigned"] ||
            g.Cash != g["StartCash"] + g["Revenue"] + g.Borrowed - (g.City?.Remitted ?? 0)
                - g["PrincipalPaid"] - g["InterestPaid"] - paid)
            throw new InvalidOperationException($"财政收支不平，{g.Account} 第 {g.B.Month} 月。");
        ReviewCredit(g);
    }
}
