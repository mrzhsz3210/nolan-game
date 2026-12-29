namespace Nolan.EmpireEconomy;

public sealed partial class HomesModule
{
    // 五项顺序：食品、住房、取暖、日用、服务。第 27 章的三组试算权重。
    private static decimal Weight(int group, int k) => group switch
    {
        Farmer => k switch { 0 => .35m, 1 or 2 or 4 => .15m, _ => .20m },
        Professional => k switch { 0 => .28m, 1 => .27m, 2 => .12m, 3 => .15m, _ => .18m },
        _ => k switch { 0 => .35m, 1 => .30m, 2 => .15m, 3 => .12m, _ => .08m }
    };

    // 一类账单可对应几个真实的供给行业，权重是基期量。住房用修缮、经营和居住服务代理。
    private readonly record struct Part(int K, decimal Share);
    private static Part[] Parts(int k) => k switch
    {
        0 => [new(0, .45m), new(1, .23m), new(4, .32m)],
        1 => [new(8, .31m), new(9, .23m), new(12, .29m), new(11, .08m), new(5, .09m)],
        2 => [new(0, .44m), new(2, .18m), new(3, .02m), new(10, .12m), new(9, .12m), new(5, .12m)],
        3 => [new(5, .78m), new(4, .12m), new(9, .10m)],
        4 => [new(10, .33m), new(11, .15m), new(12, .18m), new(13, .26m), new(14, .08m)],
        _ => throw new ArgumentOutOfRangeException(nameof(k))
    };

    private static decimal[] Tags(Town town, Part[] parts)
    {
        var cost = new decimal[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            cost[i] = parts[i].Share * town.Firms[parts[i].K].Price;
        return cost;
    }

    private static decimal[] Prices(Town c, decimal housing)
    {
        var prices = new decimal[Goods];
        for (int k = 0; k < Goods; k++)
        {
            prices[k] = Tags(c, Parts(k)).Sum();
            Ensure(prices[k] > 0, "无有效零售价格");
        }
        // 常态预留 5% 房源，余量下降时提高实际住房支出。空房本身不产生货物。
        prices[1] *= 1 + Math.Max(0, c.Residents * 1.05m / Math.Max(1, housing) - 1);
        return prices;
    }

    private static decimal Buy(Book b, Town c, int k, string payer, decimal budget)
    {
        if (budget == 0) return 0;
        var parts = Parts(k);
        var prices = Tags(c, parts);
        var offers = Divide(budget, prices);
        decimal bought = 0;
        string why = payer == Acct.Home(c.Id) ? "家庭现付" : "商铺垫付";
        for (int i = 0; i < offers.Length; i++)
            if (offers[i] > 0)
            {
                var receipt = b.Buy(payer, c.Id, parts[i].K, offers[i], why);
                Ensure(receipt.Paid >= 0 && receipt.Paid <= offers[i], "成交超出本次委托");
                bought += receipt.Paid;
            }
        return bought;
    }

    private static void Shop(Book b, Town c, Family[] rows)
    {
        string home = Acct.Home(c.Id), merchant = Acct.Shop(c.Id);
        decimal[,] old = new decimal[Groups, Goods];
        var room = new decimal[Groups];
        foreach (var g in rows)
        {
            // 沿用每户 4 洛朗的账期上限，人数为按班薪酬与月薪折合的统计户数。
            room[g.Index] = Math.Max(0, R(g.Jobs * 4) - g.Debt.Sum());
            for (int k = 0; k < Goods; k++) old[g.Index, k] = g.Debt[k];
        }

        // 先留房租，再买食品和柴烛。按实收分配现金成交，再分配商铺有现款能承担的赊购。
        // 同一笔缺货不可换个付款人重复申购。所有柜台结完才还旧账，本月偿款只供下期使用。
        ReadOnlySpan<int> order = [1, 0, 2, 3, 4];
        foreach (int k in order)
        {
            string key = Key(c.Id) + $"s{k}.";
            var votes = new decimal[Groups];
            var asks = new decimal[Groups];
            decimal need = 0;
            for (int i = 0; i < Groups; i++)
            {
                decimal target = rows[i].Bills[k];
                need += target;
                votes[i] = Math.Min(target, rows[i].Cash);
                asks[i] = k == 1 ? 0 : Math.Min(room[i], target - votes[i]);
            }
            decimal money = votes.Sum(), advance = Math.Min(b.Balance(merchant), asks.Sum());
            var tabs = Divide(advance, asks);
            decimal paid = Buy(b, c, k, home, money);
            decimal credit = Buy(b, c, k, merchant, advance);
            var cashParts = Divide(paid, votes);
            var creditParts = Divide(credit, tabs);
            for (int i = 0; i < Groups; i++)
            {
                var g = rows[i];
                g.Cash -= cashParts[i];
                g.Outlay += cashParts[i];
                g.Credit += creditParts[i];
                g.Debt[k] += creditParts[i];
                room[i] -= creditParts[i];
                g.MoneyGap += g.Bills[k] - votes[i] - tabs[i];
                g.StockGap += votes[i] + tabs[i] - creditParts[i] - cashParts[i];
                Ensure(g.Cash >= 0 && room[i] >= 0, "本月超支");
            }
            decimal gap = need - money - advance;
            decimal missing = money + advance - paid - credit;
            c.CashSpent += paid;
            c.CreditSales += credit;
            c.Consumption += paid + credit;
            c.MoneyGap += gap;
            c.StockGap += missing;
            b.Set(key + "cash", paid);
            b.Set(key + "credit", credit);
            b.Set(key + "moneyGap", gap);
            b.Set(key + "stockGap", missing);
        }

        foreach (int k in order)
        {
            decimal returned = 0;
            for (int i = 0; i < Groups; i++)
            {
                var g = rows[i];
                decimal pay = Math.Min(g.Cash, old[i, k]);
                g.Cash -= pay;
                g.Repaid += pay;
                g.Debt[k] -= pay;
                returned += pay;
            }
            c.Repayment += returned;
            string key = Key(c.Id) + $"s{k}.";
            b.Set(key + "repaid", returned);
            b.Set(key + "owed", rows.Sum(g => g.Debt[k]));
        }
        Ensure(b.Pay(home, merchant, c.Repayment, "清偿商铺旧账") == c.Repayment, "偿旧现金不足");
    }
}
