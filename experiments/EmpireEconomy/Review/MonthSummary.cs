using System.Globalization;
using System.Text;
using Nolan.EmpireEconomy;

namespace Nolan.EmpireReview;

/// <summary>按实际发生额汇总。存量只取年末，年内支付累加；场景切换不共享账。</summary>
internal sealed record MonthSummary
{
    public required int Month { get; init; }
    public required decimal Real { get; init; }
    public required decimal Payroll { get; init; }
    public required decimal Wages { get; init; }
    public required decimal Purchases { get; init; }
    public required decimal Need { get; init; }
    public required decimal Improved { get; init; }
    public required decimal BasicPurchased { get; init; }
    public required decimal StoppedDays { get; init; }
    public required decimal StopPaid { get; init; }
    public required decimal CashGap { get; init; }
    public required decimal StockGap { get; init; }
    public required decimal FirmLoans { get; init; }
    public required decimal NewLoans { get; init; }
    public required decimal Interest { get; init; }
    public required decimal BankCash { get; init; }
    public required decimal Deposits { get; init; }
    public required decimal CentralCash { get; init; }
    public required decimal Restricted { get; init; }
    public required decimal OtherCentral { get; init; }
    public required decimal AidPaid { get; init; }
    public required decimal CentralDebt { get; init; }
    public required decimal CityDebt { get; init; }
    public required decimal Rate { get; init; }
    public required decimal Investment { get; init; }
    public required decimal CrossCity { get; init; }
    public required decimal TrainingCostsAndDevices { get; init; }
    public required decimal Jobs { get; init; }
    public required decimal Moved { get; init; }
    public required decimal Dorlin { get; init; }
    public required decimal Output { get; init; }
    public required decimal Workdays { get; init; }
    public required decimal ArcaneDays { get; init; }
    public required int Licenses { get; init; }
    public required int Trainees { get; init; }
    public required decimal Equipment { get; init; }
    public required decimal Load { get; init; }
    public required decimal Efficiency { get; init; }
    public required decimal Mana { get; init; }
    public required decimal Focus { get; init; }
    public required decimal NextMana { get; init; }
    public required decimal NextFocus { get; init; }
    public required decimal Calibration { get; init; }
    public required decimal Arrears { get; init; }
    public required decimal Sales { get; init; }
    public required decimal Remitted { get; init; }
    public required decimal Tax { get; init; }
    public required decimal BankLoss { get; init; }
    public required decimal Outside { get; init; }
    public required decimal WageDebt { get; init; }
    public required int SupplyingCities { get; init; }

    public static MonthSummary Read(Book b)
    {
        var cities=b.Cities;
        var firms=cities.SelectMany(c=>c.Firms).ToArray();
        var machine=cities[1].Firms[6];
        var crew=ArcanaModule.Read(b,machine);
        return new MonthSummary
        {
            Month=b.Month, Real=firms.Sum(f=>f.Real), Payroll=firms.Sum(f=>f.Payroll),
            Wages=firms.Sum(f=>f.Wages), Purchases=cities.Sum(x=>x.Consumption),
            Need=cities.Sum(x=>b.Get($"Homes.{x.Id}.basic")),
            Improved=cities.Sum(x=>b.Get($"Homes.{x.Id}.improved")),
            BasicPurchased=cities.Sum(x=>x.Consumption-b.Get($"Homes.{x.Id}.improved")),
            StoppedDays=b.Get("Engine.strikeDays.1"), StopPaid=b.Get("Homes.1.strikePaid"),
            CashGap=cities.Sum(c=>c.MoneyGap), StockGap=cities.Sum(c=>c.StockGap),
            FirmLoans=firms.Sum(f=>f.Loan), NewLoans=b.State.LoanFlow, Interest=b.State.BankInterest,
            BankCash=b.Balance(Acct.Bank), Deposits=cities.Sum(c=>c.Deposit),
            CentralCash=b.Balance(Acct.Central), CentralDebt=b.State.PublicDebt, CityDebt=cities.Sum(x=>x.LocalDebt),
            Restricted=b.Get("Fiscal.C.Restricted"),
            OtherCentral=b.Balance(Acct.Central)-b.Get("Fiscal.C.Restricted"), AidPaid=b.State.AidPaid,
            Rate=b.State.Rate, Investment=firms.Sum(f=>f.Invest), CrossCity=cities.Sum(c=>c.Imports),
            TrainingCostsAndDevices=firms.Sum(f=>f.ArcaneCost), Jobs=firms.Sum(f=>f.Jobs), Moved=cities.Sum(c=>c.MovedIn),
            Dorlin=machine.Real, Output=machine.Output, Workdays=machine.JobDays, ArcaneDays=machine.MagicDays,
            Licenses=machine.Licensed, Trainees=machine.Trainees, Equipment=machine.Equipment,
            Mana=crew.WorkerMana, Focus=crew.WorkerFocus, NextMana=crew.NextMana, NextFocus=crew.NextFocus,
            Calibration=crew.Calibration, Load=machine.Fatigue, Efficiency=machine.Boost, Arrears=cities.Sum(c=>c.TradeDebt), Sales=machine.Sales,
            Remitted=cities.Sum(c=>c.Remitted), Tax=cities.Sum(c=>c.Revenue), BankLoss=b.State.BankLoss,
            Outside=b.Balance(Acct.Outside), WageDebt=firms.Sum(f=>f.Arrears),
            SupplyingCities=cities.Count(c=>c.Firms.Any(f=>f.Output>0))
        };
    }

