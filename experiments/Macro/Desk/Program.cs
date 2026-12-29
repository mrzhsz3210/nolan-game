using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("zh-CN");
var root = Path.GetFullPath(args.FirstOrDefault() ?? "artifacts/macro");
Directory.CreateDirectory(root);
var report = Assembly.GetExecutingAssembly();
using var reader = new StreamReader(report.GetManifestResourceStream("Nolan.Macro.Review.html")!);
var template = reader.ReadToEnd();
var assignments = (from story in Enum.GetValues<Story>() from policy in Enum.GetValues<Policy>()
                   from mode in Enum.GetValues<FinanceMode>() select new Plan(story,policy,mode)).ToArray();
var samples = assignments.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(Observe).ToArray();
var cases = Enum.GetValues<Cause>().Select(cause =>
{
    var first = Workshop.Close(cause,Remedy.Defer);
    return new {
        clues = Enum.GetValues<Source>().Select(s=>Workshop.Inquiry(cause,s)),
        first,
        steps = Enum.GetValues<Remedy>().Select(r=>{
            var second = Workshop.Close(cause,r,first);
            return new { second, finish = Enum.GetValues<Remedy>().Select(k=>Workshop.Close(cause,k,second)) };
        })
    };
});
var taxes = new[]{"old","a","b"}.Select(law=>WinterMarket.TaxBook(law,true,true));
var walkouts = from j in new[]{false,true} from days in new[]{2,4,8,12,16,24}
               from buffer in new[]{0,1,3,6} from alt in new[]{0m,.1m,.5m,.85m,1}
               select ActionTest.Run(j,days,buffer,alt);
var data = new { cases, disbursements = ReceiptTest.Compare(), rosters = ReceiptTest.Registers(), shop = WhiteElm.Compare(), cabinet = Cabinet.Compare(), samples = samples.Select(x=>x.View), bands = TaxTest.Bands(), taxes,
    deferral = new[]{TaxTest.Elm(false,false),TaxTest.Elm(true,false),TaxTest.Elm(true,true)}, walkouts };
var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
var json = JsonSerializer.Serialize(data,options).Replace("<","\\u003c",StringComparison.Ordinal);
if (!template.Contains("/*DATA*/")) throw new InvalidOperationException("Missing page data slot.");
File.WriteAllText(Path.Combine(root,"诺岚经济推演.html"),template.Replace("/*DATA*/",json),new UTF8Encoding(false));
string[] stories = ["无冲击","扩产换机","全国歉收","煤船延误","工业撤单","信用收缩","断煤与信用收缩","必经危机","扩产后遭遇歉收与断煤","信用宽松与扩张","白榆歉收与断运"];
string[] policies = ["不动用","提前保供","到户补助","预备周转","试销订单"];
string[] modes = ["完全托管","宏观调控","全面管理"];
using var table = new StreamWriter(Path.Combine(root,"十年逐月结果.csv"),false,new UTF8Encoding(true));
table.WriteLine("场景,安排,模式,年,月,实际增加值_洛朗,名义增加值_洛朗,实物缺口年度吨,未满足需要_洛朗,中央实收_洛朗,中央支出_洛朗,现金_洛朗,其中民生专款余额_洛朗,未锁定现金_洛朗,本金_洛朗,欠付_洛朗,累计专项支出_洛朗,铎林机械业平均工日,白榆食品价格指数,按各城支出加权的普通受雇户生活成本指数,求职人数,全体就业工日合计,必经接管次数");
foreach (var result in samples)
    foreach (var row in result.Csv)
        table.WriteLine($"{stories[(int)result.Input.Story]},{policies[(int)result.Input.Policy]},{modes[(int)result.Input.Mode]},{row}");
BudgetExport.Write(root,data.cabinet);
Console.WriteLine($"Wrote {samples.Length} x 120 months, {data.cabinet.Length*3} appropriation paths and interactive review to {root}");

