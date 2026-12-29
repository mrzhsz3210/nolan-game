using System.Collections.ObjectModel;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;

namespace Nolan.EmpireEconomy;

public static class Presets
{
    public static IReadOnlyDictionary<string,Policy> All { get; } = Build();

    static IReadOnlyDictionary<string,Policy> Build()
    {
        var normal = new Policy();
        var orders = normal with { Demand=1.35m };
        var work = orders with { Labor=1.45m };
        return new ReadOnlyDictionary<string,Policy>(new Dictionary<string,Policy>(StringComparer.Ordinal)
        {
            ["base"]=normal, ["orders"]=orders, ["overload"]=work,
            ["equipment"]=work with { Equipment=2.5m }, ["training"]=work with { Training=2.5m },
            ["loose"]=normal with { Credit=1.65m }, ["tight"]=normal with { Credit=.35m },
            ["blockade"]=normal with { Freight=.15m }, ["crisis"]=normal with { Panic=.8m },
            ["strike"]=normal with { Strike=.25m }, ["aid"]=normal with { Aid=1.75m },
            ["rateUp"]=normal with { RateBps=250 }, ["rateDown"]=normal with { RateBps=-150 }
        });
    }

    public static void Validate(Policy p)
    {
        ArgumentNullException.ThrowIfNull(p);
        if(p.Start is <1 or >240 || p.Duration is <1 or >240 || p.Target is <0 or >=20 ||
            p.Demand is <.60m or >1.60m || p.Labor is <.75m or >1.5m || p.Equipment is <0 or >3 ||
            p.Training is <0 or >3 || p.Credit is <0 or >2 || p.Freight is <0 or >1 ||
            p.Panic is <0 or >1 || p.Strike is <0 or >.5m || p.Aid is <0 or >2 ||
            p.RateBps is <-200 or >500)
            throw new ArgumentOutOfRangeException(nameof(p),"时间、目标地区或试验参数超出范围。");
    }
}

public sealed partial class NationalEngine
{
    public const int Horizon=240;
    private static readonly Lazy<Book> Foundation=new(Generate);
    private static readonly string[] Labels=["种植业","畜牧业","林业","采矿与制盐","农林产品加工","轻工业","重工业与机械制造",
        "法术制造","建筑业","商业贸易","交通运输","金融","生活服务","医疗与社会工作","专业与文化服务","行政与国防"];
    public static IReadOnlyList<string> Sectors {get;} = Array.AsReadOnly(Labels);

    // 用第 27 章同一份整数人数和最大余数分配。核心只取 Open，不调用原十年试验的下一期或其剧情冲击。
    static Book Generate()
    {
        var trial=WinterCalibration.OpeningTrial();
        var opening=new EconomicRun(trial,FinanceMode.Managed).Open();
        var b=new Book {Cities=new Town[opening.Cities.Length]};
        b.State.PublicDebt=opening.Treasury.Principal;
        b.State.PublicLimit=opening.Treasury.Limit;
        b.Cash[Acct.Central]=opening.Treasury.Cash;
        b.Cash[Acct.Outside]=200_000_000m;
        foreach(var (regional,c) in opening.Cities.Select((x,i)=>(x,i)))
        {
            var pop=regional.Population;
            var city=new Town
            {
                Id=c,Name=pop.District.Name,Residents=pop.Residents,BaseResidents=pop.Residents,
                Jobless=pop.Seeking,Firms=new Firm[16],LastRevenue=pop.District.PriorRevenue,
                BaseRevenue=pop.District.PriorRevenue,LocalDebt=regional.Purse.Principal,LocalLimit=regional.Purse.Limit
            };
            b.Cities[c]=city;
            b.Cash[Acct.Local(c)]=regional.Purse.Cash;
            decimal wages=0;
            for (int k=0;k<16;k++)
            {
                var jobs=pop.Industries[k].Total;
                var annual=regional.Potential[k];
                var normal=Book.Round(annual/12);
                var pay=Book.Round(normal*.6m);
                var gross=normal+Book.Round(normal*(k<3?.25m:k<9?.50m:.10m));
                var firm=new Firm
                {
                    C=c,K=k,BaseJobs=jobs,Jobs=jobs,Normal=normal,Annual=annual,
                    BaseWage=jobs==0?0:decimal.Round(pay/jobs,8),
                    TempShare=k is >=3 and <=7 or 10 ? .40m : .25m,
                    Stock=Book.Round(gross*(k==0?10m:k>=9?.45m:k is 3 or 6 or 7?1.35m:1m)),Orders=gross,Loan=Book.Round(normal*.5m)
                };
                city.Firms[k]=firm;
                wages+=pay;
                b.Cash[firm.Account]=Book.Round(normal*2.5m);
            }
            b.Cash[Acct.Home(c)]=Book.Round(wages*.5m);
            b.Cash[Acct.Shop(c)]=Book.Round(wages*.2m);
            b.Cash[Acct.Union(c)]=Book.Round(wages*.05m);
            city.Deposit=wages;
        }
        b.Cash[Acct.Bank]=Book.Round(b.Cities.Sum(c=>c.Deposit)*1.2m);
        if(b.Cities.Length!=20 || b.Cities.Sum(x=>x.Residents)!=4_040_000 ||
            b.Cities.SelectMany(x=>x.Firms).Sum(x=>x.Annual)!=404_000_000m ||
            b.Cities.Sum(x=>x.BaseRevenue)!=37_310_000m || opening.Cities.Sum(x=>x.Levy.Due)!=6_949_500m ||
            b.Cities[1].Name!="铎林" || b.Cities[4].Name!="白榆" ||
            opening.Treasury.Cash!=900_000 || trial.Authorized.Total!=8_000_000)
            throw new InvalidOperationException("第 27 章开局和引用版本存在差异。");
        return b;
    }

