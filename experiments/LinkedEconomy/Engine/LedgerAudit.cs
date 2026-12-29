using Elm;
using Nolan.Macro;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Linked;

/// <summary>在两城共同关账前，从各方的收付回单独立核账。所有货币比较均精确至赫勒。</summary>
internal static class LedgerAudit
{
    static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException("联合月账未平 · " + what);
    }

    public static void CrossCheck(Period row)
    {
        var (month, s, x, a, b) = row;
        var e = x.End;
        Check(s.Month + 1 == month && e.Month == month && a.City.Name == Sites.ElmCity && b.City.Name == Sites.ForgeCity &&
            a.Output.Input.Policy == x.Elm && b.Output.Input.Policy == x.Forge &&
            x.Elm.Month == month && x.Forge.Month == month, "期间或城市");
        var relief = a.Homes.Heavy.Relief + a.Homes.Other.Relief + b.Homes.Heavy.Relief + b.Homes.Other.Relief;
        var received = b.Homes.Heavy.Mutual + b.Homes.Other.Mutual;
        decimal holdings(CivicState q) => q.PublicCash + q.AidTransit + q.Unclaimed;
        Check(holdings(s) - holdings(e) == relief + x.FreightCost &&
            s.PublicCash == e.PublicCash + x.AidSent + x.FreightCost &&
            s.AidTransit + x.AidSent == e.AidTransit + x.AidArrived &&
            s.Unclaimed + x.AidArrived == e.Unclaimed + relief, "冬赈、调运与实领");
        Check(a.City.FoodLoss == x.Elm.CommonFoodLoss && b.City.FoodLoss == x.Forge.CommonFoodLoss &&
            x.Elm.ExtraFoodShare * a.Output.Input.Roster.Workers == x.FreightCost &&
            x.Forge.ExtraFoodShare == 0, "专项运力和常路供应分别结算");
        Check(s.ElmFund - e.ElmFund == x.UnionSent + a.Homes.Heavy.Mutual + a.Homes.Other.Mutual &&
            s.UnionTransit + x.UnionSent == x.UnionArrived + e.UnionTransit &&
            s.ForgeFund + x.UnionArrived == received + e.ForgeFund, "工会间汇款与到户");
        Ledger.Check(e.PublicCash, e.AidTransit, e.Unclaimed, e.ElmFund, e.ForgeFund, e.UnionTransit,
            x.AidSent, x.AidArrived, x.Approved, x.FreightCost, x.UnionSent, x.UnionArrived);
    }

    public static void Town(TownRecord town, HomeState start, FirmState employer)
    {
        var (output, homes, close) = town;
        var input = output.Input;
        var d = input.Policy;
        int t = d.Month;
        var city = town.City;
        var before = employer.City;
        var who = d.City + " " + t + " · ";
        Check(close.End.Month == t && start.Month == t - 1 && employer.Month == start.Month &&
            homes.End.Month == t && output.Start == employer && input.Roster.City == d.City &&
            city.Name == d.City && start.City == d.City && homes.End.City == d.City, who + "月份或区域错配");
        Check(homes.Heavy.Count == input.Roster.Heavy && homes.Heavy.Count + homes.Other.Count == input.Roster.Workers &&
            homes.Heavy.Workdays + homes.Other.Workdays == input.Workdays &&
            homes.Heavy.CashPay + homes.Other.CashPay == input.CashPay, who + "工日与工资分配");
        Check(output.Earned - output.Deferred + output.ArrearsPaid == input.CashPay &&
            close.End.Payable == employer.Payable + output.Deferred - output.ArrearsPaid &&
            output.ArrearsPaid <= employer.Payable && output.Deferred <= output.Earned, who + "企业欠薪");
        Ledger.Check(close.End.Payable, close.LocalRevenue, output.Earned, input.CashPay, output.Deferred,
            output.ArrearsPaid, town.Savings, town.Owed);
        Group(homes.Heavy, start.Heavy, homes.End.Heavy, d.Relief.Heavy, d.Mutual.Heavy);
        Group(homes.Other, start.Other, homes.End.Other, d.Relief.Other, d.Mutual.Other);
        Check(start.Heavy.Savings + start.Other.Savings + input.CashPay + d.Relief.Total + d.Mutual.Total
            == town.Savings + town.Paid + town.Recovered, who + "原积蓄与可用现金");
        Check(start.Heavy.Owed + start.Other.Owed + town.NewCredit == town.Owed + town.Recovered,
            who + "两组跨月的赊欠");
        int lane = 2 * ((int)(d.City == Sites.ElmCity ? Industry.Milling : Industry.Machinery) - 1);
        Check(city.Deposits[lane] == town.Savings && city.Savings == city.Deposits.Sum() &&
            city.Savings - before.Savings == city.NetSaved, who + "积蓄结转");
        Check(city.Income == city.SectorPay - output.Deferred + output.ArrearsPaid &&
            city.Given == d.Relief.Total + d.Mutual.Total &&
            city.Income + city.Given == city.Counters.Sum(shop => shop.Collected) + city.NetSaved + city.Reserve,
            who + "城市现金");
        Check(city.Retail == close.Combined.Sum(x => x.Sales) && city.Retail + city.Unmet == city.Needs &&
            city.ShortOfCash == close.Combined.Sum(x => x.CashGap) &&
            city.MissingGoods == close.Combined.Sum(x => x.MissingGoods), who + "城市销售、缺钱和缺货");
        Check(city.Counters.Length == 5 && homes.Receipts.Length == 5 && close.Combined.Length == 5,
            who + "柜台数");
        for (int k = 0; k < 5; ++k)
        {
            var x = homes.Receipts[k];
            var all = close.Combined[k];
            var old = t == 1 ? new Shop(city.Name, (Counter)k) : before.Counters[k].Next;
            var shop = city.Counters[k];
            var heavy = homes.Heavy.Bill.Lines[k];
            var other = homes.Other.Bill.Lines[k];
            Check(x.Category == (Counter)k && x.Month == t && x.City == d.City && x.PriceIndex == input.Indices[k] &&
                all.PriceIndex == x.PriceIndex && x.Cash == heavy.Cash + other.Cash && x.CreditSales == heavy.Tab + other.Tab &&
                x.Repaid == heavy.PaidBack + other.PaidBack && x.Sales + x.MissingGoods + x.CashGap == input.Needs[k] &&
                x.Sales == x.Cash + x.CreditSales && x.Sales <= input.Shelf[k], who + "分户货款 " + k);
            Check(old.Close(all, 1) == shop && shop.Next.Owed == heavy.Balance + other.Balance &&
                all.Cash >= x.Cash && all.Repaid == x.Repaid && all.CreditSales == x.CreditSales &&
                all.Sales - x.Sales == all.Cash - x.Cash, who + "应收与实领 " + k);
        }
        // 本期的消费不能回写本期生产。核对行业确实使用上月信号。
        Check(city.Sectors.Single(s => s.Branch == Industry.Commerce).Orders == before.NextOrder &&
            city.Sectors.Single(s => s.Branch == Industry.HouseholdServices).Orders == before.ServiceOrder,
            who + "已结交易的次期订单");
        var expected = city.Name == Sites.ForgeCity ? .65m * before.GoodsOrder + .35m : before.GoodsOrder;
        Check(city.Sectors.Single(s => s.Branch == Industry.LightIndustry).Orders == expected,
            who + "轻工业采购");
    }

    static void Group(GroupMonth g, Book start, Book end, decimal relief, decimal mutual)
    {
        static bool Same(Book a, Book b) => a.Savings == b.Savings && a.Debt.SequenceEqual(b.Debt);
        var bill = g.Bill;
        bill.Audit();
        Check(Same(bill.Start, start) && Same(bill.End, end) &&
            g.Relief == relief && g.Mutual == mutual && bill.Income == g.CashPay && bill.Grant == relief + mutual &&
            bill.Need == bill.Lines.Sum(x => x.Need) && bill.Extra == 0 && bill.Kind == 0 &&
            bill.Lines.All(x => x.Cash >= 0 && x.Tab >= 0 && x.Gap >= 0 && x.Missing >= 0), "跨月分组账");
    }
}
