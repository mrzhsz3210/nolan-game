using Nolan.Core.Winter.Economy;

namespace Nolan.EmpireEconomy;

public sealed partial class FiscalModule
{
    /// <summary>独立账例，不启动其他模块，不写入当前试演。</summary>
    public void Check()
    {
        CheckZero();
        CheckTaxYear();
        CheckCollections();
        CheckDebt();
        CheckCarry();
        CheckStress();
    }

    private static void CheckCarry()
    {
        var b = new Book { Month = 13 };
        b.State.PublicDebt = 0;
        var central = new Fund(b);
        b.Cash[Acct.Central] = central["Restricted"] = 2_000_000m;
        PrepareBudget(central);
        Require(central["WinterPlan"] == 364_500 && central["WinterAuthority"] == 729_000 &&
            central["Budget"] == 8_729_000 && central["Social"] == 5_813_000 &&
            central.Cash == 2_000_000 && central.Free == 0, "结转只给专门授权，未发前余额不变");
        var t = new Town { Id = 0, Firms = [new Firm { BaseJobs = 100_000, BaseWage = 20m }] };
        var town = new Fund(b, t);
        central["AidCap"] = 464_500;
        Assist(b, central, [town]);
        Require(central["WinterPaid"] == 364_500 && t.AidPaid == 464_500 &&
            b.Balance(Acct.Home(0)) == t.AidPaid && central["Restricted"] == 1_535_500 &&
            central.Free == 0 && b.Payments.Count == 1, "冬赈包含在当月实领内");
        b.Month = 14;
        PrepareBudget(central);
        Require(central["WinterPlan"] == 364_500, "二月只用剩余半份授权");
        b.Month = 15;
        PrepareBudget(central);
        Require(central["WinterPlan"] == 0 && central["SocialPlan"] < 424_000,
            "冬赈授权不能按月重复使用");
    }

    private static void CheckCollections()
    {
        var b = new Book { Month = 1 };
        var supplier = new Firm { K = 4, Stock = 20, Price = 2 };
        var t = new Town { Firms = [supplier] };
        var town = new Fund(b, t);
        b.Cash[supplier.Account] = 3;
        Require(Charge(town, supplier, 10, "Trade.4", "工商税费") == 3 &&
                town["Trade.4"] == 7 && supplier.Tax == 3, "欠税与当期实际入库");
        CutOff(town);
        b.Cash[Acct.Home(0)] = 10;
        // 收到 10，出库 5 份。同一次回款不能同时计入当期和下一期税基。
        b.Pay(Acct.Home(0), supplier.Account, 10, "对照交易");
        supplier.Stock -= 5;
        b.Month = 2;
        PrepareLevy(town);
        Require(town["Late.4"] == 10, "晚到货款");
        Require(Charge(town, supplier, 0, "Trade.4", "工商税费") == 7 &&
            town.Cash == 10 && town["Trade.4"] == 0, "只收旧欠余额");
        CutOff(town);
        b.Cash[Acct.Bank] = 10;
        b.Pay(Acct.Bank, supplier.Account, 10, "融资对照");
        b.Month++;
        PrepareLevy(town);
        Require(town["Late.4"] == 0, "无交货的融资不能成为销售");
        CutOff(town);
        supplier.Stock -= 4;
        b.Month++;
        PrepareLevy(town);
        Require(town["Late.4"] == 0, "单独报损不能成为销售");
    }

    private static void Require(bool fact, string label)
    {
        if (!fact) throw new InvalidOperationException($"财政对照不符，{label}。");
    }

