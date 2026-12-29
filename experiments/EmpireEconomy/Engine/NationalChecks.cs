using System.Diagnostics;
using System.Globalization;

namespace Nolan.EmpireEconomy;

public static class NationalChecks
{
    static void Require(bool ok,string message)
    {
        if(!ok) throw new InvalidDataException("验收失败 · "+message);
    }
    static void Reject(Action action)
    {
        try { action(); }
        catch(Exception ex) when (ex is ArgumentException or InvalidOperationException or InvalidDataException) { return; }
        throw new InvalidDataException("验收失败 · 接受了应当被拒绝的操作。");
    }
    // 单独编译分支可先跑这些试题。没有五组实际结算模块时不会代为伪造月账。
    public static void Kernel()
    {
        var p=new Policy();
        foreach(var x in Presets.All.Values) Presets.Validate(x);
        Reject(()=>NationalEngine.Opening(p with{Target=20}));
        Reject(()=>NationalEngine.Opening(p with{Duration=0}));
        Reject(()=>NationalEngine.Opening(p with{RateBps=-201}));
        Reject(()=>NationalEngine.Opening(p with{RateBps=501}));
        Reject(()=>NationalEngine.Opening(p with{Freight=-.01m}));
        var b=NationalEngine.Opening(p);
        var source=NationalEngine.Opening(p);
        Audit.Shape(b,source);
        var jobs=b.Cities.SelectMany(x=>x.Firms).ToArray();
        Require(jobs.Length==320 && jobs.Sum(x=>x.Jobs)==1_818_000 &&
            b.Cities.Sum(x=>x.Jobless)==121_200 && b.Cities.Sum(x=>x.BaseRevenue)==37_310_000m,"人口或预算基准");
        Require(jobs.Where(x=>x.K<3).Sum(x=>x.Annual)==181_800_000m &&
            jobs.Where(x=>x.K>=3 && x.K<9).Sum(x=>x.Annual)==121_200_000m &&
            jobs.Where(x=>x.K>=9).Sum(x=>x.Annual)==101_000_000m,"行业基期权重");
        Require(b.Cities.Count(x=>x.Firms[3].Jobs>0)==2 && b.Cities.Count(x=>x.Firms[7].Jobs>0)==2,
            "无矿或无专门法术制造的原始地区有虚构产出");
        Require(source.Draw(4,3,7)==b.Draw(4,3,7) &&
            source.Draw(4,3,7)!=NationalEngine.Opening(p with{Seed=p.Seed+1}).Draw(4,3,7),"固定种子");
        var before=b.Cash.Values.Sum();
        b.Month=1;
        Reject(()=>b.Pay(Acct.Bank,Acct.Central,-1,"非法支付"));
        var got=b.Buy(Acct.Home(4),4,3,101.25m,"进口矿盐试验");
        Require(got.Paid==101.25m && b.Shipments.All(x=>x.From!=4) &&
            b.Cities[4].Imports==101.25m && b.Cities.Sum(t=>t.Exports)==101.25m,"跨地调货未配平");
        b.Cities[4].Firms[0].Jobs=1;
        Require(source.Cities[4].Firms[0].Jobs>1 && before==b.Cash.Values.Sum(),"期初共享了可变账户");
        var cut=NationalEngine.Opening(p with{Start=1,Target=4,Freight=0});
        cut.Month=1;
        Require(cut.Buy(Acct.Home(4),4,3,101.25m,"停运试题").Paid==0 &&
            cut.Buy(Acct.Home(4),4,0,10,"本地口粮").Paid==10 && cut.Cities[4].Imports==0,"断运误伤本地");
        var half=NationalEngine.Opening(p with{Start=1,Target=4,Freight=.5m});
        half.Month=1;
        Require(half.Buy(Acct.Home(4),4,3,100,"半程运力").Paid==50,"更换供货地绕过运力上限");
        var merchant=Acct.Shop(4);
        var seller=half.Cities[4].Firms[0];
        var remaining=half.Balance(merchant);
        half.Pay(merchant,Acct.Home(4),remaining-.01m,"预付柜台");
        Require(half.Buy(merchant,4,0,20,"按余款购粮").Paid==.01m && half.Balance(merchant)==0,"无现金透支");
        var stock=seller.Stock;
        half.Make(seller,3.28m);
        half.Waste(seller,1.1m);
        Require(seller.Stock==stock+2.18m,"报损和入库");
        Require(Book.Round(.005m)==0 && Book.Round(.015m)==.02m && Book.Round(.025m)==.02m &&
            Book.Round(-.015m)==-.02m && !decimal.IsNegative(Book.Round(-.005m)),"半赫勒取偶");
        Require(source.Cities[1].Firms[6].TempShare==.40m && source.Cities[4].Firms[4].TempShare==.40m &&
            source.Cities[0].Firms[15].TempShare==.25m,"机械、磨坊与其他临工分配");
        Require(Book.Round(-.00001m)==0 && !decimal.IsNegative(Book.Round(-.00001m)),"零值符号");
        Console.WriteLine("PASS 期初 20 城 × 16 业，404 万居民，181.8 万就业，年增加值权重 4.04 亿。货源、跨城限运、现金不足、库存和参数试题通过。");
    }

