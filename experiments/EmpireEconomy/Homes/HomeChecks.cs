namespace Nolan.EmpireEconomy;

public sealed partial class HomesModule
{
    /// <summary>只用共同合同建立可手算的小样本，联合市场、银行和全国长测再由主程序检验。</summary>
    public void Check()
    {
        CounterExamples();
        PayrollExamples();
        ReducedShifts();
        TravelExamples();
        UpgradeExamples();
        AccountExamples();
        Ensure(Divide(.01m, [0, 1, 1]).SequenceEqual([0m, .01m, 0m]), "分配最后一赫勒");
    }

    private static Town SampleTown(int id)
    {
        var c = new Town { Id = id, BaseResidents = 1000, Residents = 1000, Jobless = 18,
            Firms = Enumerable.Range(0, 16).Select(k => new Firm { C = id, K = k, Price = 1 }).ToArray() };
        var f = c.Firms[Machine];
        f.BaseJobs = f.Jobs = f.JobsWanted = 100;
        f.BaseWage = 24;
        f.TempShare = .4m;
        f.Licensed = 5;
        f.Trainees = 2;
        return c;
    }

    private static void CounterExamples()
    {
        // 第 06 章百户。一个小柜台替身仅验证付款分录与货款上限，实际库存由共同市场核查。
        static (Book B, Town C, Family[] Rows) Hundred(decimal equal, decimal verified, decimal floatCash,
            bool empty = false)
        {
            var c = SampleTown(0);
            var b = new Book { Month = 1, Cities = [c] };
            var rows = Rows(b, c);
            for (int i = 0; i <= 1; i++)
            {
                var g = rows[i];
                int n = i == 0 ? 20 : 80;
                g.Jobs = n;
                g.Need = n * 24;
                g.Cash = n * ((i == 0 ? 20 + verified : 25) + equal);
                for (int k = 0; k < Goods; k++)
                    g.Bills[k] = n * (k switch { 0 => 9, 1 => 7, 2 => 5, 3 => 2, _ => 1 });
            }
            c.Need = 2400;
            b.Cash[Acct.Home(0)] = rows.Sum(x => x.Cash);
            b.Cash[Acct.Shop(0)] = floatCash;
            b.Market = (buyer, city, k, offer, reason) =>
            {
                decimal paid = empty ? 0 : b.Pay(buyer, Acct.Firm(city, k), offer, reason);
                return new(offer, paid, paid);
            };
            Shop(b, c, rows);
            return (b, c, rows);
        }

        var noTab = Hundred(0, 0, 0);
        var even = Hundred(.80m, 0, 0);
        var verified = Hundred(0, 4, 0);
        var tab = Hundred(0, 0, 80);
        var half = Hundred(0, 0, 40);
        var none = Hundred(0, 0, 80, true);
        Ensure(noTab.C is { CashSpent: 2320, MoneyGap: 80 } &&
            even.C is { Consumption: 2336, MoneyGap: 64 } &&
            verified.C is { Consumption: 2400, MoneyGap: 0 }, "百户工资与救济");
        Ensure(tab.C is { CreditSales: 80, CashSpent: 2320, Consumption: 2400 } &&
            tab.Rows[0].Debt.Sum() == 80 && tab.Rows[1].Cash == 80 &&
            tab.B.Balance(Acct.Shop(0)) == 0, "垫付必须真实出钱");
        Ensure(half.C is { CreditSales: 40, MoneyGap: 40 } &&
            none.C is { Consumption: 0, StockGap: 2400, CreditSales: 0 }, "垫款上限和无货");
        // 次月新消费 2400，二十户另有 80 已到账。还旧不再产生销售。
        var next = SampleTown(0);
        var second = Rows(tab.B, next);
        tab.B.Cash[Acct.Local(0)] = 80;
        tab.B.Cash[Acct.Firm(0, Machine)] = 2400;
        tab.B.Pay(Acct.Local(0), Acct.Home(0), 80, "试算救济到账");
        tab.B.Pay(Acct.Firm(0, Machine), Acct.Home(0), 2400, "试算次月工资");
        for (int i = 0; i < 2; i++)
        {
            var g = second[i];
            var old = tab.Rows[i];
            g.Need = old.Need;
            g.Jobs = old.Jobs;
            g.Cash = old.Cash + old.Need + (i == 0 ? 80 : 0);
            old.Bills.CopyTo(g.Bills, 0);
            old.Debt.CopyTo(g.Debt, 0);
        }
        Shop(tab.B, next, second);
        Ensure(next is { Consumption: 2400, Repayment: 80, CreditSales: 0 } &&
            second[0].Debt.Sum() == 0 && tab.B.Balance(Acct.Shop(0)) == 80, "次月收旧账");
    }

