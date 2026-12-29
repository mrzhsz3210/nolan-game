using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Reflection;
using Nolan.EmpireEconomy;
using Nolan.EmpireReview;

Console.OutputEncoding = new UTF8Encoding(false);
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["--stress"]) { BoundaryReview.Run(); return; }
if (args.Length is not (0 or 1 or 2) || (args.Length==1 && args[0]!="--smoke") || (args.Length==2 && args[0]!="--out"))
    throw new ArgumentException("EmpireReview [--smoke | --stress | --out <folder>]");
var watch=Stopwatch.StartNew();
var paths=new Dictionary<string,Policy>(Presets.All);
var reference = paths["base"];
bool smoke=args.Length==1;
if(smoke) paths=new(){["base"]=reference};
else
{
    // 在原来十年的边界前加压，跨过边界后再恢复。另在最后一年才开始一次干预。
    paths["late"]=reference with { Start=114, Duration=24, Target=2,
        Demand=1.32m, Labor=1.26m, Training=2m, Credit=.65m, Freight=.62m, RateBps=125 };
    paths["last"]=reference with { Start=229,Duration=12,RateBps=250,Strike=.22m };
    paths["otherSeed"]=reference with { Seed=721 };
    paths["singleStrike"]=paths["strike"] with { Start=120,Duration=1 };
}
var results=new Dictionary<string,MonthSummary[]>();
long payments=0, shipments=0;
foreach(var (name,policy) in paths)
{
    var engine=new NationalEngine(policy);
    var prior=engine.Snapshot();
    var check=new MonthlyAudit(prior,name);
    var data=new MonthSummary[240];
    NationalEngine? restored=null;
    for(int month=1;month<=240;month++)
    {
        var end=engine.Advance(month);
        check.Check(prior,end,month);
        data[month-1]=MonthSummary.Read(end);
        if(month==120 && name is "base" or "late")
        {
            restored=NationalEngine.Resume(engine.Save());
            Verify(restored.ClosedThrough==120 && MonthSummary.Read(restored.Snapshot())==data[119],
                $"{name} 第十年末断点读回不符");
        }
        if(month>120 && restored!=null)
        {
            var copy=restored.Advance(month);
            Verify(MonthSummary.Read(copy)==data[month-1] && copy.Payments.SequenceEqual(end.Payments) &&
                copy.Shipments.SequenceEqual(end.Shipments), $"{name} 第 {month} 月续算流水不符");
        }
        prior=end;
    }
    Verify(engine.ClosedThrough==240 && prior.Year==1047 && prior.Calendar==12, "最后一个月错误");
    if (restored!=null)
        Verify(restored.Save()==engine.Save(), $"{name} 由第120期恢复后的期末账不一致");
    Verify(data.All(x=>x.Real>0 && x.Need>0 && x.Jobs>0), $"{name} 全国产出、家庭需要或就业退化为零");
    payments+=check.Payments;shipments+=check.Routes;
    results.Add(name,data);
    Console.WriteLine($"{name,-13} {watch.Elapsed.TotalSeconds,7:F2}s  Y1 {data.Take(12).Sum(x=>x.Real):F2}  Y20 {data.TakeLast(12).Sum(x=>x.Real):F2}  末月 {data[^1].Jobs} 人在岗，{data[^1].SupplyingCities} 城开工。");
}
if(args.Length==2)
{
    var output=Path.GetFullPath(args[1]);
    MonthSummary.Write(results,output);
    var self=Assembly.GetExecutingAssembly();
    using var input=new StreamReader(self.GetManifestResourceStream("Ledger.html")!, Encoding.UTF8);
    string version=self.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "1.0";
    var json=JsonSerializer.Serialize(new { data=results, policy=paths, version });
    File.WriteAllText(Path.Combine(output,"诺岚的二十年.html"),input.ReadToEnd().Replace("/*HISTORY*/",json,StringComparison.Ordinal),new UTF8Encoding(false));
}
var normal=results["base"];
Verify(normal.All(x=>x.SupplyingCities==20), "基准中有城市整月无产出");
Verify(normal.Sum(x=>x.ArcaneDays)>0 && normal.Sum(x=>x.Interest)>0 && normal.Sum(x=>x.NewLoans)>0 &&
    normal.Sum(x=>x.CrossCity)>0, "基准未产生施法工作、实付利息、新放贷或跨城贸易");
