using Elm;
using Nolan.Macro;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Linked.Desk;

internal sealed record Example(string Id, string Label, Experiment Scenario);
internal sealed record Pair(string Id, string Label, string Comment, string A, string B, int Month, int City);
internal static class Catalog
{
    private static readonly Choices Initial = new();
    private static Example Preset(string id, string label, Choices p, bool early = false)
        => new(id, label, new(p, early));
    public static readonly Example[] Examples =
    [
        Preset("regular", "核实后当月发放", Initial),
        Preset("late", "冬赈晚一个月", Initial with { Relief = ReliefMode.Late }),
        Preset("equal", "冬赈全组均分", Initial with { Relief = ReliefMode.Equal }),
        Preset("waiting", "款已到站，尚未领", Initial with { Relief = ReliefMode.Unclaimed }),
        Preset("empty", "不发冬赈", Initial with { Relief = ReliefMode.None }),
        Preset("freight", "动用备用粮路", Initial with { Freight = true }),
        Preset("cash", "商铺只收现钱", Initial with { Credit = false }),
        Preset("repairs", "先付修补费用", Initial with { Priority = PaymentOrder.Repairs }),
        Preset("overlap", "停工八班、减班四班", Initial with { Cut = 4, Strike = 8 }),
        Preset("noStop", "只减班，未停工", Initial with { Strike = 0 }),
        Preset("noCuts", "正常开工、当月付清", Initial with
            { Strike = 0, Cut = 0, Delay = false, Pact = false, Transfer = false, Mutual = 0 }),
        Preset("onTime", "工钱当月付清", Initial with { Delay = false }),
        Preset("oldRate", "沿用原班价", Initial with { Pact = false }),
        Preset("refused", "白榆工会未拨款", Initial with { Transfer = false }),
        Preset("noMutual", "没有两地互助", Initial with { Transfer = false, Mutual = 0 }),
        Preset("watch", "不另行干预", new(ReliefMode.None, false, false, PaymentOrder.Goods, 2, 4, 0, false, false, true)),
        Preset("early", "开局即准赊购", Initial, true)
    ];
    public static readonly Pair[] Pairs =
    [
        new("timing","冬赈何时到家","同样一笔专款，发晚一个月会怎样？","regular","late",11,0),
        new("target","同额救济，谁来领","把相同的金额分给全组，再看两组家庭各剩多少缺口。","regular","equal",11,0),
        new("grain","调粮与缺货","另付运费只给磨坊临工组加货，现货增加后仍须购买。","freight","regular",11,0),
        new("wait","钱在路上还是柜上","到站待领和钱还在路上都不能购物，次月去向却不同。","waiting","late",12,0),
        new("credit","一笔赊账的两面","能赊到货时，商铺当月能否收齐钱？","regular","cash",11,0),
        new("order","日用和修补先付哪笔","保持当月成交和实付总额不变，换一个收款柜台，再查次月工资。","repairs","regular",11,0),
        new("strike","班簿上的停工","原已撤掉的班只记一次，按实际工作核对应付与延发。","regular","noStop",20,1),
        new("overlap","两种原因撞在同一班","查减班和停工的重叠，再看少做的工对产出和家庭的影响。","overlap","regular",20,1),
        new("delayed","工资延到下月","同一批工班，一边按月结清，一边推迟付四分之一。","regular","onTime",20,1),
        new("mutual","跨城援助由谁决定","白榆工会同意或不拨款，两局铎林本地互助照办。","regular","refused",21,1),
        new("agreement","协议何时生效","上月旧欠照旧额补发，新约只改变生效后的班价。","regular","oldRate",21,1),
        new("watch","不另行干预","两座城照常运转。比较同样的困难下，各项额外措施能改变什么。","watch","regular",20,1)
    ];
    public static Experiment Find(string id) => Examples.Single(x=>x.Id == id).Scenario;
}

// 输出专为研究者准备。人物视角的查询在来报送达时另行生成，不返回这里的总账。
internal static class Report
{
    public static readonly string[] Goods = ["食品","住房","取暖照明","衣物日用","生活服务"];
    public static readonly Industry[] Branches =
        [Industry.Milling, Industry.Machinery, Industry.LightIndustry, Industry.HouseholdServices, Industry.Commerce];
    public static readonly string[] Industries = ["磨坊","机械制造","轻工业","生活服务","商业贸易"];

