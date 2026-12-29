namespace Nolan.EmpireEconomy;

public sealed partial class IndustryModule
{
    /// <summary>只依赖共同合同。核算小样本使用限量供货方，二十城的实际分单由引擎另验。</summary>
    public void Check()
    {
        CheckLimits();
        CheckInvoice();
        CheckCapital();
        CheckHarvest();
    }

    private static void Require(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException("行业验算：" + why);
    }

    // 两地试验台。第一地只有一间工场，第二地的外部供应样本每业最多交付一万基期量。
    // 测试同样调用 Buy 和 Pay，验收不运行其他模块、不开银行账户以外的隐性授信。
    private static Cell Fixture(int k, decimal money = 5000, bool supply = true, decimal demand = 1)
    {
        var b = new Book
        {
            Policy = new Policy { Target = 0, Start = 1, Demand = demand, Freight = supply ? 1 : 0 },
            Cities = [new Town { Id = 0 }, new Town { Id = 1 }]
        };
        foreach (var c in b.Cities)
            c.Firms = Enumerable.Range(0, 16).Select(i => new Firm { C = c.Id, K = i }).ToArray();
        var f = b.Cities[0].Firms[k];
        f.Normal = 1000;
        f.Annual = 12000;
        f.BaseJobs = f.Jobs = 100;
        f.BaseWage = 6;
        f.TempShare = .4m;
        f.Orders = 1500;
        b.Cash[f.Account] = money;
        b.Cash[Acct.Outside] = 10000;
        decimal[] available = Enumerable.Repeat(10000m, 16).ToArray();
        b.Market = (buyer, city, branch, wanted, reason) =>
        {
            decimal request = Round(wanted);
            if (!supply || buyer != f.Account) return new(request, 0, 0);
            decimal paid = b.Pay(buyer, Acct.Firm(1, branch), Math.Min(available[branch], request), reason);
            available[branch] -= paid;
            if (paid > 0)
                b.Shipments.Add(new Shipment(1, city, branch, paid, paid, reason) { PaymentNumber = b.Payments.Count });
            return new(request, paid, paid);
        };
        new IndustryModule().Step(b, Phase.Init);
        b.Month = 1;
        b.Stage = Phase.IndustryPlan;
        return new Cell(b, f);
    }

    private static Cell One(int k = Machines, decimal funds = 5000, decimal boost = 1, decimal stop = 0,
        bool supply = true, decimal demand = 1, decimal orders = 1500, decimal damage = 0)
    {
        var x = Fixture(k, funds, supply, demand);
        var b = x.B;
        x.F.Stop = stop;
        x.F.Orders = orders;
        x.Write("damage", damage);
        b.Set($"Bank.limit.0.{k}", 10000);
        new IndustryModule().Step(b, Phase.IndustryPlan);
        b.Stage = Phase.Produce;
        x.F.Boost = boost;
        new IndustryModule().Step(b, Phase.Produce);
        Require(b.Balance(Acct.Home(0)) == x.F.Wages && x.F.Wages + x.F.Arrears == x.F.Payroll &&
            x.F.TempPaid <= x.F.Wages && b.Cash.Values.Sum() == funds + 10000 &&
            x.F.JobDays <= x.F.Jobs * Days && x.F.Output == x.F.Stock &&
            x.F.Real == Round(x.F.Output - x.Read("valueIn")), "工资、现金、耗材或存货不平");
        var flow = Read(x.B, x.F);
        Require(flow.Short + flow.Worked == flow.Plan && flow.Short >= 0, "计划与各项阻断不能重复扣减");
        return x;
    }

    private static void CheckLimits()
    {
        var plain = One();
        var empty = One(funds: 0);
        var scarce = One(supply: false);
        var shut = One(stop: 1);
        var constrained = One(boost: .7m);
        var extra = One(boost: 1.2m);
        var cut = One(stop: .45m);
        var broken = One(damage: .30m);
        var idle = One(5, orders: 0);
        var shortOrder = One(5, orders: 300);
        var sameOrder = One(5, orders: 300, stop: .25m);
        Require(shortOrder.F.JobDays > 0 && shortOrder.F.JobDays == sameOrder.F.JobDays &&
            shortOrder.F.Payroll == sameOrder.F.Payroll && shortOrder.F.Output == sameOrder.F.Output &&
            Read(sameOrder.B, sameOrder.F).CrewShort == 0, "本就无班的工日不能再扣一次");
        Require(empty.F.CreditNeed == 330m && plain.F.CreditNeed == 0,
            "周转需求以当月缺口和分批上限的较小者申报");
        Require(empty.F.CreditNeed > 0 && empty.F.Output == 0 && empty.F.Arrears > 0 &&
            empty.Read("fundingShort") > 0, "未提款额度不得开工或发钱");
        Require(plain.F.Output > 0 && idle.F.Plan == 0 && idle.F.Output == 0 &&
            plain.F.Output > broken.F.Output && plain.F.Output > scarce.F.Output &&
            scarce.Read("materialShort") > 0 && shut.F.Output == 0 && shut.F.JobDays == 0 &&
            cut.F.JobDays < plain.F.JobDays && cut.F.Payroll < plain.F.Payroll, "约束未传到实物和工日");
        Require(constrained.F.Output < plain.F.Output && extra.F.Output > plain.F.Output &&
            extra.F.Jobs == plain.F.Jobs && extra.F.Licensed == plain.F.Licensed &&
            plain.B.Cities[0].Firms[Arcane].Output == 0, "施术增效或人员重复计算");
        Require(One(demand: 1.35m).F.Plan > plain.F.Plan && plain.F.Sales == 0,
            "买方尚未收货时意向单不能变成销售");
        bool duplicate = false;
        try { new IndustryModule().Step(plain.B, Phase.Produce); }
        catch (InvalidOperationException) { duplicate = true; }
        Require(duplicate, "生产重复受理");
        plain.B.Stage = Phase.IndustryClose;
        new IndustryModule().Step(plain.B, Phase.IndustryClose);
        Require(plain.F.Sales == 0 && plain.F.Stock + plain.F.Waste == plain.F.Output &&
            plain.Read("foreignShort") > 0, "未付外单凭空变成收入");
    }

