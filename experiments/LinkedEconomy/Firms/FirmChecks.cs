using Elm;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Linked;

public static partial class FirmEngine
{
    /// <summary>仅用共同合同与原模型做独立校验，无需启动其他模块。</summary>
    public static void Check()
    {
        Require(GetRoster(Sites.ElmCity) == new Roster(Sites.ElmCity,818,164,18537.46m) &&
            GetRoster(Sites.ForgeCity) == new Roster(Sites.ForgeCity,9450,1890,214260.06m), "Opening rolls");
        var model = new Empire(Baseline);
        var reference = model.Open();
        var elm = Open(Sites.ElmCity);
        var forge = Open(Sites.ForgeCity);
        for (int month = 1; month <= LastMonth; month++)
        {
            if (month == 11) CheckMill(elm);
            if (month == 12) CheckYearEnd(elm);
            if (month == 20) CheckFactory(forge);
            reference = model.Next(reference);
            elm = Compare(elm, reference.At(Sites.ElmCity));
            forge = Compare(forge, reference.At(Sites.ForgeCity));
        }
        Reject(() => Produce(elm, Standard(elm)));
        Reject(() => Open("洛维恩"));

        static FirmState Compare(FirmState prior, City expected)
        {
            var output = Produce(prior, Standard(prior));
            var sample = Sample(output);
            var result = Close(output, sample);
            var c = result.End.City;
            Require(c.Sectors.SequenceEqual(expected.Sectors) && c.WorkingDays == expected.WorkingDays &&
                c.Income == expected.Income && c.Needs == expected.Needs && c.Retail == expected.Retail &&
                c.Counters.SequenceEqual(expected.Counters) && c.Deposits.SequenceEqual(expected.Deposits) &&
                c.Reserve == expected.Reserve && c.Savings == expected.Savings &&
                c.Real == expected.Real && c.Nominal == expected.Nominal && c.Levy == expected.Levy &&
                c.Purse == expected.Purse && result.LocalRevenue == expected.NewTaxes &&
                c.RevenueYear == expected.RevenueYear && c.TaxesPaid == expected.TaxesPaid &&
                c.NextOrder == 1 && c.Unmet == 0 && output.LostOutput == 0, $"Quiet {c.Name}/{result.End.Month}");
            return result.End;
        }
    }

    private static Directive Standard(FirmState state) =>
        new(state.Month+1, state.City.Name, 0, 0, 1, 0, new(), new());

    private static void CheckMill(FirmState prior)
    {
        var d = Standard(prior) with { OffDays = 4, FoodLoss = .10m };
        var baseline = Produce(prior, d with { OffDays = 0 });
        var output = Produce(prior, d);
        var receipt = Sample(output, credit: false);
        var settled = Close(output, receipt);
        var control = Close(baseline, Sample(baseline));
        var town = settled.End.City;
        int j = Target(town.Name);
        Require(output.LostWorkdays == 3272 && output.Input.Workdays == 16360 && output.Earned == 15447.88m &&
            output.Input.Indices[0] == 102 && output.Input.Needs.Sum() - output.Input.Shelf.Sum() == 661.79m &&
            town.MissingGoods > 0 && town.ShortOfCash > 0 && settled.LocalRevenue < control.LocalRevenue &&
            town.Purse.Cash < control.End.City.Purse.Cash && output.LostOutput == control.End.City.Real-town.Real &&
            town.Sectors.Where((s,k) => k != j).SequenceEqual(control.End.City.Sectors.Where((s,k) => k != j)) &&
            town.Sectors[j].Payroll-output.Earned == baseline.Produced.Sectors[j].Payroll-baseline.Earned, "Mill loss");
        // 粮在货架上就卖完，仅缺货时保留寻货量，不误减粮单。另案里临工拿不到工钱才压低补单。
        Require(town.FoodOrder == 1 && town.Counters[0].SourcingRequest > 0 &&
            town.NextOrder < 1 && town.Counters[0].CannotAfford == 0, "Stockout is not a loss of demand");
        var unpaid = Produce(prior, d with { Defer = .8m });
        var low = Close(unpaid, Sample(unpaid, credit: false));
        var after = Produce(low.End, Standard(low.End));
        Require(low.End.City.FoodOrder < 1 && low.End.City.Counters[0].CannotAfford > 0 &&
            after.Produced.Sectors[j].Orders == low.End.City.FoodOrder &&
            after.Produced.Sectors[j].TemporaryPay < after.Produced.Sectors[j].StandardTemporary &&
            after.ArrearsPaid == unpaid.Deferred, "Next milling");
        var supported = Produce(prior, d with { Relief = new(2000, 8000) });
        var paid = Close(supported, Sample(supported));
        Require(paid.LocalRevenue == settled.LocalRevenue && paid.End.City.MissingGoods == town.MissingGoods &&
            paid.End.City.Savings > town.Savings && paid.End.City.ShortOfCash < town.ShortOfCash, "Grants vs supply");

        Reject(() => Produce(settled.End, d));
        Reject(() => Produce(prior, d with { City = Sites.ForgeCity }));
        Reject(() => Produce(prior, d with { Defer = 1.01m }));
        Reject(() => Produce(prior, d with { FoodLoss = -.01m }));
        Reject(() => Produce(prior, d with { ExtraFoodShare = -.01m }));
        Reject(() => Produce(prior, d with { ExtraFoodShare = .95m }));
        Reject(() => Produce(prior, d with { OffDays = 25 }));
        Reject(() => Close(output, receipt with { End = receipt.End with { Month = 10 } }));
        var wrong = receipt.Receipts.ToArray();
        wrong[0] = wrong[0] with { PriceIndex = 100 };
        Reject(() => Close(output, receipt with { Receipts = wrong }));
        Require(Close(output, receipt).Combined.SequenceEqual(settled.Combined) &&
            prior.Month == 10 && prior.City.Levy.Paid == 36750, "Replay, immutable snapshots");
    }

