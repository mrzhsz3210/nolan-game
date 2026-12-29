namespace Nolan.EmpireEconomy;

/// <summary>二十城独立试验。跨期数据只写入 Book，随存档带走。行业编号在代码内从零起。</summary>
public sealed partial class IndustryModule : IModule
{
    private const int Crops = 0, Machines = 6, Arcane = 7, Building = 8;
    private const int Days = 24;
    private const decimal MaxCapacity = 2.2m;

    // 每个位置只有一份账。无矿源、未开办的专门法术制造等零格保留供市场记录调入。
    private readonly struct Cell(Book book, Firm firm)
    {
        internal readonly Book B = book;
        internal readonly Firm F = firm;
        private readonly string prefix = $"Industry.{firm.C}.{firm.K}.";
        internal decimal Read(string name, decimal fallback = 0) => B.Get(prefix + name, fallback);
        internal void Write(string name, decimal value) => B.Set(prefix + name, value);
        internal decimal Cash => B.Balance(F.Account);
        internal decimal Gross => F.Normal + Book.Round(F.Normal * Ratio(F.K));
        internal decimal MonthWage => F.BaseWage * F.Jobs;
        internal bool Active => F.Normal > 0 && F.BaseJobs > 0;
        internal int FarmMonth => B.Calendar - (F.C is >= 12 and <= 15 ? 1 : 0);
    }

    private static decimal Ratio(int k) => k < 3 ? .25m : k < 9 ? .50m : .10m;
    private static decimal Part(int k) => Ratio(k) / (1 + Ratio(k));
    private static decimal Positive(decimal value) => Math.Max(0, value);
    private static decimal Fraction(decimal value) => Math.Clamp(value, 0, 1);
    private static decimal Round(decimal value) => Book.Round(value);

    public void Step(Book b, Phase phase)
    {
        if (phase is not (Phase.Init or Phase.IndustryPlan or Phase.Produce or Phase.IndustryClose)) return;
        int tick = phase switch
        {
            Phase.Init => 0,
            Phase.IndustryPlan => 3 * b.Month - 2,
            Phase.Produce => 3 * b.Month - 1,
            _ => 3 * b.Month
        };
        if (b.Month is < 0 or > 240 || (phase == Phase.Init) != (b.Month == 0) ||
            b.Get("Industry.tick", -1) != tick - 1)
            throw new InvalidOperationException("行业计划、生产和关账必须按月各办理一次。");
        var cells = new List<Cell>(b.Cities.Length * 16);
        foreach (var town in b.Cities)
        foreach (var firm in town.Firms)
        {
            var x = new Cell(b, firm);
            if (x.Active) cells.Add(x);
        }
        switch (phase)
        {
            case Phase.Init:
                // 核心已给基期库存、合约、债务及工资标准。这里只登记期初口径。
                b.Set("Industry.foreignBase", b.Balance(Acct.Outside));
                foreach (var x in cells) x.Write("initialGross", x.Gross);
                break;
            case Phase.IndustryPlan:
                foreach (var x in cells) Plan(x);
                break;
            case Phase.Produce:
                ProduceAll(b, cells);
                break;
            case Phase.IndustryClose:
                CloseAll(b, cells);
                break;
        }
        b.Set("Industry.tick", tick);
    }

    // 春耕、生长、收获的工作量分别占年量的 20%、30%、50%。北境整体晚一个月。
    private static decimal Season(Cell x) => x.F.K != Crops ? 1 : FarmWeight(x.FarmMonth);
    private static decimal FarmWeight(int month) => month switch
    {
        >= 3 and <= 5 => .8m, >= 6 and <= 8 => 1.2m, 9 or 10 => 3m, _ => 0
    };

    private static decimal GoodsTarget(Cell x, decimal orders) => orders * (x.F.K switch
    {
        >= 9 => .40m, 3 or Machines or Arcane => 1.20m, _ => .85m
    });

