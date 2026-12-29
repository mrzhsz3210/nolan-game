namespace Nolan.EmpireEconomy;

public sealed partial class IndustryModule
{
    private static void CloseAll(Book b, List<Cell> cells)
    {
        foreach (var x in cells) Export(x);
        // 冻结投资依据后才下订单。本轮建设不能用稍后别家付来的货款再次滚动扩建。
        decimal[] offers = new decimal[cells.Count];
        for (int i = 0; i < cells.Count; i++) offers[i] = Review(cells[i]);
        decimal[] renewal = new decimal[cells.Count];
        for (int i = 0; i < cells.Count; i++)
        {
            var x = cells[i];
            decimal free = x.Cash - Math.Max(x.F.Normal * 1.7m, x.Read("seasonReserve")) - x.F.Loan - x.F.Arrears - offers[i] - x.Read("payable");
            decimal surplus = x.Read("profit") - offers[i];
            decimal need = Positive(.45m * x.Gross - x.Read("spares"));
            renewal[i] = x.F.Arrears == 0 ? Round(Positive(Math.Min(free, Math.Min(need, surplus * .60m)))) : 0;
        }
        for (int i = 0; i < cells.Count; i++)
        {
            Invest(cells[i], offers[i]);
            Refit(cells[i], renewal[i]);
        }
        // 到此本月全部订单已经分配。先做实物报损，再更新下期报价和销售预期。
        foreach (var x in cells) Renew(x);
    }

    private static void Commission(Cell x)
    {
        decimal month = x.Read("commission");
        if (month == 0 || x.B.Month < month) return;
        var f = x.F;
        f.Capacity = Math.Min(MaxCapacity, f.Capacity + x.Read("pending"));
        x.Write("pending", 0);
        x.Write("commission", 0);
        if (f.K == Machines && f.C == x.B.Policy.Target)
            x.B.Note(f.C, f.K, "工场验收", "上一季度订下的设备已安装，本月可以排进班表。");
    }

    private static decimal Review(Cell x)
    {
        var f = x.F;
        var b = x.B;
        // 经营结余用于审核扩建。已形成的工资义务按本月计，借入本金、追收旧款均不作营业收入。
        decimal result = f.Sales + x.Read("late") - f.Inputs - f.Payroll - f.ArcaneCost - f.Tax - f.Interest;
        x.Write("profit", result);
        decimal earnings = x.Read("quarterProfit") + result;
        decimal use = x.Read("quarterUse") + x.Read("util");
        decimal orders = x.Read("quarterOrders") + f.Requested;
        bool end = b.Month % 3 == 0;
        x.Write("quarterProfit", end ? 0 : earnings);
        x.Write("quarterUse", end ? 0 : use);
        x.Write("quarterOrders", end ? 0 : orders);
        if (!end) return 0;

        // 农时有几个月没有田间工作，冬闲不能按工厂滞销判定退出。
        if (f.K == Crops) return 0;
        bool sustained = orders > 3 * x.Gross * f.Capacity * .85m;
        decimal busy = use > 3 * .85m && sustained && earnings > 0 ? x.Read("busy") + 1 : 0;
        decimal slump = use < 3 * .60m && earnings < 0 ? x.Read("slump") + 1 : 0;
        x.Write("busy", busy);
        x.Write("slump", slump);
        if (slump >= 2 && x.Read("pending") == 0)
        {
            f.Capacity = Math.Max(.52m, decimal.Round(f.Capacity * .93m, 6));
            x.Write("slump", 0);
        }
        if (busy < 2 || f.Arrears > 0 || x.Read("pending") > 0 || f.Capacity >= MaxCapacity) return 0;
        decimal available = x.Cash - f.Normal * .95m - x.Read("payable") - f.Loan * .10m;
        return Round(Positive(Math.Min(Math.Min(available, earnings * .4m), f.Normal * .25m)));
    }