    internal static void Write(IReadOnlyDictionary<string,MonthSummary[]> runs, string dir)
    {
        Directory.CreateDirectory(dir);
        using var annual=new StreamWriter(Path.Combine(dir,"二十年年末与全年.csv"),false,new UTF8Encoding(true));
        using var monthly=new StreamWriter(Path.Combine(dir,"二十年逐月对照.csv"),false,new UTF8Encoding(true));
        annual.WriteLine("试验,年,实际增加值,实际发薪,居民基本需要,家庭消费,缺钱,缺货,企业利息,企业新贷,私人投资,法术成本,跨城货款,迁居人次,地方税收,地方上缴,年末就业,年末居民存款,年末赊欠,年末欠薪,年末企业贷款,年末地方债,年末中央债,年末中央现金,年末银行现金,年末银行损失准备,年末境外现金,铎林机械业实际增加值,铎林机械业年末持证人数,铎林机械业年末在训人数,铎林机械业年末设备量,铎林机械业年度最高疲劳,年末中央民生专款,年末中央其余现金,全年救济实领,居民基本消费,改善消费,铎林机械业停工实损工日,铎林机械业停工互助实领");
        monthly.WriteLine("试验,期,年,月,实际增加值,应发,实发,居民基本需要,家庭消费,缺钱,缺货,企业贷款,实放,实付企业利息,政策利率,银行现金,居民存款,中央现金,中央债,地方债,私人投资,跨城货款,法术成本,就业,迁入人次,铎林机械业增加值,铎林机械业产出,工日,施术工日,持证,在训,设备,疲劳,效率,铎林机械业销售,全国赊欠,全国欠薪,银行损失准备,境外现金,有产出的城市数,下工魔力,下工心力,复工前魔力,复工前心力,校准量,中央民生专款,中央其余现金,救济实领,居民基本消费,改善消费,铎林机械业停工实损工日,铎林机械业停工互助实领");
        static string Row(params object[] values) => string.Join(',',values.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture)));
        foreach(var (id,months) in runs)
        {
            foreach(var v in months)
                monthly.WriteLine(Row(id,v.Month,1028+(v.Month-1)/12,1+(v.Month-1)%12,v.Real,v.Payroll,v.Wages,
                    v.Need,v.Purchases,v.CashGap,v.StockGap,v.FirmLoans,v.NewLoans,v.Interest,v.Rate,v.BankCash,
                    v.Deposits,v.CentralCash,v.CentralDebt,v.CityDebt,v.Investment,v.CrossCity,v.TrainingCostsAndDevices,
                    v.Jobs,v.Moved,v.Dorlin,v.Output,v.Workdays,v.ArcaneDays,v.Licenses,v.Trainees,v.Equipment,v.Load,
                    v.Efficiency,v.Sales,v.Arrears,v.WageDebt,v.BankLoss,v.Outside,v.SupplyingCities,v.Mana,v.Focus,v.NextMana,v.NextFocus,v.Calibration,v.Restricted,v.OtherCentral,v.AidPaid,
                    v.BasicPurchased,v.Improved,v.StoppedDays,v.StopPaid));
            foreach(var yr in months.Chunk(12))
            {
                var e=yr[^1];
                annual.WriteLine(Row(id,1028+(e.Month-1)/12,yr.Sum(x=>x.Real),yr.Sum(x=>x.Wages),yr.Sum(x=>x.Need),
                    yr.Sum(x=>x.Purchases),yr.Sum(x=>x.CashGap),yr.Sum(x=>x.StockGap),yr.Sum(x=>x.Interest),
                    yr.Sum(x=>x.NewLoans),yr.Sum(x=>x.Investment),yr.Sum(x=>x.TrainingCostsAndDevices),
                    yr.Sum(x=>x.CrossCity),yr.Sum(x=>x.Moved),yr.Sum(x=>x.Tax),yr.Sum(x=>x.Remitted),e.Jobs,
                    e.Deposits,e.Arrears,e.WageDebt,e.FirmLoans,e.CityDebt,e.CentralDebt,e.CentralCash,
                    e.BankCash,e.BankLoss,e.Outside,yr.Sum(x=>x.Dorlin),e.Licenses,e.Trainees,e.Equipment,yr.Max(x=>x.Load),
                    e.Restricted,e.OtherCentral,yr.Sum(x=>x.AidPaid),yr.Sum(x=>x.BasicPurchased),
                    yr.Sum(x=>x.Improved),yr.Sum(x=>x.StoppedDays),yr.Sum(x=>x.StopPaid)));
            }
        }
    }
}
