namespace Nolan.EmpireEconomy;

public sealed partial class HomesModule
{
    // 基本生活、旧账均已处理。可取消的改善计划只在付款交货后计入消费。
    // renewal 记待换的耐用品基期等价量，既非现金也非银行存款。到货才消耗，积压有上限。
    private static void Improve(Book b, Town c, Family[] rows, decimal[] prices)
    {
        string key = Key(c.Id);
        decimal[,] planned = new decimal[Goods, Groups], durable = new decimal[Goods, Groups];
        decimal[] units = new decimal[Groups], renewed = new decimal[Groups], upgraded = new decimal[Groups];
        decimal purchasePlan = 0;
        foreach (var g in rows)
        {
            int i = g.Index;
            decimal baseUnits = 0;
            for (int k = 0; k < Goods; k++) baseUnits += g.Bills[k] / prices[k];
            units[i] = Math.Min(.90m * baseUnits, b.Get(g.Key + "renewal") + baseUnits * .32m);
            if (g.Credit > 0 || g.Debt.Sum() > 0 || g.MoneyGap > 0) continue;

            // 留下没买到的款项与一月日用。存款可算储备，但未提现不能付货款。
            decimal free = Math.Max(0, g.Cash - g.StockGap - Math.Max(0, g.Need - g.Deposit));
            decimal budget = R(Math.Min(g.Need * 2.50m, free * .48m));
            // 约三分之一用于住房修缮、炉灯与衣具更新。普通改善还包括餐桌、住处、取暖和出行。
            decimal quote = prices[1] * .40m + prices[2] * .25m + prices[3] * .35m;
            decimal refresh = R(Math.Min(units[i] * quote, budget * .33m));
            decimal better = R(Math.Min(g.Need * 1.675m, budget - refresh));
            var repairs = Divide(refresh, [0, .40m * prices[1], .25m * prices[2], .35m * prices[3], 0]);
            var choice = Divide(better, [52, 13, 13, 7, 15]);
            for (int k = 0; k < Goods; k++)
            {
                durable[k, i] = repairs[k];
                planned[k, i] = choice[k] + repairs[k];
            }
            purchasePlan += refresh + better;
        }

        decimal total = 0;
        for (int k = 0; k < Goods; k++)
        {
            decimal[] offers = new decimal[Groups];
            for (int i = 0; i < Groups; i++) offers[i] = planned[k, i];
            decimal paid = Buy(b, c, k, Acct.Home(c.Id), offers.Sum());
            var split = Divide(paid, offers);
            for (int i = 0; i < Groups; i++)
            {
                var part = split[i];
                var replaced = Math.Min(part, durable[k, i]);
                units[i] -= replaced / prices[k];
                renewed[i] += replaced;
                upgraded[i] += part;
                rows[i].Cash -= part;
                rows[i].Need += part;
                rows[i].Outlay += part;
            }
            total += paid;
            string field = key + $"s{k}.";
            b.Set(field + "cash", b.Get(field + "cash") + paid);
            b.Set(field + "improved", paid);
        }
        for (int i = 0; i < Groups; i++)
        {
            b.Set(rows[i].Key + "renewal", Math.Max(0, units[i]));
            b.Set(rows[i].Key + "replacement", renewed[i]);
            b.Set(rows[i].Key + "improved", upgraded[i]);
        }
        c.Need += total;
        c.Consumption += total;
        c.CashSpent += total;
        b.Set(key + "replacement", renewed.Sum());
        b.Set(key + "improved", total);
        b.Set(key + "postponed", purchasePlan - total);
    }
}