    public static Book Opening(Policy policy)
    {
        Presets.Validate(policy);
        var b=Duplicate(Foundation.Value,false);
        b.Policy=policy;
        AttachMarket(b);
        return b;
    }

    // 快照与调用者隔离。基础字段穷举，避免从本月流水误读上一月的发放。完整复制单行仅用于对外传递。
    static Book Duplicate(Book old,bool reset)
    {
        var b=new Book
        {
            Month=old.Month,Policy=old.Policy, Cities=new Town[old.Cities.Length],
            Cash=new(old.Cash,StringComparer.Ordinal), Extra=new(old.Extra,StringComparer.Ordinal),
            State=reset?new Nation{PublicDebt=old.State.PublicDebt,PublicLimit=old.State.PublicLimit,
                BankLoss=old.State.BankLoss,BankRisk=old.State.BankRisk}:old.State.CopyForEngine()
        };
        if(!reset)
        {
            b.Payments=[.. old.Payments]; b.Shipments=[.. old.Shipments]; b.Foreign=[.. old.Foreign]; b.Notices=[.. old.Notices];
        }
        for(int c=0;c<old.Cities.Length;c++)
        {
            var x=old.Cities[c];
            var y=reset?new Town
            {
                Id=c,Name=x.Name,Residents=x.Residents,BaseResidents=x.BaseResidents,Jobless=x.Jobless,
                LastRevenue=x.LastRevenue,BaseRevenue=x.BaseRevenue,LocalDebt=x.LocalDebt,
                LocalLimit=x.LocalLimit,Deposit=x.Deposit,TradeDebt=x.TradeDebt
            }:x.CopyForEngine();
            y.Firms=new Firm[x.Firms.Length];
            b.Cities[c]=y;
            for (int k=0;k<x.Firms.Length;k++)
            {
                var f=x.Firms[k];
                y.Firms[k]=reset?new Firm
                {
                    C=c,K=k,Jobs=f.Jobs,BaseJobs=f.BaseJobs,Normal=f.Normal,Annual=f.Annual,BaseWage=f.BaseWage,
                    TempShare=f.TempShare, Capacity=f.Capacity,Price=f.Price,Stock=f.Stock,Orders=f.Orders,
                    Loan=f.Loan,Arrears=f.Arrears,Licensed=f.Licensed,Trainees=f.Trainees,
                    Equipment=f.Equipment,Fatigue=f.Fatigue
                }:f.CopyForEngine();
            }
        }
        return b;
    }
}