    private static void CheckZero()
    {
        decimal signed = new(0, 0, 0, true, 2);
        foreach (decimal z in new[] { signed, decimal.Round(-.001m, 2) })
        {
            Require(decimal.IsNegative(z) && !decimal.IsNegative(Zero(z)), "保留数值，消除零的符号位");
            Require(Assess(z, 1, false, false) == CreditStanding.HighRisk &&
                    Assess(1, z, false, false) == CreditStanding.Normal, "第 100 月，空余额和零到期额");
            Require(Divide(1, z, 1)[1] == 1, "零份额");
        }
        for (int i = 0; i < 2; i++)
        {
            try { Assess(i == 0 ? -.01m : 1, i == 1 ? -.01m : 1, false, false); }
            catch (ArgumentOutOfRangeException) { continue; }
            throw new InvalidOperationException("负一赫勒未按原校验拒绝。");
        }
    }

    private static void CheckTaxYear()
    {
        var b = new Book();
        var treasury = new Fund(b);
        var towns = WinterCalibration.Cities.Select((s, c) =>
        {
            var t = new Town { Id = c, Name = s.Name, BaseRevenue = s.PriorRevenue, LastRevenue = s.PriorRevenue };
            b.Cash[Acct.Local(c)] = s.PriorRevenue;
            return new Fund(b, t);
        }).ToArray();
        decimal[] marks = [370_000, 1_394_000, 1_660_000, 1_660_000];
        for (b.Month = 1; b.Month <= 12; b.Month++)
        {
            treasury["Designated"] = 0;
            foreach (var g in towns)
            {
                PrepareLevy(g);
                Remit(g, treasury);
            }
            bool scheduled = b.Month % 3 == 2;
            Require(towns.Sum(g => g.City!.Remitted) == (scheduled ? 1_737_375 : 0), "上缴季度与实收");
            Require(treasury["Designated"] == (scheduled ? marks[b.Month / 3] : 0), "累计超过 5% 划入民生");
        }
        Require(treasury.Cash == 6_949_500 && treasury["Restricted"] == 5_084_000, "第 27 章首年合计");

        // 旧案 500 万。125 万已缴，75 万旧欠全部为专款，不使用新年度的 5% 门槛。
        var t0 = new Town { Id = 0, LastRevenue = 5_000_000 };
        b = new Book { Month = 1 };
        var city = new Fund(b, t0);
        treasury = new Fund(b);
        b.Cash[city.Account] = 1_250_000;
        PrepareLevy(city);
        b.Month = 12;
        PrepareLevy(city);
        Remit(city, treasury);
        Require(city["Pending"] == 750_000 && treasury["Restricted"] == 1_000_000, "期末欠缴");
        t0.LastRevenue = 999_999;
        b.Month = 13;
        b.Cash[city.Account] = 900_000;
        PrepareLevy(city);
        Remit(city, treasury);
        Require(city["OldLevy"] == 0 && city["PaidYtd"] == 0 && city["PaidOld"] == 750_000 &&
            treasury["Restricted"] == 1_750_000 && city["Assessed"] == 49_999.95m, "跨年旧欠与新基数");
    }