    private static void PayrollExamples()
    {
        var c = SampleTown(0);
        var b = new Book { Cities = [c] };
        var f = c.Firms[Machine];
        f.JobDays = 2000;
        f.Payroll = 2000;
        f.Wages = 1000;
        f.TempPaid = 400;
        f.Arrears = 1000;
        var first = Rows(b, c);
        Payroll(b, c, first, true);
        Ensure(first.Sum(g => g.Pay) == 1000 && first[Regular].Pay == 600, "只发实付");
        f.JobDays = 0;
        f.Wages = f.OldWages = 1000;
        f.Payroll = f.TempPaid = f.Arrears = 0;
        var second = Rows(b, c);
        Payroll(b, c, second, true);
        Ensure(first.Select(g => g.Pay).SequenceEqual(second.Select(g => g.Pay)), "原受薪组补领，不增工日");
        b.Cash[Acct.Union(0)] = 2;
        b.Cash[Acct.Home(0)] = 20;
        var due = Rows(b, c);
        due[Heavy].Need = 24;
        due[Heavy].Pay = due[Heavy].Cash = 20;
        f.Arrears = 50;
        Support(b, c, due, .05m);
        Ensure(c.Mutual == 2 + due[Heavy].Dues && due[Heavy].Cash == 22 &&
            b.Balance(Acct.Union(0)) == 0, "互助只用本会实际余额");
        f.Arrears = 0;
        f.Stop = .25m;
        f.Normal = 4000;
        f.Plan = 3000;
        b.Cash[Acct.Union(0)] = 100;
        Support(b, c, Rows(b, c), 0);
        Ensure(c.Mutual == 0, "原已无班的部分不再发停工补助");
        f.Plan = 6000;
        f.JobDays = 1400;
        Support(b, c, Rows(b, c), 0);
        Ensure(c.Mutual == 0, "有订单但已因缺料无法排满，不凭意向发停工专款");
        // 未排满班，若同条件不停工实际能做 1440 工日，只有 40 工日属于本月停工。
        b.Set("Engine.strikeDays.0", 40);
        Support(b, c, Rows(b, c), 0);
        Ensure(c.Mutual == 10 && b.Balance(Acct.Union(0)) == 90, "缺料和停工并存，只补实际少做部分");
        b.Cash[Acct.Union(0)] = 100;
        f.JobDays = 1800;
        b.Set("Engine.strikeDays.0", 600);
        var strikers = Rows(b, c);
        Support(b, c, strikers, 0);
        Ensure(c.Mutual == 100 && strikers[Farmer].Mutual == 0 && strikers[Professional].Mutual == 0 &&
            b.Get(Key(0) + "unpaidMutual") == 50, "停工专款限定对象与可用余额");
    }

    private static void UpgradeExamples()
    {
        var c = SampleTown(0);
        var b = new Book { Cities = [c] };
        var groups = Rows(b, c);
        foreach (var g in groups)
        {
            g.Need = 100;
            Array.Fill(g.Bills, 20m);
        }
        // 只有第一组有足额现金又无旧债。其余分别有储备不足、未提现、欠款、未买到而预留。
        groups[0].Cash = 1100;
        groups[1].Cash = 100;
        groups[2].Deposit = 1000;
        groups[3].Cash = 500;
        groups[3].Debt[0] = 5;
        groups[4].Cash = 150;
        groups[4].StockGap = 50;
        b.Cash[Acct.Home(0)] = groups.Sum(g => g.Cash);
        b.Market = (payer, city, k, amount, reason) =>
        {
            decimal paid = b.Pay(payer, Acct.Firm(city, k), amount, reason);
            return new(amount, paid, paid);
        };
        Improve(b, c, groups, [1, 1, 1, 1, 1]);
        Ensure(c.Consumption > 0 && c.Consumption <= 250 && groups[0].Cash >= 100 &&
            c.Consumption == groups[0].Outlay && groups.Skip(1).All(g => g.Outlay == 0) &&
            Enumerable.Range(0, 5).All(k => b.Get($"Homes.0.s{k}.improved") > 0) &&
            b.Get("Homes.0.replacement") <= c.Consumption && c.CreditSales == 0 &&
            b.Balance(Acct.Home(0)) == groups.Sum(g => g.Cash), "改善生活有付款、有余款、无跨户代付");
        b.Market = (_, _, _, amount, _) => new(amount, 0, 0);
        decimal before = c.Consumption;
        Improve(b, c, groups, [1, 1, 1, 1, 1]);
        Ensure(c.Consumption == before && c.StockGap == 0 && b.Get("Homes.0.postponed") > 0 &&
            b.Get("Homes.0.replacement") == 0, "未到货的心愿不登记为基本生活缺口");
    }

