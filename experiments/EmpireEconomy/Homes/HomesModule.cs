namespace Nolan.EmpireEconomy;

/// <summary>五类统计家庭，一份城市现金账。跨月只读写 Book；柜台和家庭子账不能再次付款。</summary>
public sealed partial class HomesModule : IModule
{
    private const int Groups = 5, Goods = 5;
    private const int Heavy = 0, Casual = 1, Farmer = 2, Regular = 3, Professional = 4;
    private const int Machine = 6;
    private static string Key(int c) => $"Homes.{c}.";
    private static decimal R(decimal x) => Book.Round(x);

    private sealed class Family(int index, string prefix)
    {
        internal readonly int Index = index;
        internal readonly string Key = prefix + $"g{index}.";
        internal decimal Base, Jobs, Pay, Cash, Deposit, Dues, Relief, Mutual, Offer;
        internal decimal Need, Outlay, Credit, Repaid, MoneyGap, StockGap;
        internal readonly decimal[] Debt = new decimal[Goods];
        internal readonly decimal[] Bills = new decimal[Goods];

        internal void Load(Book b)
        {
            Cash = b.Get(Key + "cash");
            Deposit = b.Get(Key + "deposit");
            Offer = b.Get(Key + "offer");
            for (int k = 0; k < Goods; k++) Debt[k] = b.Get(Key + $"debt{k}");
        }

        internal void SaveFunds(Book b)
        {
            b.Set(Key + "cash", Cash);
            b.Set(Key + "deposit", Deposit);
        }

        internal void Save(Book b)
        {
            SaveFunds(b);
            b.Set(Key + "offer", Offer);
            b.Set(Key + "pay", Pay);
            b.Set(Key + "jobs", Jobs);
            b.Set(Key + "dues", Dues);
            b.Set(Key + "relief", Relief);
            b.Set(Key + "mutual", Mutual);
            b.Set(Key + "need", Need);
            b.Set(Key + "cashSpent", Outlay);
            b.Set(Key + "credit", Credit);
            b.Set(Key + "repayment", Repaid);
            b.Set(Key + "moneyGap", MoneyGap);
            b.Set(Key + "stockGap", StockGap);
            for (int k = 0; k < Goods; k++) b.Set(Key + $"debt{k}", Debt[k]);
        }
    }

    public void Step(Book b, Phase phase)
    {
        if (phase == Phase.Init)
        {
            Ensure(b.Month == 0 && b.Get("Homes.ready") == 0, "重复初始化");
            foreach (var city in b.Cities) Seed(b, city);
            b.Set("Homes.ready", 1);
            return;
        }
        if (phase is not (Phase.HomeOpen or Phase.HomeClose or Phase.Migrate)) return;
        int leg = phase switch { Phase.HomeOpen => 0, Phase.HomeClose => 1, _ => 2 };
        Ensure(b.Get("Homes.ready") == 1 && b.Month > 0 &&
            b.Get("Homes.step") == 3 * (b.Month - 1) + leg, "家庭结算期次或顺序错误");
        if (phase == Phase.HomeOpen)
        {
            foreach (var c in b.Cities)
                foreach (var f in c.Firms)
                    f.Stop = b.Target(c.Id) && f.K == Machine && f.Jobs > 0 ? b.Policy.Strike : 0;
        }
        else if (phase == Phase.HomeClose)
        {
            // 各地基本采购先完成，再用余钱改善生活。每月轮换先后，避免首城长期抢占稀缺货源。
            var batches = new Batch[b.Cities.Length];
            for (int i = 0; i < batches.Length; i++)
                batches[i] = Basics(b, b.Cities[(b.Month - 1 + i) % batches.Length]);
            foreach (var batch in batches) Close(b, batch);
        }
        else
        {
            foreach (var c in b.Cities) SettleDeposits(b, c);
            Move(b);
        }
        b.Set("Homes.step", 3 * (b.Month - 1) + leg + 1);
    }

    private static Family[] Rows(Book b, Town c)
    {
        var prefix = Key(c.Id);
        var families = new Family[Groups];
        for (int i = 0; i < Groups; i++)
        {
            families[i] = new Family(i, prefix);
            families[i].Load(b);
        }
        return families;
    }

    private static void Seed(Book b, Town c)
    {
        var rows = Rows(b, c);
        Payroll(b, c, rows, false);
        var weights = rows.Select(x => x.Base).ToArray();
        if (weights.Sum() == 0) weights[Regular] = 1;
        var cash = Divide(b.Balance(Acct.Home(c.Id)), weights);
        var deposit = Divide(c.Deposit, weights);
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i].Cash = cash[i];
            rows[i].Deposit = deposit[i];
            rows[i].SaveFunds(b);
        }
        Ensure(c.TradeDebt == 0, "初始应收缺少对应家庭");
        b.Set(Key(c.Id) + "housing", decimal.Floor(c.BaseResidents * 1.05m));
        b.Set(Key(c.Id) + "reserve", b.Balance(Acct.Union(c.Id)));
    }

    // 赫勒先向下取整，余数最大的组优先补齐。等余数按组序，不把尾差塞给零权重户。
    private static decimal[] Divide(decimal money, decimal[] weights)
    {
        var values = new decimal[weights.Length];
        if (money == 0) return values;
        decimal total = weights.Sum();
        Ensure(total > 0 && money >= 0 && money == R(money), "无法分摊的金额");
        Span<decimal> remainder = stackalloc decimal[weights.Length];
        decimal cents = money * 100;
        for (int i = 0; i < weights.Length; i++)
        {
            Ensure(weights[i] >= 0, "负权重");
            decimal exact = money * 100 * weights[i] / total;
            decimal floor = decimal.Floor(exact);
            values[i] = floor / 100;
            remainder[i] = exact - floor;
            cents -= floor;
        }
        for (; cents > 0; cents--)
        {
            int best = 0;
            for (int i = 1; i < weights.Length; i++)
                if (remainder[i] > remainder[best]) best = i;
            Ensure(remainder[best] > 0, "分摊尾差失配");
            values[best] += .01m;
            remainder[best] = -1;
        }
        return values;
    }

    private static void Ensure(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Homes — " + message);
    }
}