    private static void CheckDebt()
    {
        var book = new Book();
        var g = new Fund(book);
        book.Cash[Acct.Central] = 1_000_000;
        StartDebt(g);
        decimal total = 0;
        for (book.Month = 1; book.Month <= 12; book.Month++)
        {
            Service(g);
            total += book.State.Interest;
        }
        Require(total == 100_000 && g.Debt == 1_500_000 && book.Balance(Acct.Bank) == 600_000, "旧债本息");
        book = new Book { Month = 1 };
        g = new Fund(book);
        book.State.PublicDebt = 0;
        book.State.Rate = .08m;
        book.Cash[Acct.Bank] = 120;
        Service(g);
        book.State.BorrowNeed = 200;
        book.State.Borrowed = book.Pay(Acct.Bank, Acct.Central, 200, "对照放款");
        book.State.PublicDebt += book.State.Borrowed;
        AcceptLoan(g);
        Require(g.Debt == 120 && g.Cash == 120 && book.State.Interest == 0 &&
                g["SetAside"] == .90m && g.Spendable == 119.10m, "只认实际拨款，月末留足次月利息");
        book.Month++;
        book.State.Rate = .01m;
        Service(g);
        Require(book.State.Interest == .90m && g.Debt == 120 && g.Cash == 119.10m, "既有批次不改价");

        book = new Book();
        g = new Fund(book);
        Issue(g, 3, 1, .06m);
        Require(g["Coupon.1"] == 0 && g["Coupon.2"] == .01m && g["Coupon.3"] == .01m, "半赫勒按累计额取偶");
        Issue(g, 3, 1, .06m);
        Require(g["Coupon.1"] == 0 && g["Coupon.2"] == .02m && g["Coupon.3"] == .02m, "同月两份合同独立计息");

        book = new Book();
        g = new Fund(book);
        book.State.PublicDebt = 100;
        book.State.PublicLimit = 100;
        book.Cash[Acct.Central] = g["Restricted"] = 100;
        Issue(g, 1, 100, .06m);
        book.Month = 1;
        Service(g);
        ReviewCredit(g);
        Require(g["PrincipalDue"] == 100 && g["InterestDue"] == .50m && g.Cash == 100 &&
                g["Grade"] != (int)CreditStanding.Defaulted, "专款不可还债，尚在宽限期");
        book.Month++;
        Service(g);
        ReviewCredit(g);
        Require(g["Grade"] == (int)CreditStanding.Defaulted && g["PrincipalDue"] == 100, "到期未清本金保留");
        book.Month++;
        book.Cash[Acct.Central] += 100.50m;
        Service(g);
        Require(g.Debt == 0 && g["InterestDue"] == 0 && g.Cash == 100, "补付不再生一份债");
    }

    private void CheckStress()
    {
        var b = new Book { Policy = new Policy { Aid = 2 }, Cities = new Town[20] };
        var accounts = new EconomicRun(WinterCalibration.OpeningTrial(), Nolan.Core.Finance.FinanceMode.Managed).Open();
        foreach (var t in accounts.Cities.Select((district, i) => (district, i)))
        {
            var seed = t.district.Population.District;
            var town = new Town
            {
                Id = t.i, Name = seed.Name, BaseRevenue = seed.PriorRevenue, LastRevenue = seed.PriorRevenue,
                BaseResidents = seed.Population, Residents = seed.Population,
                LocalDebt = t.district.Purse.Principal, LocalLimit = t.district.Purse.Limit,
                Firms = t.district.Potential.Select((value, k) => new Firm
                {
                    C = t.i, K = k, Annual = value, Normal = Round(value / 12),
                    Jobs = 1, BaseJobs = 1, BaseWage = 1
                }).ToArray()
            };
            b.Cities[t.i] = town;
            b.Cash[Acct.Local(t.i)] = t.district.Purse.Cash;
        }
        b.Cash[Acct.Central] = 900_000;
        decimal total = b.Cash.Values.Sum();
        Step(b, Phase.Init);
        for (b.Month = 1; b.Month <= 240; b.Month++)
        {
            b.Payments.Clear();
            b.Notices.Clear();
            b.State = new Nation { PublicDebt = b.State.PublicDebt, PublicLimit = b.State.PublicLimit, Rate = .03m };
            foreach (var city in b.Cities)
            {
                foreach (var f in city.Firms) f.PublicOrder = f.Tax = 0;
                city.LocalBorrowed = 0;
            }
            Step(b, Phase.FiscalOpen);
            Step(b, Phase.FiscalOpen);
            // 无货、无生产、银行不放款。家庭实领、上缴和债息仍须用实际余额支付。
            Step(b, Phase.FiscalClose);
            int entries = b.Payments.Count;
            Step(b, Phase.FiscalClose);
            Require(b.Cash.Values.Sum() == total && b.Cash.Values.All(x => x >= 0) &&
                b.State.PublicBuy == 0 && b.Cities.All(t => t.PublicBuy == 0) && b.Payments.Count == entries &&
                b.State.Revenue == b.Cities.Sum(t => t.Remitted), "二十年无货无贷及重复关账");
        }
    }
}