    private static void CheckInvoice()
    {
        var x = One(5);
        var b = x.B;
        var seller = new Cell(b, b.Cities[(int)x.Read("sourceCity")].Firms[(int)x.Read("sourceSector")]);
        decimal owed = x.Read("payable");
        Require(owed > 0 && seller.Read("receivable") == owed, "商信没有对应债权");
        decimal before = x.Cash;
        int delivered = b.Shipments.Count;
        b.Month++;
        SettleSupplier(x);
        SettleSupplier(x);
        Require(seller.Read("receivable") == 0 && x.Read("payable") == 0 &&
            before - x.Cash == owed && b.Shipments.Count == delivered, "旧商业欠款二次购买或二次偿还");
    }

    private static void CheckCapital()
    {
        var x = Fixture(5);
        var f = x.F;
        var b = x.B;
        decimal ReviewMonth(bool thriving)
        {
            // 给定已经核实的月末经营数据，只测决策和购买后的设备交付。
            f.Requested = thriving ? 1500 : 200;
            f.Sales = thriving ? 1400 : 200;
            f.Payroll = 600;
            f.Inputs = 300;
            x.Write("util", thriving ? .96m : .35m);
            return Review(x);
        }
        for (int i = 1; i <= 6; i++)
        {
            b.Month = i;
            decimal bid = ReviewMonth(true);
            if (i < 6) Require(bid == 0, "扩建早于连续两个季度");
            else
            {
                Require(bid > 0, "满足条件却未形成投资意愿");
                Invest(x, bid);
            }
        }
        Require(f.Invest > 0 && f.Invest == b.Shipments.Sum(y => y.Paid) &&
            x.Read("pending") > 0 && f.Capacity == 1, "无买方或设备提前生效");
        b.Month = 8;
        Commission(x);
        Require(f.Capacity == 1, "在建被当作投产");
        b.Month++;
        Commission(x);
        decimal peak = f.Capacity;
        Commission(x);
        Require(peak > 1 && f.Capacity == peak && x.Read("pending") == 0, "交付缺失或重复");
        for (int i=10; i<=15; i++)
        {
            b.Month = i;
            Require(ReviewMonth(false) == 0, "亏损仍扩建");
        }
        Require(f.Capacity < peak, "连续低开工且亏损未缩产");
        decimal low = f.Capacity;
        for (int i=16; i<=21; i++)
        {
            b.Month = i;
            decimal bid = ReviewMonth(true);
            if (bid > 0) Invest(x, bid);
        }
        b.Month = 24;
        Commission(x);
        Require(f.Capacity > low, "恢复后不能重新投资");
        var blocked = Fixture(5, supply: false);
        Invest(blocked, 100);
        Require(blocked.F.Invest == 0 && blocked.Read("pending") == 0, "工程缺货却形成产能");

        var waiting = Fixture(5);
        var market = waiting.B.Market;
        waiting.B.Market = (from, c, k, amount, reason) => k == Building
            ? new(Round(amount),0,0)
            : market(from,c,k,amount,reason);
        Invest(waiting, 100);
        decimal paid = waiting.F.Invest;
        Require(waiting.Read("kit") == 60 && waiting.Read("pending") == 0 &&
            waiting.F.Capacity == 1 && paid > 0, "缺施工时机件应留在待装账");
        waiting.B.Month++;
        waiting.B.Market = market;
        Invest(waiting, 0);
        Require(waiting.Read("kit") == 0 && waiting.Read("pending") > 0 &&
            waiting.B.Shipments.Where(z=>z.Reason=="工场扩建购件").Sum(z=>z.Paid) == 60 &&
            waiting.Cash + waiting.F.Invest + paid == 5000, "施工恢复后重复订购旧件");
    }

    private static void CheckHarvest()
    {
        static decimal Harvest(int c, bool loseSpring)
        {
            var b = new Book();
            var f = new Firm { C = c, K = Crops };
            var x = new Cell(b,f);
            decimal credited = 0;
            int harvest = c == 12 ? 11 : 10;
            for (int i=1; i<=12; i++)
            {
                b.Month = i;
                decimal effort = Season(x) * (loseSpring && x.FarmMonth == 4 ? 0 : 100);
                credited += Field(x, effort);
                if (i < harvest) Require(f.Output == 0 && f.Stock == 0, "未收割先入库");
                if (x.FarmMonth == 5 && !loseSpring) Require(credited == 240, "春耕份额");
                if (x.FarmMonth == 8 && !loseSpring) Require(credited == 600, "在田份额");
            }
            Require(credited == f.Output && credited == f.Stock && x.Read("field") == 0,
                "在田估值与实际收成重复");
            return credited;
        }
        foreach (int c in new[] { 4, 12 })
        {
            decimal normal = Harvest(c,false);
            decimal reduced = Harvest(c,true);
            Require(normal > reduced && Math.Abs(reduced - normal * 14 / 15) <= .01m,
                "农忙缺工应影响秋收且只扣一次");
        }
    }
}
