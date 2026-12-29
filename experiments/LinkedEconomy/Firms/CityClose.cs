using System.Collections.Immutable;
using Elm;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Linked;

public static partial class FirmEngine
{
    public static Closeout Close(Output output, HomeMonth homes)
    {
        var input = output.Input;
        var d = input.Policy;
        var city = output.Produced;
        int j = Target(city.Name);
        int lane = 2 * j;
        ValidateReturn(output, homes, lane);

        // 将目标临工从原模型的收入、需要和期初积蓄里同时剔除，保留同业固定工和其他 30 组。
        // 剩余居民按原模型现购。使用空柜台仅提取其分项小票，旧应收只进下方真实柜台一次。
        var sector = city.Sectors[j];
        var fixedOnly = sector with
        {
            Payroll = sector.Payroll - sector.TemporaryPay, TemporaryPay = 0, StandardTemporary = 0
        };
        var population = city with
        {
            Sectors = city.Sectors.SetItem(j, fixedOnly), Counters = [],
            Deposits = city.Deposits.SetItem(lane, 0), Savings = city.Savings - city.Deposits[lane]
        };
        var rest = new Households(population).Close(Baseline, 0);
        var receipts = new Purchase[CategoryCount];
        var counters = ImmutableArray.CreateBuilder<Reorder>(CategoryCount);
        for (int k = 0; k < CategoryCount; k++)
        {
            var local = rest.Counters[k];
            var added = homes.Receipts[k];
            var price = input.Indices[k];
            // 原柜台的未购与寻货量已按基价折算，还原到本期洛朗后再合并。
            var ticket = added with
            {
                Sales = local.Collected + added.Sales, Cash = local.Collected + added.Cash,
                CashGap = Post(local.CannotAfford * price / 100) + added.CashGap,
                MissingGoods = Post(local.SourcingRequest * price / 100) + added.MissingGoods
            };
            var shop = city.Counters.IsEmpty ? new Shop(city.Name, (Counter)k) : city.Counters[k].Next;
            var result = shop.Close(ticket, 1);
            if (result.Next.Owed != homes.End.Heavy.Debt[k] + homes.End.Other.Debt[k])
                throw new InvalidOperationException("Outstanding trade credit disagrees with households.");
            counters.Add(result);
            receipts[k] = ticket;
        }

        var lines = counters.MoveToImmutable();
        var a = homes.Heavy.Bill;
        var b = homes.Other.Bill;
        decimal sales = receipts.Sum(x => x.Sales);
        decimal need = rest.Needs + a.Need + b.Need;
        decimal missing = rest.MissingGoods + a.Missing + b.Missing;
        decimal gap = rest.Unmet + a.Short + b.Short;
        decimal aid = d.Relief.Total + d.Mutual.Total;
        decimal income = rest.Income + input.CashPay;
        decimal saved = homes.End.Heavy.Savings + homes.End.Other.Savings;
        var deposits = rest.Deposits.SetItem(lane, saved);
        decimal balance = deposits.Sum();
        decimal net = balance - city.Savings;

        if (sales != rest.Retail + a.Sales + b.Sales || sales + gap + a.Kind + b.Kind != need ||
            gap != receipts.Sum(x => x.CashGap + x.MissingGoods) ||
            income + aid != lines.Sum(x => x.Collected) + net + rest.Reserve ||
            net != rest.NetSaved + a.Saved + b.Saved ||
            income + output.Deferred != city.SectorPay + output.ArrearsPaid)
            throw new InvalidOperationException("City and household accounts do not reconcile.");

        // 次月仅按有货的有效需求和可负担补单调整。偿旧欠补现金，不能虚增销售。
        decimal demand = lines.Sum(x => x.RealSales + x.CannotAfford);
        decimal feedback = Baseline.Feedback;
        decimal order = demand == 0 ? 1 : 1 - feedback * (1 - lines.Sum(x => x.Funded) / demand);
        var closed = city with
        {
            Counters = lines, Income = income, Given = aid, Retail = sales, Needs = need,
            MissingGoods = missing, Unmet = gap, Deposits = deposits, Savings = balance,
            Reserve = rest.Reserve, NetSaved = net, Withdrew = rest.Withdrew + Math.Max(0, -a.Saved) + Math.Max(0, -b.Saved),
            NextOrder = order, FoodOrder = lines[(int)Counter.Food].Signal(feedback),
            GoodsOrder = lines[(int)Counter.Goods].Signal(feedback),
            ServiceOrder = lines[(int)Counter.Services].Signal(feedback),
            Stability = Prices.Stability((sales + a.Kind + b.Kind) / need, city.Normal, .80m + .01m * city.OpenedPlaces),
            Risk = rest.Risk
        };
        var settled = CityAccounts(closed, output.Start.City, CalendarMonth(d.Month));
        return new(new(d.Month, settled, output.Deferred), receipts, settled.NewTaxes);
    }

