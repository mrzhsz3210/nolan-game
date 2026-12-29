using Elm;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;

namespace Nolan.Linked;

public static partial class HomeEngine
{
    /// <summary>可由联合入口调用。仅需合同、旧账本和原商户模型，不依赖联调其他模块。</summary>
    public static void Check()
    {
        CheckHundred();
        CheckPayAndSupport();
        CheckPurchaseOrder();
        CheckQuietRoster();
        CheckTwoYears();
    }

    private static void Expect(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("Homes: " + name);
    }

    private static void Reject(Action attempt, string name)
    {
        try { attempt(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Homes accepted " + name);
    }

    private static void CheckHundred()
    {
        // 第 06 章第 11、13 组按工日不均分配，与联调的家庭负担差异分开验算。
        Hundred.Roll Trial(int mode = 0, bool credit = false, bool shortage = false, bool collect = true)
            => Hundred.Run(false, mode, credit, shortage, 0, collect);
        Expect(Hundred.Run(true, 0, false, false, 0, false).First is
            { Pay: 2400, Sales: 2400, Cash: 2400, Short: 0 }, "even work");
        Expect(Trial().First is { Pay: 2400, Sales: 2320, Saved: 80, Short: 80, ShortHomes: 20 }, "uneven work");
        Expect(Trial(1).First is { Grant: 80, Sales: 2336, Saved: 144, Short: 64 } &&
            Trial(2).First is { Grant: 80, Sales: 2400, Saved: 80, Short: 0 }, "equal and verified");
        var late = Trial(4, true);
        Expect(late.First is { Grant: 0, Sales: 2400, Credit: 80, Cash: 2320, Saved: 80 } &&
            late.Groups.Single(g => g.Count == 80).First is { Saved: 1, Credit: 0 } &&
            late.Groups.Single(g => g.Count == 20).First is { Saved: 0, Credit: 4 } &&
            late.Second is { Grant: 80, Cash: 2400, Sales: 2400, Repaid: 80, Collected: 2480, Owed: 0 },
            "old receipts and household ownership");
        Expect(Trial(4, true, collect: false).Second is { Grant: 0, Repaid: 0, Owed: 80 } &&
            Trial(5).First is { Grant: 0, Gap: 80 } &&
            Trial(7, shortage: true).First is { Grant: 0, Kind: 80, Missing: 320 }, "unclaimed and in kind");
    }

    // 六户中的一户承担五份冬月篮子的两成，正好得到第 06 章的三口冬月账。
    private static HomeInput WinterInput(int month, int shifts, decimal pay, decimal mutual = 0,
        decimal relief = 0, decimal otherRelief = 0)
    {
        var roster = new Roster(Sites.ForgeCity, 6, 1, 144);
        var policy = new Directive(month, roster.City, Math.Max(0, 24 - shifts), 0, 1, 0,
            new(relief, otherRelief), new(mutual));
        var needs = Ledger.Winter.Select(x => x * 5).ToArray();
        return new(roster, policy, 6 * shifts, pay, needs, [.. needs], Ledger.Par);
    }

    private static void CheckPayAndSupport()
    {
        var order = new Choices();
        var first = WinterInput(1, 20, 120, mutual: 2);
        var start = Open(first.Roster);
        var paid = Close(start, first, order);
        Expect(paid.Heavy is { Workdays: 20, CashPay: 20, Mutual: 2, Relief: 0,
            Bill: { Income: 20, Grant: 2, Need: 24, Cash: 22, Credit: 2, Short: 0 } } &&
            paid.Other is { CashPay: 100, Mutual: 0, Relief: 0, Bill: { Saved: 4 } }, "actual mutual aid");
        var resume = Close(paid.End, WinterInput(2, 24, 144), order);
        Expect(resume.Heavy.Bill is { Sales: 24, Returned: 0, End.Owed: 2 }, "resume without surplus");
        var extra = Close(resume.End, WinterInput(3, 26, 156), order with { Credit = false });
        Expect(extra.Heavy.Bill is { Sales: 24, Cash: 24, Returned: 2, End.Owed: 0 } &&
            extra.Receipts.Sum(x => x.Sales) == 120 && extra.Receipts.Sum(x => x.Repaid) == 2,
            "repaid after earning more");

        var waiting = Close(start, WinterInput(1, 20, 120), order with { Relief = ReliefMode.Late });
        var after = Close(waiting.End, WinterInput(2, 24, 144, relief: 4), order with { Relief = ReliefMode.None });
        Expect(waiting.Heavy.Bill is { Grant: 0, Credit: 4 } &&
            after.Heavy is { Relief: 4, Mutual: 0, Bill: { Returned: 4, Collected: 28, Sales: 24 } } &&
            Close(after.End, WinterInput(3, 24, 144), order).Heavy.Bill is { Grant: 0, Returned: 0 },
            "cash on receipt only");
        var other = Close(waiting.End, WinterInput(2, 24, 144, otherRelief: 4), order);
        Expect(other.Heavy.Bill.End.Owed == 4 && other.Other.Relief == 4, "no cross-financing");
        var delayed = first with { CashPay = 60, Policy = first.Policy with { Defer = .5m } };
        var poor = Close(start, delayed, order);
        Expect(poor.Heavy.Bill is { Income: 10, Grant: 2, Cash: 12, Credit: 4, Gap: 8 }, "partial credit");
        var backPay = Close(poor.End, WinterInput(2, 24, 204), order);
        Expect(backPay.Heavy.Bill is { Income: 34, Sales: 24, Returned: 4, Saved: 6 }, "arrears included once");
        Reject(() => Close(paid.End, first, order), "duplicate month");
        Reject(() => Close(start, first with { Policy = first.Policy with { City = Sites.ElmCity } }, order), "wrong city");
        Reject(() => Close(paid.End, WinterInput(2, 24, 144) with
            { Roster = first.Roster with { Heavy = 2 } }, order), "roster change");
        Reject(() => Close(start, first with { CashPay = 120.001m }, order), "sub-heller");
        Reject(() => Close(start, first with { Shelf = [0m] }, order), "wrong shelf");
        Reject(() => Close(start, first with { Indices = [100, 100, 100, 100, 0] }, order), "invalid price");
    }

    private static void CheckPurchaseOrder()
    {
        // 第 06 章第 133 组的 1030 年回单只作已知输入的独立重放，不写入两城历史。
        var r = new Roster(Sites.ElmCity, 818, 164, 18537.46m);
        var p = new Directive(1, r.City, 0, .104079993285935m, 1, 0, new(), new());
        decimal[] shelf = [5933.83m, 5561.24m, 2780.62m, 2224.49m, 1483m];
        decimal[] needs = [.. shelf];
        needs[0] += 689.34m;
        var input = new HomeInput(r, p, 19632, r.StandardPay, needs, shelf, [102.0816m, 100, 100, 100, 100]);
        var start = Open(r);
        var cash = Close(start, input, new(Credit: false));
        var goods = Close(start, input, new());
        var repairs = Close(start, input, new(Priority: PaymentOrder.Repairs));
        Expect(cash.Receipts.Sum(x => x.Sales) == 17373.23m && cash.Heavy.Bill.Gap == 609.95m &&
            goods.Receipts.Sum(x => x.Sales) == 17983.18m && goods.Heavy.Bill.Credit == 609.95m &&
            goods.Receipts[0] is { MissingGoods: 689.34m, PriceIndex: 102.0816m }, "mill receipts");
        Expect(goods.Receipts[3].Cash - repairs.Receipts[3].Cash == 282.02m &&
            repairs.Receipts[4].Cash - goods.Receipts[4].Cash == 282.02m &&
            goods.Receipts.Sum(x => x.Cash) == repairs.Receipts.Sum(x => x.Cash), "goods or repairs");
        Expect(start.Heavy.Owed == 0 && start.Other.Savings == 0 && shelf[0] == 5933.83m &&
            needs[0] == 6623.17m && goods.Receipts.SequenceEqual(Close(start, input, new()).Receipts),
            "read-only inputs and repeatability");
    }

    private static void CheckQuietRoster()
    {
        // 来自旧宏观平年首月的独立账单。只读行业的班簿和工钱，未叠加原有城市成交。
        var model = new Empire(new(Story.Quiet, Policy.Wait, FinanceMode.Managed));
        var city = model.Next(model.Open()).At(Sites.ElmCity);
        var mill = city.Sectors.Single(s => s.Branch == Industry.Milling);
        var bands = PayrollBand.From(mill).Where(b => b.Temporary).ToArray();
        var r = new Roster(city.Name, bands.Sum(b => b.Workers), 164, mill.StandardTemporary);
        var p = new Directive(1, city.Name, 0, 0, 1, 0, new(), new());
        var w = Basket.Weights(Livelihood.IndustrialWorker);
        var stock = Settlement.Split(r.StandardPay, w.Food, w.Housing, w.Heating, w.Clothing, w.Services).ToArray();
        var input = new HomeInput(r, p, bands.Sum(b => b.Workdays), bands.Sum(b => b.Paid),
            [.. stock], stock, Ledger.Par);
        var first = Close(Open(r), input, new());
        Expect(r.Workers == 818 && city.Prices == Basket.Base && city.FoodLoss == 0 &&
            input.CashPay == 18537.46m && input.Workdays == 19632 &&
            first.Heavy is { Count: 164, CashPay: 3716.56m, Workdays: 3936,
                Bill: { Need: 4459.86m, Credit: 656m, Gap: 87.30m, Missing: 0 } } &&
            first.Other.Bill.Saved == 743.30m, "opening heavy household example");
        var paid = first.Heavy.Bill;
        Expect(Settlement.Post(paid.Income / r.Heavy) == 22.66m &&
            Settlement.Post(paid.Need / r.Heavy) == 27.19m &&
            Settlement.Post(paid.Gap / r.Heavy) == .53m, "per-home figures");
    }

    private static void CheckTwoYears()
    {
        // 交替付款顺序、供给与价格，在独立合成流中逐柜台核对商户上月应收。
        foreach (var city in new[] { Sites.ElmCity, Sites.ForgeCity })
        {
            var r = new Roster(city, 13, 3, 312);
            var books = Open(r);
            var shops = Enum.GetValues<Counter>().Select(k => new Shop(city, k)).ToArray();
            decimal received = 0, collected = 0;
            for (int t = 1; t <= 24; t++)
            {
                decimal lost = t is 11 or 12 ? 1 : 0;
                var policy = new Directive(t, city, 0, lost, 1, 0,
                    new(t == 12 ? 4 : 0), new(0, t == 21 ? 2 : 0));
                decimal[] needs = [117.01m, 91, 65, 25.99m, 13];
                decimal[] stock = [117.01m * (1 - lost), 91, 65, 25.99m, 13];
                var input = new HomeInput(r, policy, 312, t % 2 == 0 ? 432 : 192, needs, stock,
                    [100, 100, 100, 99 + t, 107 + t]);
                var choice = new Choices(Priority:t % 3 == 1 ? PaymentOrder.Repairs : PaymentOrder.Goods);
                var month = Close(books, input, choice);
                Expect(month.Receipts.Length == 5 && month.Heavy.Count == 3 && month.Other.Count == 10 &&
                    month.Heavy.Workdays + month.Other.Workdays == input.Workdays &&
                    month.Heavy.CashPay + month.Other.CashPay == input.CashPay, "roster totals");
                received += input.CashPay + policy.Mutual.Total + policy.Relief.Total;
                for (int k = 0; k < Counters; k++)
                {
                    var receipt = month.Receipts[k];
                    var account = shops[k].Close(receipt, 1);
                    shops[k] = account.Next;
                    collected += account.Collected;
                    Expect(receipt.PriceIndex == input.Indices[k] && receipt.Sales <= stock[k] &&
                        receipt.MissingGoods == needs[k] - stock[k] &&
                        account.Next.Owed == month.End.Heavy.Debt[k] + month.End.Other.Debt[k],
                        "cross-month shop receivables");
                }
                Expect(received == collected + month.End.Heavy.Savings + month.End.Other.Savings,
                    "two-year cash conservation");
                books = month.End;
            }
            var outOfRange = WinterInput(25, 24, 144) with { Roster = r };
            Reject(() => Close(books, outOfRange with
                { Policy = outOfRange.Policy with { City = city } }, new()), "month 25");
        }
    }
}