    private static void CheckFactory(FirmState prior)
    {
        var d = Standard(prior) with { OffDays = 6, Defer = .25m };
        var delayed = Produce(prior, d);
        var onTime = Produce(prior, d with { Defer = 0 });
        var clean = Produce(prior, Standard(prior));
        int j = Target(Sites.ForgeCity);
        Require(delayed.LostWorkdays == 56700 && delayed.Input.Workdays == 170100 &&
            delayed.Earned == 160695.04m && delayed.Deferred == 40173.76m && delayed.Input.CashPay == 120521.28m &&
            delayed.Produced.Sectors.SequenceEqual(onTime.Produced.Sectors) &&
            delayed.Produced.WorkingDays + delayed.LostWorkdays == clean.Produced.WorkingDays &&
            delayed.Produced.Real + delayed.LostOutput == clean.Produced.Real && delayed.LostOutput > 0,
            "Off-days deducted once, deferral does not reduce output");
        var tab = Sample(delayed);
        var first = Close(delayed, tab);
        var now = Close(onTime, Sample(onTime));
        Require(first.LocalRevenue == now.LocalRevenue && first.End.Payable == delayed.Deferred &&
            first.End.City.NextOrder < now.End.City.NextOrder && first.End.City.Counters.Sum(t => t.Next.Owed) > 0,
            "Delayed payroll reaches shops");
        var next = Standard(first.End) with { WageFactor = 1.03m, Mutual = new(2000, 3000) };
        var paid = Produce(first.End, next);
        var ordinary = Produce(first.End, next with { WageFactor = 1m });
        var result = Close(paid, Sample(paid, tab.End));
        var mill = paid.Produced.Sectors[j];
        Require(paid.ArrearsPaid == delayed.Deferred && result.End.Payable == 0 &&
            paid.Input.CashPay == paid.Earned + delayed.Deferred &&
            paid.Earned == Post(ordinary.Earned * 1.03m) && paid.Produced.Real == ordinary.Produced.Real &&
            mill.Payroll - ordinary.Produced.Sectors[j].Payroll == paid.Earned - ordinary.Earned &&
            result.End.City.Given == 5000 && result.Combined.Sum(x => x.Repaid) > 0 &&
            Produce(result.End, Standard(result.End)).ArrearsPaid == 0, "Agreement and old wages");
        CheckCredit(prior);
    }

