using Nolan.Core.Winter.Economy;

namespace Nolan.EmpireEconomy;

public sealed partial class FiscalModule
{
    // 月初、月末共用同一组预算份额。下达现价预算，Industry 按价格折成基期量，验收只认实际成交。
    private readonly record struct Order(Fund Buyer, int City, int Sector, decimal Amount, bool Social);
    private static IEnumerable<Order> Orders(Fund central, Fund[] towns)
    {
        var residents = towns.Select(g => (decimal)g.City!.BaseResidents).ToArray();
        var sharedCare = Divide(central["SocialPlan"] - central["AidCap"], residents);
        var centralOrders = Divide(central["OrdinaryPlan"], residents);
        foreach (var g in towns)
        {
            int c = g.City!.Id;
            yield return new(central, c, 13, sharedCare[c], true);
            // 邮运、行政与国防、公共建设、科研、机动采购，按首年非民生、非利息授权比例。
            var projects = Divide(centralOrders[c], 63, 130, 55, 6, 27.6m);
            yield return new(central, c, 10, projects[0], false);
            yield return new(central, c, 15, projects[1], false);
            yield return new(central, c, 8, projects[2], false);
            yield return new(central, c, 14, projects[3], false);
            yield return new(central, c, 6, projects[4], false);
            yield return new(g, c, 13, g["SocialPlan"] - g["AidCap"], true);
            var local = Divide(g["OrdinaryPlan"], 30, 14, 16, 14, 8, 10, 8);
            yield return new(g, c, 15, local[0], false);
            yield return new(g, c, 13, local[1], false);
            yield return new(g, c, 8, local[2], false);
            yield return new(g, c, 10, local[3], false);
            yield return new(g, c, 5, local[4], false);
            yield return new(g, c, 6, local[5], false);
            yield return new(g, c, 14, local[6], false);
        }
    }

    private static void PlanOrders(Book b, Fund central, Fund[] towns)
    {
        central["Designated"] = 0;
        decimal winterShare = b.Calendar is 11 or 12 or 1 or 2 ? .45m : .30m;
        decimal cashShare = Math.Clamp(winterShare * (b.Active ? b.Policy.Aid : 1), 0, 1);
        foreach (var g in towns.Append(central))
        {
            g["Bought"] = g["Granted"] = g["Unavailable"] = g["NoFunds"] = 0;
            decimal winter = Math.Min(g["SocialPlan"], g["WinterPlan"]);
            g["AidCap"] = Round((g["SocialPlan"] - winter) * cashShare) + winter;
        }
        foreach (var order in Orders(central, towns))
        {
            var f = b.Cities[order.City].Firms[order.Sector];
            f.PublicOrder += order.Amount;
        }
    }

    private static void SocialExpense(Fund g, decimal amount)
    {
        g["SocialYtd"] += amount;
        if (g.City != null) return;
        decimal reserved = Math.Min(g["Restricted"], amount);
        g["Restricted"] -= reserved;
        g["Advance"] += amount - reserved;
    }

    private static void Assist(Book b, Fund central, Fund[] towns)
    {
        // 常规低收入户按基期工资的 5% 估计需要。另加本月未领的正常工资，补发会减少当期需要。
        // 先有地方实付，中央只在余下的已核困难中分配，资金不足时按同口径比例分摊。
        var gaps = new decimal[towns.Length];
        foreach (var g in towns)
        {
            var t = g.City!;
            decimal regular = t.Firms.Sum(f => f.BaseWage * f.BaseJobs);
            decimal missing = Math.Max(0, regular - t.Firms.Sum(f => f.Wages));
            g["Eligible"] = Round(regular * .05m + missing);
            g["Verified"] = Round(g["Eligible"] * .9m);
            decimal local = Math.Min(g["Verified"], g["AidCap"]);
            g["ApprovedAid"] = local;
            g["Granted"] = b.Pay(g.Account, Acct.Home(t.Id), Math.Min(local, g.WelfareCash), "市库救济实领");
            g["NoFunds"] += local - g["Granted"];
            SocialExpense(g, g["Granted"]);
            gaps[t.Id] = g["Verified"] - g["Granted"];
        }
        decimal approved = Math.Min(central["AidCap"], gaps.Sum());
        central["ApprovedAid"] = approved;
        decimal released = Math.Min(central.WelfareCash, approved);
        central["NoFunds"] += approved - released;
        var apportioned = Divide(released, gaps);
        foreach (var g in towns)
        {
            var t = g.City!;
            decimal paid = b.Pay(Acct.Central, Acct.Home(t.Id), apportioned[t.Id], "中央救济实领");
            central["Granted"] += paid;
            SocialExpense(central, paid);
            t.AidPaid = g["Granted"] + paid;
            g["CentralGrant"] = paid;
            g["Unserved"] = g["Eligible"] - t.AidPaid;
        }
        b.State.AidPaid = towns.Sum(g => g.City!.AidPaid);
        central["WinterPaid"] = Math.Max(0, central["Granted"] - (central["AidCap"] - central["WinterPlan"]));
        if (central["WinterPaid"] > 0)
            central.Note(FormattableString.Invariant($"上年民生专款中 {central["WinterPaid"]:F2} 洛朗已按新预算补发冬赈，计入本月实领。"));
    }

    private static void Deliver(Book b, Fund central, Fund[] towns)
    {
        Assist(b, central, towns);
        // 同一出资方现金不够时先保民生，再按比例缩减可拆分的普通采购。供应不足不伪装成支出或公债。
        foreach (bool social in new[] { true, false })
        {
            foreach (var g in towns.Append(central))
            {
                g["Orders"] = social ? g["SocialPlan"] - g["AidCap"] : g["OrdinaryPlan"];
                decimal available = social ? g.WelfareCash : g.Spendable;
                g["Financed"] = Math.Min(available, g["Orders"]);
                g["NoFunds"] += g["Orders"] - g["Financed"];
                g["Scheduled"] = 0;
            }
            foreach (var order in Orders(central, towns))
            {
                if (order.Social != social || order.Amount == 0) continue;
                var g = order.Buyer;
                decimal through = g["Scheduled"] + order.Amount;
                decimal amount = Round(through * g["Financed"] / g["Orders"])
                    - Round(g["Scheduled"] * g["Financed"] / g["Orders"]);
                g["Scheduled"] = through;
                if (amount == 0) continue;
                var purchase = b.Buy(g.Account, order.City, order.Sector, amount, social ? "民生服务采购" : "公共采购");
                g["Bought"] += purchase.Paid;
                g["Unavailable"] += amount - purchase.Paid;
                if (social) SocialExpense(g, purchase.Paid);
            }
        }
        foreach (var g in towns) g.City!.PublicBuy = g["Bought"];
        b.State.PublicBuy = central["Bought"];
    }
}