static decimal R(decimal amount) => decimal.Round(amount,2);
static decimal Wan(decimal amount) => decimal.Round(amount/10000,4);
static object Table(City c) => new {
    n=c.Name, r=Wan(c.Real), w=R(c.WorkingDays/c.Jobs), f=R(c.Prices.Food),
    l=R(c.Cost), h=R(c.Prices.Housing), x=R(c.Unmet), a=R(c.Given), qty=R(c.MissingGoods),
    p=R(c.NextOrder*100), t=Wan(c.TaxesPaid), y=Wan(c.RevenueYear), b=Wan(c.Levy.Due),
    hrd=c.Hired, jobs=c.Jobs, seekers=c.Seeking
};
static (Plan Input, object View, string[] Csv) Observe(Plan plan)
{
    var sim = new Empire(plan);
    var s = sim.Open();
    var rows = new List<object>();
    var csv = new List<string>();
    var annual = new List<object>();
    decimal real=0, nominal=0, revenue=0, gap=0, expenses=0;
    for(int t=1;t<=120;t++)
    {
        var old=s;
        s=sim.Next(old);
        var d=s.At("铎林");
        var e=s.At("白榆");
        real+=s.Real; nominal+=s.Nominal; revenue+=s.Received; gap+=s.Gap; expenses+=s.Spending;
        csv.Add(FormattableString.Invariant($"{s.Year},{(t-1)%12+1},{s.Real},{s.Nominal},{s.UnservedTons},{s.Gap},{s.Received},{s.Spending},{s.Treasury.Cash},{s.Restricted},{s.FreeCash},{s.Treasury.Principal},{s.Treasury.Payable},{s.Optional},{R(d.TempDays)},{R(e.Prices.Food)},{R(s.Cost)},{s.Cities.Sum(c=>c.Seeking)},{R(s.Work)},{s.RequiredEntries}"));
        if(t%12==0) {
            annual.Add(new { year=s.Year, dRev=Wan(d.RevenueYear), dDue=Wan(d.Levy.Due), dPaid=Wan(d.Levy.Paid), dWelfare=Wan(d.Levy.Designated), dCash=Wan(d.Purse.Cash), dLoan=Wan(d.Purse.Principal), dDrawn=Wan(d.DrawnYtd), dInterest=d.InterestYtd, dOwed=Wan(d.TaxDue), real=Wan(real), nominal=Wan(nominal), rev=Wan(revenue), gap=Wan(gap),
                spend=Wan(expenses), cash=Wan(s.Treasury.Cash), locked=Wan(s.Restricted), free=Wan(s.FreeCash), debt=Wan(s.Treasury.Principal), due=Wan(s.Treasury.Payable) });
            revenue=real=nominal=gap=expenses=0;
        }
        int shift=t-plan.Start;
        if(shift is < -3 or > 9 && shift != 12) continue;
        var witness = Witness.From(s,old);
        var wallet = new Visit(5,100);
        var purchase = wallet.Purchase(witness,true,true);
        rows.Add(new {
            t, shift, real=Wan(s.Real), nominal=Wan(s.Nominal), gap=Wan(s.Gap), physical=Wan(s.Cities.Sum(c=>c.MissingGoods)),
            rev=Wan(s.Received), due=Wan(s.Treasury.Payable), cash=Wan(s.Treasury.Cash), free=Wan(s.FreeCash), spending=Wan(s.Spending),
            allocation=Wan(s.Optional), aid=Wan(s.Cities.Sum(c=>c.Given)), shortTons=s.UnservedTons, s.FreeGrain,
            released=s.SupplyTons, s.RequiredEntries, s.Response, bank=s.Banking*100,
            roster = shift == 0 ? PayrollBand.From(d.Sectors[(int)Industry.Machinery-1]) : (IEnumerable<PayrollBand>?)null,
            days=R(d.TempDays), d.WageIndex, d.SkilledIndex, power=R(d.RealWage), before=R(d.RealWage*d.TempDays/24),
            factory=R(d.Sectors[6].Delivered*100), d.OpenedPlaces, rent=R(d.Prices.Housing),
            heating=R(e.Prices.Heating), efood=R(e.Prices.Food), work=R(e.Sectors[10].HoursRatio*24),
            cost=R(s.Cost), stability=R(s.Stability),
            witness, purchase, cities = shift is 0 or 1 or 2 or 12 ? s.Cities.Select(Table).ToArray() : null
        });
    }
    return (plan,new{plan.Story, plan.Policy,plan.Mode,plan.Start,annual,rows},csv.ToArray());
}