    private static void CheckCredit(FirmState prior)
    {
        var cut = Produce(prior, Standard(prior) with { OffDays = 4 });
        var goods = Sample(cut);
        var repairs = Sample(cut, priority: 2);
        var cash = Close(cut, Sample(cut, credit: false));
        var a = Close(cut, goods);
        var b = Close(cut, repairs);
        var town = a.End.City;
        Require(town.Retail > cash.End.City.Retail && town.Retail == b.End.City.Retail &&
            town.Counters.Sum(x=>x.Collected) == b.End.City.Counters.Sum(x=>x.Collected) &&
            town.GoodsOrder > b.End.City.GoodsOrder && town.ServiceOrder < b.End.City.ServiceOrder &&
            town.Counters.Sum(x=>x.Next.Owed) == a.Combined.Sum(x=>x.CreditSales), "Different spending priorities");

        var next = Standard(a.End) with { Mutual = new(20000, 60000) };
        var pa = Produce(a.End, next);
        var pb = Produce(b.End, next);
        int light = (int)Industry.LightIndustry-1;
        int service = (int)Industry.HouseholdServices-1;
        Require(pa.Produced.Sectors[light].Orders > pb.Produced.Sectors[light].Orders &&
            pa.Produced.Sectors[service].TemporaryPay < pb.Produced.Sectors[service].TemporaryPay,
            "Receipts affect the corresponding branches next month");
        var returned = Sample(pa, goods.End);
        var cleared = Close(pa, returned);
        decimal old = goods.End.Heavy.Owed + goods.End.Other.Owed;
        Require(old > 0 && cleared.Combined.Sum(x => x.Repaid) == old &&
            cleared.End.City.Counters.Sum(x => x.Next.Owed) == 0 &&
            cleared.End.City.Counters.Sum(x => x.Collected) == cleared.End.City.Retail + old &&
            cleared.End.City.Counters.All(x => x.Funded <= x.RealSales), "Old credit collected exactly once");
        Reject(() => Close(pa, Sample(pa, repairs.End)));
    }

    private static void CheckYearEnd(FirmState prior)
    {
        var deferred = Produce(prior, Standard(prior) with { OffDays = 4, Defer = 1m });
        var sample = Sample(deferred);
        var december = Close(deferred, sample);
        var january = Produce(december.End, Standard(december.End));
        var next = Close(january, Sample(january, sample.End));
        var prev = december.End.City;
        var town = next.End.City;
        Require(prev.RevenueYear < prev.Levy.Base && town.Levy.Base == prev.RevenueYear &&
            town.Levy.Due == TaxSchedule.Old.Assess(prev.RevenueYear) && town.Levy.Paid == 0 &&
            town.RevenueYear == next.LocalRevenue && january.ArrearsPaid == deferred.Earned &&
            next.End.Payable == 0 && next.Combined.Sum(x=>x.Repaid) > 0, "No reset of debt at New Year");
    }

    // 自测仅构造保总量的两张回单，不指定 Homes 的负担假设。基准组按各自账单拆分工资，避免赫勒尾差。
    private static HomeMonth Sample(Output output, HomeState? prior = null, bool credit = true, int priority = 0)
    {
        var x = output.Input;
        var d = x.Policy;
        var r = x.Roster;
        prior ??= new(d.Month - 1, d.City, Book.Open(), Book.Open());
        int n = r.Heavy;
        int m = r.Workers - n;
        decimal Part(decimal total) => Split(total, n, m)[0];
        decimal[] needs = x.Needs.Select(Part).ToArray();
        decimal[] shelf = x.Shelf.Select(Part).ToArray();
        decimal wage = x.CashPay == x.Needs.Sum() ? needs.Sum() : Part(x.CashPay);
        decimal days = x.Workdays * n / r.Workers;
        var heavy = Group(prior.Heavy, n, days, wage, d.Relief.Heavy, d.Mutual.Heavy, needs, shelf);
        var other = Group(prior.Other, m, x.Workdays-days, x.CashPay-wage, d.Relief.Other, d.Mutual.Other,
            x.Needs.Select((v,k) => v-needs[k]).ToArray(), x.Shelf.Select((v,k) => v-shelf[k]).ToArray());
        var tickets = new Purchase[CategoryCount];
        for (int k=0;k<CategoryCount;k++)
        {
            var a = heavy.Bill.Lines[k];
            var b = other.Bill.Lines[k];
            tickets[k] = new(d.City,d.Month,(Counter)k,x.Indices[k],a.Sales+b.Sales,a.Cash+b.Cash,
                a.Tab+b.Tab,a.PaidBack+b.PaidBack,a.Gap+b.Gap,a.Missing+b.Missing);
        }
        return new(new(d.Month,d.City,heavy.Bill.End,other.Bill.End),heavy,other,tickets);

        GroupMonth Group(Book start, int count, decimal work, decimal pay, decimal relief, decimal mutual,
            decimal[] required, decimal[] goods) =>
            new(count, work, pay, relief, mutual, Ledger.Close(start,pay,relief+mutual,required,x.Indices,goods,
                new decimal[CategoryCount],credit ? 1000000 : 0,priority:priority));
    }

    private static void Require(bool valid, string description)
    {
        if (!valid) throw new InvalidOperationException("Firms check failed: " + description);
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("Invalid firm input was accepted.");
    }
}