    private static void ValidateReturn(Output output, HomeMonth homes, int lane)
    {
        var x = output.Input;
        var d = x.Policy;
        var city = output.Produced;
        CheckStart(output.Start, d);
        if (homes.End.Month != d.Month || homes.End.City != d.City || city.Name != d.City ||
            x.Roster != GetRoster(d.City) || homes.Receipts.Length != CategoryCount ||
            x.Indices.Length != CategoryCount || x.Needs.Length != CategoryCount || x.Shelf.Length != CategoryCount ||
            output.Start.Payable != output.ArrearsPaid || output.Earned != city.Sectors[lane/2].TemporaryPay ||
            output.Deferred != Post(output.Earned * d.Defer) ||
            x.CashPay != output.Earned - output.Deferred + output.ArrearsPaid)
            throw new ArgumentException("Unmatched wage or monthly return.");

        var a = homes.Heavy;
        var b = homes.Other;
        if (a.Count != x.Roster.Heavy || a.Count + b.Count != x.Roster.Workers ||
            a.Workdays < 0 || b.Workdays < 0 || Math.Abs(a.Workdays + b.Workdays - x.Workdays) > .000001m ||
            a.CashPay + b.CashPay != x.CashPay || a.Relief != d.Relief.Heavy || b.Relief != d.Relief.Other ||
            a.Mutual != d.Mutual.Heavy || b.Mutual != d.Mutual.Other ||
            a.Bill.Start.Savings + b.Bill.Start.Savings != output.Start.City.Deposits[lane])
            throw new ArgumentException("Wrong population, wage, opening savings or grant.");
        CheckGroup(a, homes.End.Heavy);
        CheckGroup(b, homes.End.Other);

        var prices = city.Prices;
        decimal[] effective = [prices.Food, prices.Housing, prices.Heating, prices.Clothing, prices.Services];
        for (int k = 0; k < CategoryCount; k++)
        {
            var first = a.Bill.Lines[k];
            var second = b.Bill.Lines[k];
            var ticket = homes.Receipts[k];
            decimal opening = city.Counters.IsEmpty ? 0 : city.Counters[k].Next.Owed;
            if (a.Bill.Start.Debt[k] + b.Bill.Start.Debt[k] != opening ||
                ticket.Category != (Counter)k || ticket.Month != d.Month || ticket.City != d.City ||
                first.Id != k || second.Id != k || ticket.PriceIndex != effective[k] ||
                x.Indices[k] != effective[k] || first.Index != effective[k] || second.Index != effective[k] ||
                first.Need + second.Need != x.Needs[k] || ticket.Sales + ticket.CashGap > x.Shelf[k] ||
                ticket.Sales != first.Sales + second.Sales || ticket.Cash != first.Cash + second.Cash ||
                ticket.CreditSales != first.Tab + second.Tab || ticket.Repaid != first.PaidBack + second.PaidBack ||
                ticket.CashGap != first.Gap + second.Gap || ticket.MissingGoods != first.Missing + second.Missing)
                throw new ArgumentException("Return differs from the posted price, quantity or cash book.");
        }

        static void CheckGroup(GroupMonth group, Book end)
        {
            var bill = group.Bill;
            if (bill.Lines.Length != CategoryCount || bill.Start.Debt.Length != CategoryCount ||
                bill.End.Debt.Length != CategoryCount || bill.Extra != 0 ||
                bill.Income + bill.Grant != group.CashPay + group.Relief + group.Mutual ||
                end.Savings != bill.End.Savings || !end.Debt.SequenceEqual(bill.End.Debt))
                throw new ArgumentException("Unmatched household books.");
            bill.Audit();
        }
    }
}
