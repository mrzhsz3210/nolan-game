using Nolan.Core.Winter.Economy;

namespace Nolan.EmpireEconomy;

public sealed partial class FiscalModule
{
    // 年度通知以实收为基数，只保存仍未结清的旧通知，补缴时沿用各自的专款起算点。
    private static void PrepareLevy(Fund g)
    {
        var b = g.B;
        var town = g.City!;
        if (b.Calendar == 1)
        {
            if (g["Assessed"] > g["PaidYtd"])
            {
                int year = b.Year - 1;
                if (g["OldLevy"] == 0) g["Oldest"] = year;
                g[$"Due.{year}"] = g["Assessed"] - g["PaidYtd"];
                g[$"Free.{year}"] = Math.Max(0, Settlement.Post(g["Basis"] * .05m) - g["PaidYtd"]);
                g["OldLevy"] += g[$"Due.{year}"];
            }
            g["Basis"] = town.LastRevenue;
            g["Assessed"] = TaxSchedule.Old.Assess(Zero(town.LastRevenue));
            g["PaidYtd"] = g["RevenueYtd"] = 0;
        }
        int quarters = (b.Calendar + 1) / 3;
        g["Call"] = g["OldLevy"] + Round(g["Assessed"] * quarters / 4) - g["PaidYtd"];
        // 上期财政关账后，企业仍向家庭、国外和投资方售货。本期融资与还本发生前，只认有
        // 库存出库对应的净回款（扣除同期自付设备、修理费），报损和应收本身不能单独作为成交。
        foreach (var f in town.Firms.Where(f => Taxable(f.K)))
        {
            int k = f.K;
            decimal cash = Math.Max(0, b.Balance(f.Account) - g[$"Balance.{k}"]);
            decimal goods = Math.Max(0, g[$"Stock.{k}"] - f.Stock);
            g[$"Late.{k}"] = Math.Min(cash, Round(goods * g[$"Price.{k}"]));
        }
    }

    private static void Remit(Fund g, Fund central)
    {
        var b = g.B;
        var town = g.City!;
        // 上缴本身有单独法定依据。留足本月已排的地方救济，未付部分跟踪到下一期。
        decimal available = Math.Max(0, g.Spendable - g["SocialPlan"]);
        decimal sent = b.Pay(g.Account, Acct.Central, Math.Min(available, g["Call"]), "地方实缴");
        town.Remitted = sent;
        decimal remaining = sent, designated = 0;
        if (g["OldLevy"] > 0 && remaining > 0)
        {
            for (int year = (int)g["Oldest"]; year < b.Year && remaining > 0; year++)
            {
                decimal paid = Math.Min(remaining, g[$"Due.{year}"]);
                remaining -= paid;
                g["OldLevy"] -= paid;
                decimal free = Math.Min(g[$"Free.{year}"], paid);
                designated += paid - free;
                g[$"Free.{year}"] -= free;
                g[$"Due.{year}"] -= paid;
                if (g[$"Due.{year}"] == 0)
                {
                    g.Remove($"Due.{year}");
                    g.Remove($"Free.{year}");
                    g["Oldest"] = year + 1;
                }
            }
        }
        var current = new Levy(g["Basis"], g["Assessed"], g["PaidYtd"]);
        var after = current.Pay(Zero(remaining));
        designated += after.Designated - current.Designated;
        g["PaidYtd"] = after.Paid;
        g["Designated"] = designated;
        g["Pending"] = g["Call"] - sent;
        g["PaidOld"] = sent - remaining;
        central["Designated"] += designated;
        // 已由一般资金垫付的本年民生优先冲回，不重发给居民。
        decimal offset = Math.Min(central["Advance"], designated);
        central["Advance"] -= offset;
        central["Restricted"] += designated - offset;
        if (b.Calendar == 12 && g["Pending"] > 0)
            g.Note(FormattableString.Invariant($"{town.Name} 尚有 {g["Pending"]:F2} 洛朗待缴，按原年度通知结转。"));
    }

