namespace Nolan.EmpireEconomy;

public sealed partial class IndustryModule
{
    // 综合耗材按同等基期价值核算。两项国内货类和进口环节均真的付钱，不把采购意愿记入成本。
    private readonly record struct Recipe(int First, int Second, decimal FirstShare, decimal Imported);

    private static Recipe InputsFor(int k) => k switch
    {
        0 => new(6, 1, .62m, .18m),   // 农具、畜肥和进口肥料
        1 => new(0, 6, .73m, .08m),   // 饲料和农具
        2 => new(6, 10, .52m, .12m),
        3 => new(6, 10, .61m, .25m),
        4 => new(0, 10, .80m, .15m),
        5 => new(0, 6, .50m, .22m),
        6 => new(3, 5, .12m, .36m),   // 矿盐及金属、配件、进口燃料和原料
        7 => new(6, 14, .64m, .32m),  // 法术工业购入机件与专业服务，施法劳动另计
        8 => new(2, 6, .29m, .24m),
        9 => new(10, 6, .65m, 0),
        10 => new(6, 5, .76m, .32m),
        11 => new(14, 9, .56m, 0),
        12 => new(5, 6, .57m, 0),
        13 => new(5, 6, .50m, .18m),
        14 => new(6, 9, .51m, 0),
        15 => new(9, 10, .53m, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(k))
    };

    // 真实境外订单。境外账户现金是上限，机具需求只在目标地变动。跨城择货仍由统一市场执行。
    private static decimal ForeignOrder(Cell x)
    {
        var b = x.B;
        var f = x.F;
        decimal share = f.K switch
        {
            Machines => .30m + (b.Target(f.C) ? (b.Policy.Demand - 1) * .75m : 0),
            Arcane => .28m, _ => 0
        };
        if (share <= 0) return 0;
        decimal position = b.Balance(Acct.Outside) - b.Get("Industry.foreignBase", b.Balance(Acct.Outside));
        decimal budget = Math.Clamp(1 + position / 23000000m, .05m, 1.55m);
        return Round(x.Gross * share * budget);
    }

    private static void Export(Cell x)
    {
        var b = x.B;
        var f = x.F;
        decimal value = Round(x.Read("foreign") * f.Price * (b.Target(f.C) ? b.Policy.Freight : 1));
        if (value <= 0) return;
        var sale = b.Buy(Acct.Outside, f.C, f.K, value, "境外商号收货");
        x.Write("foreignPaid", sale.Paid);
        x.Write("foreignShort", sale.Short);
    }

    private static void SettleSupplier(Cell x)
    {
        decimal outstanding = x.Read("payable");
        if (outstanding == 0) return;
        var seller = new Cell(x.B, x.B.Cities[(int)x.Read("sourceCity")].Firms[(int)x.Read("sourceSector")]);
        decimal paid = x.B.Pay(x.F.Account, seller.F.Account, outstanding, "付上期月结货款");
        x.Write("payable", outstanding - paid);
        seller.Write("receivable", seller.Read("receivable") - paid);
    }

    // 试验只给一张在账的月结票。市场先验资并按现货全额交割，卖方可把其中一部分转成商业信用。
    // 卖方真实退回同额现金，保留应收。下月买方偿付时只清账，不再记货物和销售。
    private static void Invoice(Cell x, int start)
    {
        if (x.Read("payable") != 0 || x.F.K is not (0 or 4 or 5)) return;
        for (int i = start; i < x.B.Shipments.Count; i++)
        {
            var row = x.B.Shipments[i];
            if (row.Industry is not (Crops or Machines) || row.Paid < 1) continue;
            var supplier = new Cell(x.B, x.B.Cities[row.From].Firms[row.Industry]);
            if (supplier.F.Arrears > 0) continue;
            decimal room = Positive(supplier.Cash - supplier.F.Normal * 1.2m);
            decimal term = x.B.Pay(supplier.F.Account, x.F.Account, Math.Min(room, row.Paid * .15m), "验收尾款转一月商信");
            if (term == 0) continue;
            supplier.Write("receivable", supplier.Read("receivable") + term);
            x.Write("sourceCity", row.From);
            x.Write("sourceSector", row.Industry);
            x.Write("payable", term);
            break;
        }
    }

    private readonly record struct Lot(decimal Units, decimal Cost);

    private static Lot Acquire(Cell x, decimal required, decimal budget)
    {
        var b = x.B;
        var f = x.F;
        var recipe = InputsFor(f.K);
        decimal available = x.Read("raw");
        decimal cost = x.Read("rawCost");
        decimal buy = Positive(required - available);
        decimal spending = 0, rerouted = 0, abroad = 0;
        if (buy > 0 && budget > 0)
        {
            decimal foreign = buy * recipe.Imported * (b.Target(f.C) ? b.Policy.Freight : 1);
            abroad = b.Pay(f.Account, Acct.Outside, Math.Min(budget, foreign), "境外燃料与专用原料");
            // 进口物资按基期等价量一比一折入综合投入，不给国内任何行业增加产量。
            if (abroad > 0) b.Foreign.Add(new(f.C, f.K, abroad, abroad, b.Payments.Count));
            spending += abroad;
            available += abroad;
            decimal domestic = buy - foreign;
            int start = b.Shipments.Count;
            // 农工企业需同时采购真实的商贸、金融经办、专业和市政服务。
            decimal services = f.K < 9 ? domestic * .25m : 0;
            domestic -= services;
            var first = Order(recipe.First, domestic * recipe.FirstShare);
            var second = Order(recipe.Second, domestic * (1 - recipe.FirstShare));
            if (services > 0)
            {
                Order(9, services * .36m);
                Order(11, services * .26m);
                Order(15, services * .38m);
            }
            // 缺货优先用异地同类库存。若统一市场仍未配齐，只允许一半短缺改用第二类替料。
            if (first.Short > 0 && second.Short == 0 && available < required)
            {
                var alternate = Order(recipe.Second, Math.Min(required - available, first.Short * .50m));
                rerouted = alternate.Units;
            }
            Invoice(x, start);
            cost += spending;
        }
        decimal used = Math.Min(available, required);
        decimal usedCost = available > used ? Round(cost * used / available) : cost;
        x.Write("raw", available - used);
        x.Write("rawCost", cost - usedCost);
        x.Write("purchases", spending);
        x.Write("substitute", rerouted);
        x.Write("imported", abroad);
        x.Write("missingInputs", required - used);
        return new(used, usedCost);

        Purchase Order(int k, decimal units)
        {
            decimal price = b.Cities[f.C].Firms[k].Price;
            decimal bid = Math.Min(Positive(budget - spending), units * price);
            var result = b.Buy(f.Account, f.C, k, bid, "生产原料与作业服务");
            spending += result.Paid;
            available += result.Units;
            return result;
        }
    }
}