    // 跨季头寸：播种后到第一次卖粮前仍要发薪、买料和交税。
    // 在仓余粮只能按谨慎变现估计抵减需要，不把预计售粮计作今天的现金。
    private static decimal SowingReserve(Cell x)
    {
        if (x.F.K != Crops) return 0;
        int stage = x.FarmMonth;
        int periods = stage < 10 ? 10 - stage : 22 - stage;
        decimal seed = x.Read("seed", x.Gross);
        decimal workload = Math.Min(1, seed / x.Gross);
        decimal costs = 0;
        for (int i = 1; i <= periods; i++)
        {
            int month = (stage + i - 1) % 12 + 1;
            decimal factor = FarmWeight(month);
            decimal hours = factor == 0 ? 0 : Math.Min(x.F.Jobs, x.F.BaseJobs * workload);
            decimal wage = x.F.BaseWage * x.Read("wage", 1) * (.15m * x.F.Jobs + .85m * hours);
            costs += wage + seed * factor * Part(Crops) * x.Read("inputQuote", 1) + x.F.Normal * .075m;
        }
        decimal resalable = Math.Min(x.F.Stock, periods * x.F.Orders) * x.F.Price;
        return Round(Positive(costs - resalable * .70m));
    }

    private static void Plan(Cell x)
    {
        var f = x.F;
        var b = x.B;
        decimal gross = x.Gross;
        Commission(x);
        // 上月行业关账后银行才购入清算服务。这一时段的净收款在本期入经营审核，剔除本月新流水。
        decimal prior = x.Cash;
        if (b.Payments.Count > 0)
        {
            string account = f.Account;
            foreach (var transfer in b.Payments)
                if (transfer.To == account) prior -= transfer.Amount;
                else if (transfer.From == account) prior += transfer.Amount;
        }
        x.Write("late", b.Month > 1 ? prior - x.Read("atClose", prior) : 0);
        decimal agreement = f.PublicOrder / f.Price;
        // 公共采购上月已经进入订货。本月只替换原有份额。新外贸合同同理，不逐月叠加扩单倍率。
        decimal ordinary = Positive(f.Orders - x.Read("public") - x.Read("foreign"));
        decimal external = ForeignOrder(x);
        decimal expected = ordinary + agreement + external;
        x.Write("public", agreement);
        x.Write("foreign", external);

        decimal desired;
        if (f.K == Crops)
        {
            // 年初确定播种规模；本季在田后，年中的销量变化只影响下一次播种。
            if (b.Calendar == 1)
            {
                x.Write("field", 0);
                decimal shortfall = expected * 10 - f.Stock;
                decimal acreage = Math.Clamp(expected + shortfall / 24, expected * .6m, expected * 1.25m);
                x.Write("seed", Math.Min(MaxCapacity * gross, acreage));
            }
            desired = x.Read("seed");
        }
        else
        {
            decimal adjust = Math.Clamp((GoodsTarget(x, expected) - f.Stock) * .38m, -gross * .45m, gross * .38m);
            desired = Positive(expected + adjust);
        }

        decimal season = Season(x);
        if (f.K == Crops) x.Write("seasonReserve", SowingReserve(x));
        f.Plan = Round(desired * season);
        // 平常按近季订单留班。农事按全年雇约留出农忙人手，工场另留换班与检修余量。
        decimal contracts = x.Read("pipeline", f.Orders) * .85m + expected * .15m;
        x.Write("pipeline", Round(contracts));
        decimal crew = Math.Max(contracts, desired) / gross;
        decimal hiring = Math.Min(crew * (f.K == Crops ? 1.28m : 1.14m), f.Capacity * 1.10m);
        f.JobsWanted = (int)decimal.Round(f.BaseJobs * Math.Clamp(hiring, 0, MaxCapacity));
        // 设备需求按本行业有工可做的规模报给施术模块，不自行买第二套法术器材。
        f.EquipmentNeed = Round(Math.Min(desired, gross * f.Capacity) * (f.K switch
        {
            Crops => .010m, Machines or Arcane => .020m, 4 or 8 or 13 => .013m, _ => .004m
        }));

        decimal feasible = Math.Min(desired, gross * Math.Min(f.Capacity, (decimal)f.Jobs / f.BaseJobs));
        decimal expectedCost = feasible * season * Part(f.K) + x.MonthWage * Math.Min(1, desired / gross + .25m);
        decimal buffer = Math.Min(f.Normal, expectedCost) * .85m;
        decimal due = f.Arrears + x.Read("payable") + f.Loan * .12m;
        // 三个月周转合同分月申请，单月上限取基期月增加值的 33%。只报现实缺口，避免到期集中。
        f.CreditNeed = Round(Math.Min(Positive(expectedCost + buffer + due + f.EquipmentNeed - x.Cash),
            Math.Min(f.Normal * .33m, Positive(2.5m * f.Normal - f.Loan))));
    }
}