    private static void Invest(Cell x, decimal offer)
    {
        var f = x.F;
        var b = x.B;
        // 机修、厂房维护所耗材料与增建分开。缺钱可以延期维护，留下次月可用率损失。
        decimal broken = Math.Min(.40m, x.Read("damage") + x.Read("fault") * .12m);
        decimal wear = .003m + .012m * x.Read("util");
        decimal target = Round(f.Normal * (wear + broken * .12m + .040m * x.Read("util")));
        decimal budget = Round(Math.Min(target, Positive(x.Cash - offer - f.Arrears - Math.Max(x.Read("seasonReserve"), f.Normal * .35m))));
        int equipment = f.K == Machines ? 5 : Machines;
        var repair = b.Buy(f.Account, f.C, equipment, budget, "设备维修与更新");
        decimal done = target == 0 ? 1 : Fraction(repair.Units / target);
        x.Write("damage", decimal.Round(Math.Clamp(broken * (1 - .4m * done) + wear * (1 - done), 0, .40m), 6));
        x.Write("repair", repair.Paid);
        f.Invest = repair.Paid;
        // 未装上的机件与尚未配齐的场地分别留账。停工、缺款不会撤回曾付的工程款。
        decimal kit = x.Read("kit");
        decimal site = x.Read("site");
        if (f.Arrears > 0 || x.Read("pending") != 0 || (offer <= 0 && kit == 0)) return;
        int contractor = f.K == Building ? 10 : Building;
        decimal installation = Math.Min(Positive(x.Cash - f.Loan * .10m - x.Read("payable") - f.Normal * .85m),
            offer + kit * 2 / 3 * b.Cities[f.C].Firms[contractor].Price);
        var parts = b.Buy(f.Account, f.C, equipment, Math.Min(installation, Round(offer * .60m)), "工场扩建购件");
        kit += parts.Units;
        decimal remaining = Positive(installation - parts.Paid);
        decimal required = Positive(kit * 2 / 3 - site);
        var fitting = b.Buy(f.Account, f.C, contractor, Math.Min(remaining,
            required * b.Cities[f.C].Firms[contractor].Price), "工场改造配套工程");
        site += fitting.Units;
        f.Invest += parts.Paid + fitting.Paid;
        decimal package = Math.Min(kit / .60m, site / .40m);
        decimal gain = Math.Min(MaxCapacity - f.Capacity, decimal.Round(package / f.Normal * .22m, 6));
        if (gain <= 0)
        {
            x.Write("kit", kit);
            x.Write("site", site);
            return;
        }
        x.Write("kit", decimal.Round(Positive(kit - package * .60m), 6));
        x.Write("site", decimal.Round(Positive(site - package * .40m), 6));
        x.Write("pending", gain);
        x.Write("commission", b.Month + 3);
        x.Write("busy", 0);
    }

    // 当期可用盈余中至多六成用于实际备件、工装和检定，未履行部分保留现金。
    // 备品按实物结余转到下次维护；试验只核常规设备可靠性，不给新增施法岗位或法术设备能力。
    private static void Refit(Cell x, decimal budget)
    {
        var f = x.F;
        decimal paid = 0, goods = 0;
        if (budget > 0)
        {
            Order(f.K == Machines ? 5 : Machines, .52m);
            Order(f.K == Building ? 10 : Building, .22m);
            Order(f.K == 14 ? 10 : 14, .18m);
            Order(f.K == Arcane ? 5 : Arcane, .08m);
        }
        f.Invest += paid;
        x.Write("spares", x.Read("spares") + goods);
        x.Write("refit", paid);
        x.Write("refitUnfilled", budget - paid);
        void Order(int k, decimal share)
        {
            var sale = x.B.Buy(f.Account, f.C, k, Math.Min(budget - paid, Round(budget * share)), "备件与工装检定");
            paid += sale.Paid;
            goods += sale.Units;
        }
    }

    private static void Renew(Cell x)
    {
        var b = x.B;
        var f = x.F;
        decimal loss = f.K switch { Crops => .002m, 1 or 4 => .025m, >= 9 => .24m, _ => .004m };
        decimal keep = x.Gross * (f.K == Crops ? 20 : 3);
        b.Waste(f, Math.Max(f.Stock * loss, f.Stock - keep));
        decimal incoming = Math.Min(f.Requested, MaxCapacity * 1.5m * x.Gross);
        decimal speed = f.K == Crops ? .12m : .38m;
        f.Orders = Round(f.Orders + speed * (incoming - f.Orders));
        x.Write("unsoldDemand", Positive(f.Requested - f.Sold));

        // 月末新价只作用于下一期。单位成本、缺货与持货量共同决定回调，庄稼按跨季存量判断。
        decimal supply = f.Sold + (f.K == Crops ? f.Stock / 12 : f.Stock);
        decimal pressure = (f.Requested - supply) / Math.Max(x.Gross, Math.Max(f.Requested, supply));
        decimal result = f.Sales + x.Read("late") - f.Inputs - f.Payroll - f.ArcaneCost - f.Tax - f.Interest;
        x.Write("quarterProfit", x.Read("quarterProfit") + result - x.Read("profit"));
        x.Write("profit", result);
        x.Write("atClose", x.Cash);
        decimal margin = result - f.Invest;
        x.Write("retained", Positive(x.Read("retained") + margin));
        decimal wage = x.Read("wage", 1);
        decimal next = Math.Clamp(1 + margin / x.Gross * .30m + .12m * (f.Price - 1), .68m, 1.30m);
        x.Write("wage", decimal.Round(Math.Clamp(next, wage * .97m, wage * 1.03m), 6));
        decimal cost = 1 + .45m * (wage - 1) + Part(f.K) * (x.Read("inputQuote", 1) - 1);
        decimal directCost = (f.Inputs + f.Tax + f.Payroll - x.Read("sharing") + f.Interest + f.ArcaneCost)
            / Math.Max(.30m * x.Gross, x.Read("worked"));
        if (f.K != Crops) cost = Math.Max(cost, Math.Min(directCost * 1.18m, 1.6m));
        decimal change = .50m * (cost / f.Price - 1) + .20m * pressure;
        decimal limit = f.K switch { 0 or 1 or 2 or 4 => .08m, 8 => .02m, _ => .04m };
        f.Price = decimal.Round(Math.Clamp(f.Price * (1 + Math.Clamp(change, -limit, limit)), .62m, 1.70m), 6);
    }
}
