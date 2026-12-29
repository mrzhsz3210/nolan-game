using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Nolan.EmpireEconomy;

public static class NationalReports
{
    static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web){ IncludeFields=true };
    public static string Json(object value) => JsonSerializer.Serialize(value,Options);
    public static object Frame(Book b)
    {
        var all=b.Cities.SelectMany(c=>c.Firms).ToArray();
        return new
        {
            b.Month,b.Year,b.Calendar,b.Active,b.State,
            summary=new
            {
                real=all.Sum(f=>f.Real),nominal=all.Sum(f=>f.Nominal), jobs=all.Sum(f=>f.Jobs),
                jobless=b.Cities.Sum(t=>t.Jobless),residents=b.Cities.Sum(t=>t.Residents),jobDays=all.Sum(f=>f.JobDays),
                wages=all.Sum(f=>f.Wages), need=b.Cities.Sum(t=>t.Need), consumption=b.Cities.Sum(t=>t.Consumption),
                moneyGap=b.Cities.Sum(t=>t.MoneyGap),stockGap=b.Cities.Sum(t=>t.StockGap),
                deposit=b.Cities.Sum(t=>t.Deposit),loan=all.Sum(f=>f.Loan),arrears=all.Sum(f=>f.Arrears),
                centralCash=b.Balance(Acct.Central), bankCash=b.Balance(Acct.Bank), cross=b.Cities.Sum(c=>c.Exports),
                paid=b.Payments.Sum(x=>x.Amount),payments=b.Payments.Count,shipments=b.Shipments.Count
            },
            cities=b.Cities.Select(t=>new
            {
                t.Id,t.Name,t.Residents,t.Jobless,jobs=t.Firms.Sum(x=>x.Jobs),
                real=t.Firms.Sum(x=>x.Real),nominal=t.Firms.Sum(x=>x.Nominal),wages=t.Firms.Sum(x=>x.Wages),
                t.Revenue,t.Remitted,t.LocalDebt,cash=b.Balance(Acct.Local(t.Id)),houseCash=b.Balance(Acct.Home(t.Id)),
                t.Deposit,t.TradeDebt,t.AidPaid,t.Mutual,t.Need,t.Consumption,t.MoneyGap,t.StockGap,
                t.Imports,t.Exports,t.MovedIn,t.MovedOut,t.Firms
            }).ToArray(),b.Notices
        };
    }
    private static string Cell(object value)
    {
        var s=Convert.ToString(value,CultureInfo.InvariantCulture)??"";
        if (value is string && s.Length>0 && "=+-@".Contains(s[0])) s="'"+s;
        return s.IndexOfAny([',','"','\r','\n'])<0?s:"\""+s.Replace("\"","\"\"")+"\"";
    }
    private static void Row(TextWriter writer,params object[] values)
        => writer.WriteLine(string.Join(',', values.Select(Cell)));
    internal static void RequirePeriod(int months)
    {
        if(months<1 || months>NationalEngine.Horizon) throw new ArgumentOutOfRangeException(nameof(months));
    }

    public static void Export(Policy policy,int months,string folder)
    {
        RequirePeriod(months);
        var engine=new NationalEngine(policy);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"policy.json"),Json(policy));
        var start=engine.Snapshot();
        File.WriteAllText(Path.Combine(folder,"opening.json"),Json(new
        {
            start.State,start.Cash,
            cities=start.Cities.Select(t=>new
            {
                t.Id,t.Name,t.Residents,t.Jobless,t.LocalDebt,t.Deposit,t.TradeDebt,t.BaseRevenue,
                firms=t.Firms.Select(f=>new {f.K,f.Annual,f.Jobs,f.Loan,f.Arrears,f.Stock,f.Orders,f.TempShare})
            })
        }));
        StreamWriter Write(string file,string heading)
        {
            var w=new StreamWriter(Path.Combine(folder,file+".csv"),false,new UTF8Encoding(true));
            w.WriteLine(heading);
            return w;
        }
        using var country=Write("全国月账","月序,年,月,试验中,实际增加值,名义增加值,就业,待业,工日,工资实发,积欠工资,居民需要,实际消费,缺钱,缺货,跨城实收,中央现金,中央实收,中央债务,地方债务,银行现金,企业在贷,家庭存款,家庭现金,企业现金,地方现金,外部账户,商铺周转,工会储备,总现款,企业实放,企业还本,银行收企业息,利率,风险,付款笔数,交货笔数,持证,在训,投资,银行经营实付,实收净息,互市实收,补购进口款,中央借入,中央还本,中央付息,银行存取净额,贷款损失准备,银行资本,未付存息,中央邮运及其他,境外流入,境外流出");
        using var cities=Write("城市月账","月序,年,月,城市下标,城市,人口,期末就业,待业,迁入,迁出,实际增加值,名义增加值,工资实发,需要,消费,实付,新赊,偿旧,积欠货款,缺钱,缺货,现金,存款,存入,提取,存息,互助,救济,本地税收,缴中央,市库现金,地方债务,借入,还本,付息,跨城调入额,跨城调出额");
        using var firms=Write("行业月账","月序,年,月,城市下标,城市,行业下标,行业,期末就业,岗位需求,持证,在训,设备,负荷,法术工日,实际工日,停工比例,报价倍率,产能倍率,次期订单,本期计划,完工量,售出量,报损量,月末库存,销售收入,实际增加值,名义增加值,应计工资,实付工资,补旧欠,月末欠薪,税款,投资,现金,借款需求,实际借入,实际付息,实际还本,未还本金,调入额,调出额,本月投入,法术费用,增效倍率,公共拟购,有款询单量,月初库存,月初本金,实放前额度,本月冲销,采购缺料量,周转不足少开,销售意向未交");
        using var routes=Write("跨城交货","月序,年,月,发货城市,收货城市,行业下标,行业,基期量,实付");
        using var imports=Write("境外入料","月序,年,月,收货城市,行业下标,货物归类,基期量,实付");
        using var events=Write("来报","月序,年,月,城市下标,行业下标,来源,内容");
        var prior=start;
        foreach(var b in engine.Through(months))
        {
            var places=b.Cities;
            var all=places.SelectMany(x=>x.Firms).ToArray();
            var n=b.State;
            Row(country,b.Month,b.Year,b.Calendar,b.Active?1:0,all.Sum(x=>x.Real),all.Sum(x=>x.Nominal),
                all.Sum(x=>x.Jobs),places.Sum(t=>t.Jobless),all.Sum(x=>x.JobDays),all.Sum(x=>x.Wages),
                all.Sum(x=>x.Arrears),places.Sum(t=>t.Need),places.Sum(t=>t.Consumption),
                places.Sum(t=>t.MoneyGap),places.Sum(t=>t.StockGap),places.Sum(t=>t.Exports),
                b.Balance(Acct.Central),n.Revenue,n.PublicDebt,places.Sum(t=>t.LocalDebt),
                b.Balance(Acct.Bank),all.Sum(x=>x.Loan),places.Sum(t=>t.Deposit),
                places.Sum(t=>b.Balance(Acct.Home(t.Id))),all.Sum(x=>b.Balance(x.Account)),
                places.Sum(t=>b.Balance(Acct.Local(t.Id))),b.Balance(Acct.Outside),
                places.Sum(t=>b.Balance(Acct.Shop(t.Id))),places.Sum(t=>b.Balance(Acct.Union(t.Id))),
                b.Cash.Values.Sum(),n.LoanFlow,n.BankPrincipal,n.BankInterest,n.Rate,n.BankRisk,
                b.Payments.Count,b.Shipments.Count,all.Sum(x=>x.Licensed),all.Sum(x=>x.Trainees),all.Sum(x=>x.Invest),
                n.BankOperations,b.Get("Engine.netInterest"),b.Get("Engine.export"),b.Foreign.Where(x=>x.Spot).Sum(x=>x.Paid),
                n.Borrowed,n.Principal,n.Interest,n.DepositFlow,n.BankLoss,b.Get("Bank.capital"),b.Get("Bank.interestOwed"),n.ExternalRevenue,
                b.Payments.Where(x=>x.From==Acct.Outside).Sum(x=>x.Amount),
                b.Payments.Where(x=>x.To==Acct.Outside).Sum(x=>x.Amount));
            foreach(var t in places)
            {
                Row(cities,b.Month,b.Year,b.Calendar,t.Id,t.Name,t.Residents,t.Firms.Sum(x=>x.Jobs),t.Jobless,
                    t.MovedIn,t.MovedOut,t.Firms.Sum(x=>x.Real),t.Firms.Sum(x=>x.Nominal),t.Firms.Sum(x=>x.Wages),
                    t.Need,t.Consumption,t.CashSpent,t.CreditSales,t.Repayment,t.TradeDebt,t.MoneyGap,t.StockGap,
                    b.Balance(Acct.Home(t.Id)),t.Deposit,t.Saved,t.Withdrawn,t.DepositInterest,t.Mutual,t.AidPaid,
                    t.Revenue,t.Remitted,b.Balance(Acct.Local(t.Id)),t.LocalDebt,t.LocalBorrowed,t.LocalPrincipal,
                    t.LocalInterest,t.Imports,t.Exports);
                foreach(var f in t.Firms)
                    Row(firms,b.Month,b.Year,b.Calendar,t.Id,t.Name,f.K,NationalEngine.Sectors[f.K],f.Jobs,
                        f.JobsWanted,f.Licensed,f.Trainees,f.Equipment,f.Fatigue,f.MagicDays,f.JobDays,f.Stop,f.Price,
                        f.Capacity,f.Orders,f.Plan,f.Output,f.Sold,f.Waste,f.Stock,f.Sales,f.Real,f.Nominal,f.Payroll,
                        f.Wages,f.OldWages,f.Arrears,f.Tax,f.Invest,b.Balance(f.Account),f.CreditNeed,f.Borrowed,
                        f.Interest,f.Principal,f.Loan,f.Import,f.Export,f.Inputs,f.ArcaneCost,f.Boost,f.PublicOrder,
                        f.Requested,prior.Cities[f.C].Firms[f.K].Stock,prior.Cities[f.C].Firms[f.K].Loan,
                        b.Get($"Bank.limit.{f.C}.{f.K}"),b.Get($"Bank.writeoff.{f.C}.{f.K}"),
                        b.Get($"Industry.{f.C}.{f.K}.missingInputs"),b.Get($"Industry.{f.C}.{f.K}.fundingShort"),
                        Math.Max(0,f.Requested-f.Sold));
            }
            foreach(var g in b.Shipments.Where(x=>x.From!=x.To).GroupBy(x=>(x.From,x.To,x.Industry))
                .OrderBy(x=>x.Key.From).ThenBy(x=>x.Key.To).ThenBy(x=>x.Key.Industry))
                Row(routes,b.Month,b.Year,b.Calendar,places[g.Key.From].Name,places[g.Key.To].Name,g.Key.Industry,
                    NationalEngine.Sectors[g.Key.Industry],g.Sum(x=>x.Units),g.Sum(x=>x.Paid));
            foreach(var g in b.Foreign.GroupBy(x=>(x.City,x.Industry,x.Spot))
                .OrderBy(x=>x.Key.City).ThenBy(x=>x.Key.Industry).ThenBy(x=>x.Key.Spot))
                Row(imports,b.Month,b.Year,b.Calendar,places[g.Key.City].Name,g.Key.Industry,
                    g.Key.Spot?"补购品目":"合同用料企业",g.Sum(x=>x.Units),g.Sum(x=>x.Paid));
            prior=b;
            foreach(var note in b.Notices)
                Row(events,b.Month,b.Year,b.Calendar,note.City,note.Industry,note.Source,note.Text);
        }
    }

    // 一行一方案一月。保留输入标识和分项结果，适合差分和逐月验证，无需将二十年每笔交易放入内存。
    public static void Batch(string folder,int months=240,int seed=1028)
    {
        RequirePeriod(months);
        Directory.CreateDirectory(folder);
        using var table=new StreamWriter(Path.Combine(folder,"条件对照.csv"),false,new UTF8Encoding(true));
        table.WriteLine("方案,种子,月序,实际增加值,工资,消费,缺钱,缺货,调货,贷款实放,银行现金,中央现金,目标地机械产出,目标地持证,目标地学员,设备,负荷,法术工日,实付工资,企业贷款余额,政策利率,金融风险,目标企业实际借入,目标地机械订单,机械计划,机械销售,机械期末库存,机械报价,机械意向量,机械原料不足,全国期末就业,家庭存款,中央债务,银行经营实付,企业未还本金,机械工日,实际停工比,目标地互助,当月家庭新赊,企业欠薪,地方上缴,家庭实领救助");
        var inputs=Presets.All.ToArray();
        var output=new string[inputs.Length];
        // 只并行不同历史，单局仍按月结算。各自写入内存，按预设顺序落盘。最多三份在算。
        Parallel.For(0,inputs.Length,new ParallelOptions { MaxDegreeOfParallelism=Math.Min(3,Environment.ProcessorCount) },i=>
        {
            var (key,baseCase)=inputs[i];
            using var sequence=new StringWriter(CultureInfo.InvariantCulture);
            var engine=new NationalEngine(baseCase with {Seed=seed});
            foreach(var b in engine.Through(months))
            {
                var f=b.Cities[b.Policy.Target].Firms[6];
                Row(sequence,key,seed,b.Month,b.Cities.Sum(t=>t.Firms.Sum(x=>x.Real)),b.Cities.Sum(t=>t.Firms.Sum(x=>x.Wages)),
                    b.Cities.Sum(t=>t.Consumption),b.Cities.Sum(t=>t.MoneyGap),b.Cities.Sum(t=>t.StockGap),
                    b.Cities.Sum(t=>t.Exports),b.State.LoanFlow,b.Balance(Acct.Bank),b.Balance(Acct.Central),
                    f.Real,f.Licensed,f.Trainees,f.Equipment,f.Fatigue,f.MagicDays,f.Wages,f.Loan,b.State.Rate,
                    b.State.BankRisk,f.Borrowed,f.Orders,f.Plan,f.Sales,f.Stock,f.Price,f.Requested,
                    b.Get($"Industry.{f.C}.{f.K}.missingInputs"),b.Cities.Sum(t=>t.Firms.Sum(x=>x.Jobs)),
                    b.Cities.Sum(t=>t.Deposit),b.State.PublicDebt,b.State.BankOperations,b.Cities.Sum(t=>t.Firms.Sum(x=>x.Loan)),
                    f.JobDays,f.Stop,b.Cities[f.C].Mutual,b.Cities.Sum(x=>x.CreditSales),b.Cities.Sum(t=>t.Firms.Sum(x=>x.Arrears)),
                    b.Cities.Sum(t=>t.Remitted),b.Cities.Sum(t=>t.AidPaid));
            }
            output[i]=sequence.ToString();
        });
        foreach(var rows in output) table.Write(rows);
    }
}