    private static bool Taxable(int k) => k is >= 3 and <= 12 or 14;

    private static void CutOff(Fund g)
    {
        foreach (var f in g.City!.Firms.Where(f => Taxable(f.K)))
        {
            g[$"Balance.{f.K}"] = g.B.Balance(f.Account);
            g[$"Stock.{f.K}"] = f.Stock;
            g[$"Price.{f.K}"] = f.Price;
        }
    }

    // 分别从实际纳税人收取。未付额归原企业，下次先收旧欠，实收的年度才进入上缴基数。
    private static decimal Charge(Fund g, Firm f, decimal assessed, string key, string reason)
    {
        decimal due = g[key] + assessed;
        if (due == 0) return 0;
        // 现金困难的行业执行缓征，保留约半个月的当期工资周转。税单不因缓征而核销。
        decimal payrollBuffer = Round(f.Payroll * .50m);
        decimal collectible = Math.Max(0, g.B.Balance(f.Account) - payrollBuffer);
        decimal paid = g.B.Pay(f.Account, g.Account, Math.Min(collectible, due), reason);
        if (paid == due) g.Remove(key); else g[key] = due - paid;
        f.Tax += paid;
        g["Uncollected"] += due - paid;
        return paid;
    }

    private static void Collect(Fund g)
    {
        var t = g.City!;
        var firms = t.Firms;
        int month = g.B.Calendar;
        var sources = Receipts.Assess(WinterCalibration.Cities[t.Id]);
        // 地籍不随歉收改写。市产按原租约规模及实际在岗占用。工商合并上期晚到净回款和本期已成交额。
        var land = Divide(MonthPart(sources.Land, month), firms.Take(3).Select(f => f.Annual).ToArray());
        var rent = Divide(MonthPart(sources.Property, month), firms.Select(f => f.Annual).ToArray());
        decimal normal = firms.Where(f => Taxable(f.K)).Sum(f => f.Normal);
        decimal rate = normal > 0 ? Math.Min(.20m, sources.Commerce / (normal * 12)) : 0;
        decimal ground = 0, property = 0, trade = 0;
        g["Uncollected"] = 0;
        foreach (var f in firms)
        {
            int k = f.K;
            if (k < 3) ground += Charge(g, f, land[k], $"Land.{k}", "田亩地税");
            if (Taxable(k))
                trade += Charge(g, f, Round((f.Sales + g[$"Late.{k}"]) * rate), $"Trade.{k}", "工商税费");
            decimal occupied = f.BaseJobs > 0 ? Math.Min(1m, (decimal)f.Jobs / f.BaseJobs) : 0;
            property += Charge(g, f, Round(rent[k] * occupied), $"Rent.{k}", "市产租约");
        }
        g["Land"] = ground;
        g["Commerce"] = trade;
        g["Property"] = property;
        t.Revenue = ground + trade + property;
        g["RevenueYtd"] += t.Revenue;
        if (month == 12) t.LastRevenue = g["RevenueYtd"];
    }

    private static void CollectCentral(Book b)
    {
        // 邮运结余及其他经常性特许收入。两项由国内承办方支付，不从境外账户凭空取款。
        var g = new Fund(b);
        g["Uncollected"] = 0;
        decimal postal = CollectLine(10, 630_000, "邮运净余");
        decimal other = CollectLine(9, 420_500, "中央商贸特许收入");
        g["Postal"] = postal;
        g["Other"] = other;
        b.State.ExternalRevenue = postal + other;

        decimal CollectLine(int k, decimal annual, string reason)
        {
            var weights = b.Cities.Select(t => t.Firms[k].Annual).ToArray();
            if (weights.Sum() == 0) return 0;
            var shares = Divide(MonthPart(annual, b.Calendar), weights);
            decimal sum = 0;
            foreach (var town in b.Cities)
                sum += Charge(g, town.Firms[k], shares[town.Id], $"Concession.{town.Id}.{k}", reason);
            return sum;
        }
    }
}