    public static void Run()
    {
        Kernel();
        foreach(var module in NationalEngine.Modules())
        {
            module.Check();
            Console.WriteLine("PASS "+module.GetType().Name+" 检查入口");
        }
        var watch=Stopwatch.StartNew();
        var engine=new NationalEngine(Presets.All["base"]);
        Reject(()=>engine.Advance(2));
        int accepted=0,conflict=0;
        Parallel.For(0,3,_=>
        {
            try{engine.Advance(1);Interlocked.Increment(ref accepted);}
            catch(InvalidOperationException){Interlocked.Increment(ref conflict);}
        });
        Require(accepted==1 && conflict==2 && engine.ClosedThrough==1,"重复月结");
        var one=engine.Snapshot();
        // 成对整局复核。第 120 期才停工，前史不得不同。下一期的间接影响不再领这笔补助。
        var walkout=new NationalEngine(Presets.All["strike"] with { Start=120, Duration=1 });
        walkout.Advance(1);
        var same=engine.Save();
        one.Cities[0].Firms[0].Orders=0;
        one.Cash[Acct.Bank]=0; one.Extra.Clear();one.Shipments.Clear();one.Payments.Clear();
        Require(same==engine.Save(),"快照隔离");
        Reject(()=>engine.Advance(1));
        Reject(()=>NationalEngine.Resume(same[..(same.Length/2)]));
        Reject(()=>NationalEngine.Resume(same.Replace("Nolan.EmpireEconomy.1","Nolan.EmpireEconomy.9",StringComparison.Ordinal)));
        var replay=NationalEngine.Resume(same);
        Require(replay.Save()==same,"单月恢复");
        var first=replay.Snapshot();
        decimal year=first.Cities.Sum(t=>t.Firms.Sum(f=>f.Real)),peak=0,ending=0;
        long payments=first.Payments.Count,deliveries=first.Shipments.Count;
        int count=0;
        for (int t=2;t<=240;t++)
        {
            var b=engine.Advance(t);
            payments+=b.Payments.Count;deliveries+=b.Shipments.Count;
            var actual=b.Cities.Sum(c=>c.Firms.Sum(f=>f.Real));
            if(t<=12) year+=actual;
            if(t>=229) ending+=actual;
            peak=Math.Max(peak,actual);
            if(t<=121)
            {
                var w=walkout.Advance(t);
                if(t<120)
                    Require(b.Payments.SequenceEqual(w.Payments) && b.Shipments.SequenceEqual(w.Shipments),
                        "延后停工提前改变了收付或交货");
                var stopped=w.Cities[1].Firms[6];
                if(t==120)
                {
                    decimal lost=b.Cities[1].Firms[6].JobDays-stopped.JobDays;
                    decimal due=Book.Round(Book.Round(stopped.BaseWage*lost/24m)*.25m);
                    var cash=w.Payments.Where(x=>x.From==Acct.Union(1) && x.To==Acct.Home(1) &&
                        x.Reason=="机械工停工互助实领").ToArray();
                    Require(lost>0 && w.Get("Engine.strikeDays.1")==lost && w.Get("Homes.1.strikePaid")==due &&
                        cash.Length==1 && cash[0].Amount==due,"停工与缺料并存时未按实际少做的工日补助");
                    Console.WriteLine($"PASS 铎林第 120 月，实损 {lost:F6} 工日，补助 {due:F2} 洛朗，收付一次。");
                }
                else Require(w.Get("Engine.strikeDays.1")==0 && w.Get("Homes.1.strikePaid")==0,
                    "非停工期发生停工专款");
            }
            if(t==120)
            {
                var checkpoint=engine.Save();
                replay=NationalEngine.Resume(checkpoint);
                Require(replay.ClosedThrough==120 && replay.Save()==checkpoint,"十年断点");
            }
            else if(t>120)
            {
                var r=replay.Advance(t);
                Require(b.Payments.SequenceEqual(r.Payments) && b.Shipments.SequenceEqual(r.Shipments) &&
                    b.Foreign.SequenceEqual(r.Foreign) && b.Notices.SequenceEqual(r.Notices) &&
                    b.Cash.Count==r.Cash.Count && b.Cash.All(kv=>r.Cash.TryGetValue(kv.Key,out var v)&&v==kv.Value) &&
                    b.Extra.Count==r.Extra.Count && b.Extra.All(kv=>r.Extra.TryGetValue(kv.Key,out var v)&&v==kv.Value) &&
                    NationalReports.Json(NationalReports.Frame(b))==NationalReports.Json(NationalReports.Frame(r)),
                    "断点后的逐笔对照 "+t);
                count++;
            }
        }
        Reject(()=>engine.Advance(241));
        Require(engine.Save()==replay.Save() && count==120,"期末完整检查点");
        Require(peak>0 && year>0 && ending>0 && payments>0 && deliveries>0,"没有形成真实经济活动");
        var last=engine.Snapshot();
        Require(last.Year==1047 && last.Calendar==12 && last.Month==240,"截止日");
        Console.WriteLine($"PASS 240 个月，{payments:N0} 笔收付，{deliveries:N0} 份国内交货单。第 120 月恢复后完整核对后 {count} 个月。");
        Console.WriteLine($"基准实际增加值 首年 {year:N2}，第二十年 {ending:N2}。用时 {watch.Elapsed.TotalSeconds:F1} 秒。");
    }
}