if(!smoke)
{
    foreach(var (id,p) in paths)
    {
        if(id=="base" || p.Seed!=reference.Seed)continue;
        var series=results[id];
        Verify(series.Take(p.Start-1).SequenceEqual(normal.Take(p.Start-1)), $"{id} 在政策生效以前出现差异");
    }
    Effect("orders","overload",x=>x.Load,"铎林机械业的施术负荷");
    Effect("overload","training",x=>x.Licenses,"铎林机械业的期末持证人数");
    Effect("overload","equipment",x=>x.Equipment,"铎林机械业的设备量");
    Effect("overload","equipment",x=>x.Output,"设备投入后的铎林机械业产出");
    Effect("overload","training",x=>x.Output,"培训后的铎林机械业产出");
    Effect("rateUp","rateDown",x=>x.Interest,"企业实际支付的利息");
    Effect("tight","loose",x=>x.NewLoans,"企业实际提款");
    Effect("tight","loose",x=>x.Real,"信贷传导至全国增加值");
    Effect("base","blockade",x=>x.CrossCity,"跨城货款");
    Effect("base","strike",x=>x.Workdays,"铎林机械业实际工日");
    Verify(results["strike"][36].Workdays==normal[36].Workdays &&
        results["strike"][36].StopPaid==0 && results["strike"][36].StoppedDays==0,
        "第 37 月原有班次未损失，不应按停工比例发专款");
    Effect("base","aid",x=>x.AidPaid,"家庭实际领到的救济");
    Effect("base","late",x=>x.CrossCity,"跨第十年施策的进出货款");
    Effect("base","last",x=>x.Workdays,"第20年的工日");
    var once=results["singleStrike"];
    Verify(once[119].StoppedDays>0 && once[119].StopPaid>0 && once[120].StoppedDays==0 && once[120].StopPaid==0,
        "单月停工互助缺失或跨月重发");
    var high=results["overload"];
    var first=paths["overload"].Start-1;
    Verify(high[first].Focus<results["orders"][first].Focus && high[first].NextFocus<results["orders"][first].NextFocus,
        "加派施术没有消耗并跨月保留心力差异");
    Verify(high[first].Output==results["equipment"][first].Output &&
        high[first].Licenses==results["training"][first].Licenses,"当月新设备或学员提前进入当班生产");
    Verify(results["rateUp"][first].Interest==results["rateDown"][first].Interest,
        "当期改息回改了既有企业合同");
    Effect("base","otherSeed",x=>x.Real,"换种子的实际增加值",false);
}
Console.WriteLine($"PASS {paths.Count} 条历史，{paths.Count*240*20:N0} 个城市月，{paths.Count*240*320:N0} 个行业月。复核 {payments:N0} 笔收付与 {shipments:N0} 笔跨城调货。第 120 期恢复后至 240 期的收付和发货次序相同。");

static void Verify(bool ok,string reason){if(!ok)throw new InvalidDataException(reason);}

void Effect(string a,string b,Func<MonthSummary,decimal> field,string metric,bool compareStart=true)
{
    var first=Array.FindIndex(results[a],x=>field(x)!=field(results[b][x.Month-1]));
    if(first<0)throw new InvalidDataException($"{a} 与 {b} 的{metric}从未分开");
    if(compareStart)Verify(first+1>=Math.Min(paths[a].Start,paths[b].Start), $"{metric} 提前改变");
    Console.WriteLine($"  {metric} · {a} / {b} 第 {first+1} 期出现差异，{field(results[a][first]):0.######} / {field(results[b][first]):0.######}");
}