    private static void AccountExamples()
    {
        var c = SampleTown(0);
        var b = new Book { Cities = [c] };
        var m = new HomesModule();
        b.Cash[Acct.Home(0)] = 600;
        b.Cash[Acct.Bank] = 5000;
        b.Cash[Acct.Shop(0)] = 40;
        b.Cash[Acct.Local(0)] = 16;
        c.Deposit = 200;
        m.Step(b, Phase.Init);
        b.Month = 1;
        m.Step(b, Phase.HomeOpen);
        c.Withdrawn = b.Pay(Acct.Bank, Acct.Home(0), 150, "试算取款");
        c.Deposit -= c.Withdrawn;
        c.DepositInterest = b.Pay(Acct.Bank, Acct.Home(0), .75m, "试算利息");
        c.AidPaid = b.Pay(Acct.Local(0), Acct.Home(0), 16, "试算财政实发");
        m.Step(b, Phase.HomeClose);
        Ensure(c.Consumption == 0 && c.StockGap > 0 && c.MoneyGap + c.StockGap == c.Need &&
            b.Balance(Acct.Home(0)) == 766.75m && c.Deposit == 50 &&
            Rows(b, c).Sum(x => x.Deposit) == 50 && Rows(b, c).Sum(x => x.Cash) == 766.75m,
            "取款不增财富、援助与利息只入账一次");
        bool rejected = false;
        try { m.Step(b, Phase.HomeClose); } catch (InvalidOperationException) { rejected = true; }
        Ensure(rejected && b.Balance(Acct.Home(0)) == 766.75m, "拒绝当月重复购买");
        // 单独核验银行只接收存入意向的一半。分户存入份额来源仍是上面的实际现金。
        c.SaveOffer = 40;
        b.Set(Key(0) + "g3.offer", c.SaveOffer);
        c.Saved = b.Pay(Acct.Home(0), Acct.Bank, R(c.SaveOffer / 2), "试算部分存入");
        c.Deposit += c.Saved;
        m.Step(b, Phase.Migrate);
        Ensure(Rows(b, c).Sum(x => x.Cash + x.Deposit) == 816.75m &&
            c.Deposit == 70 && b.Balance(Acct.Home(0)) == 746.75m, "家庭总资产守恒");
    }

    private static void ReducedShifts()
    {
        var town = SampleTown(0);
        var b = new Book { Cities = [town] };
        var f = town.Firms[Machine];
        int Month(int m, int keep = 50, decimal stop = 0, int days = 10)
        {
            b.Month = m;
            f.JobDays = days * f.Jobs;
            f.Stop = stop;
            return ReleaseCount(b, f, keep);
        }
        Ensure(Month(1) == 1 && Month(2) == 5, "连续严重缺班才加快转岗");
        Ensure(Month(3, stop: .25m) == 1 && Month(4) == 1, "停工打断连续缺班判定");
        Ensure(Month(5, days: 12) == 1 && Month(6) == 1, "排满十二日不算严重缺班");
        Ensure(Month(7, 70) == 1 && Month(8, 100) == 0 && Month(9) == 1, "岗位回升清除观察");
        f.K = 0;
        Ensure(Month(10) == 1 && Month(11) == 1, "种植业农闲不加速转岗");
    }

    private static void TravelExamples()
    {
        var origin = SampleTown(0);
        var dest = SampleTown(1);
        var b = new Book { Cities = [origin, dest], Month = 2 };
        b.Cash[Acct.Home(0)] = 1000;
        b.Cash[Acct.Home(1)] = 0;
        Seed(b, origin);
        Seed(b, dest);
        dest.Firms[Machine].JobsWanted += 25;
        b.Set("Homes.0.real", .6m);
        b.Set("Homes.1.real", 1.1m);
        PlanMoves(b);
        Ensure(b.Get("Homes.0.moving") == 10 && origin.Residents == 1000, "在途仍只计原籍");
        b.Month = 3;
        Arrive(b, origin);
        Ensure(origin.Residents == 990 && dest.Residents == 1010 && origin.Jobless == 13 &&
            dest.Firms[Machine].Jobs == 105 && dest.Firms[Machine].Licensed == 5 &&
            b.Balance(Acct.Home(1)) == 10 && b.Get("Homes.0.moving") == 0, "携款、随迁与岗位配平");
        b.Set("Homes.1.housing", dest.Residents);
        PlanMoves(b);
        Ensure(b.Get("Homes.0.moving") == 0, "无住房禁止迁入");
    }
}