    public static object Months(History run) => run.Months.Select(m => new
    {
        month = m.Number, stamp = m.Stamp, civic = m.Civic, opening = m.Opening,
        towns = new[] { Town(m.Elm), Town(m.Forge) }
    }).ToArray();

    private static object Town(TownRecord x)
    {
        var data = x.Output;
        var i = data.Input;
        var city = x.City;
        var pair = x.Settlement;
        var pop = i.Roster.Workers;
        var last = data.Start.City;
        var balances = city.Counters;
        decimal entries = x.Homes.Receipts.Sum(r=>r.Cash+r.Repaid);
        return new
        {
            city = city.Name,
            workers = pop, workdays = i.Workdays, perWorker = i.Workdays / pop,
            normalPay = i.Roster.StandardPay, data.Earned, data.Deferred, data.ArrearsPaid,
            data.LostWorkdays, data.LostOutput, i.CashPay, pair.End.Payable, previousPayable=data.Start.Payable,
            received = i.Policy.Relief.Total + i.Policy.Mutual.Total, relief = i.Policy.Relief.Total,
            mutual=i.Policy.Mutual.Total, off=i.Policy.OffDays, i.Policy.WageFactor, i.Policy.FoodLoss, i.Policy.CommonFoodLoss, i.Policy.ExtraFoodShare,
            price = i.Indices[0], cost = i.Needs.Sum(), x.Savings, x.MoneyGap, x.ShortStock,
            unmet = x.MoneyGap + x.ShortStock, x.Owed, x.NewSales, x.Paid, x.Recovered, x.NewCredit, entries,
            priorSavings = x.Homes.Heavy.Bill.Start.Savings + x.Homes.Other.Bill.Start.Savings,
            openingDebt = x.Homes.Heavy.Bill.Start.Owed + x.Homes.Other.Bill.Start.Owed,
            groups = new[] { Group(x.Homes.Heavy), Group(x.Homes.Other) },
            market = new
            {
                city.Retail, city.Real, city.Nominal, city.WorkingDays, city.Income, city.Given, city.Needs,
                city.MissingGoods, city.ShortOfCash, city.NetSaved, city.Savings, city.Reserve,
                city.NewTaxes, city.TaxesPaid, city.RevenueYear, city.TaxDue,
                city.NextOrder, city.FoodOrder, city.GoodsOrder, city.ServiceOrder,
                pair.LocalRevenue, cash=city.Purse.Cash, actual=balances.Sum(s=>s.Collected),
                otherSales=city.Retail - x.NewSales, oldSavings=last.Savings,
                taxYear = city.Levy.Due
            },
            industries = Branches.Select((name,index)=>
            {
                var branch = city.Sectors.Single(s=>s.Branch==name);
                return new { name=Industries[index], branch.Orders, branch.Days, branch.Value, branch.Payroll,
                    branch.TemporaryPay, branch.Revenue, branch.Inputs, laborMargin=branch.Nominal-branch.Payroll };
            }).ToArray(),
            shops = x.Homes.Receipts.Select((r,k)=> new
            {
                name=Goods[k], r.PriceIndex, r.Sales, r.Cash, r.CreditSales, r.Repaid, r.CashGap, r.MissingGoods,
                prior=t0(last,k), debt=balances[k].Next.Owed, full=pair.Combined[k].Sales,
                collected=balances[k].Collected, balances[k].RealSales, balances[k].Funded, balances[k].SourcingRequest
            }).ToArray()
        };
    }
    private static decimal t0(City city, int k) => city.Counters.IsEmpty ? 0 : city.Counters[k].Next.Owed;
    private static object Group(GroupMonth g)
    {
        var b = g.Bill;
        return new
        {
            g.Count, g.Workdays, g.CashPay, g.Relief, g.Mutual, b.Sales, b.Cash, b.Returned,
            b.Credit, b.Gap, b.Missing, b.Need, b.Saved,
            start = b.Start.Savings, previous = b.Start.Owed, b.End.Owed, b.End.Savings,
            lines=b.Lines.Select((l,k)=>new { name=Goods[k], l.Need, l.Cash, l.Tab, l.PaidBack, l.Balance,
                l.Gap, l.Missing, l.Index }).ToArray()
        };
    }
}
