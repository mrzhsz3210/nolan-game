using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Linked.Desk;

internal static class Wire
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict, MaxDepth = 32
    };
    public static string Json<T>(T item) => JsonSerializer.Serialize(item, Options);
    public static T Parse<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)
        ?? throw new JsonException("缺少记录。");
}

internal sealed class Suite
{
    int checks;
    void Ensure(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("验收失败 · " + name);
        ++checks;
    }
    void Invalid(Action act, string name)
    {
        try { act(); }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or JsonException)
        { checks++; return; }
        throw new InvalidOperationException("应拒绝这项操作 · " + name);
    }
    static History Sample(string key) => TwoCitySession.Run(Catalog.Find(key));
    static string Digest(History series) => Wire.Json(Report.Months(series));
    static decimal Wage(TownRecord t, Industry i) => t.City.Sectors.Single(x=>x.Branch==i).TemporaryPay;
    sealed class Sink : IBankObserver
    {
        public List<BankingObservation> Notes { get; } = [];
        public void Observe(BankingObservation note) => Notes.Add(note);
    }

    public void Run(bool sweep)
    {
        var timer = Stopwatch.StartNew();
        CivicEngine.Check();
        Console.WriteLine("PASS 公共资金、冬赈、工会储备及班次重叠");
        HomeEngine.Check();
        Console.WriteLine("PASS 两组家庭、旧欠、五类回单与原始百户对照");
        FirmEngine.Check();
        Console.WriteLine("PASS 生产、替换、企业欠薪、市库与平年原模型复算");
        var baseline = Sample("regular");
        Ensure(baseline.Months.Length==24 && baseline.At(1).Stamp=="1028-01" &&
            baseline.At(24).Stamp=="1029-12", "日历边界");
        foreach (var ex in Catalog.Examples)
        {
            var series = TwoCitySession.Run(ex.Scenario);
            CheckHistory(series);
            string full = Digest(series);
            Ensure(full==Digest(TwoCitySession.Run(Wire.Parse<Experiment>(Wire.Json(ex.Scenario)))), "从原输入重放");
            var manual = new TwoCitySession(ex.Scenario);
            var months=series.Months.Select(x=>manual.Advance(x.Number)).ToArray();
            Ensure(full==Digest(new(ex.Scenario,[..months])),"逐月和整段重放一致");
            var book = new Sink();
            foreach (var m in months) TwoCitySession.Observe(m,book);
            Ensure(book.Notes.Count==48 && book.Notes[39].Month==20 && book.Notes[39].WagePayable==series.At(20).Forge.Output.Deferred,
                "银行只观察已关闭的两城期间");
            Ensure(full==Digest(series),"观察不得改账");
        }
        CheckReplay(baseline);
        CheckInterventions(baseline);
        CheckViews(baseline);
        Console.WriteLine($"PASS 联合专项 {checks:N0} 项检查，{Catalog.Examples.Length} 组完整历史，逐月推进与两次重放吻合。");
        if (sweep) Sweep();
        Console.WriteLine($"总用时 {timer.Elapsed.TotalSeconds:F2} 秒");
    }

    void CheckHistory(History h)
    {
        var policy=h.Scenario.Policy;
        var c0=CivicEngine.Open();
        foreach (var row in h.Months)
        {
            Ensure(row.Opening==c0,"专款跨月");
            c0=row.Civic.End;
            foreach (var town in new[]{row.Elm,row.Forge})
            {
                var m=row.Number;
                Ensure(town.Output.Input.CashPay+town.Output.Deferred==town.Output.Earned+town.Output.ArrearsPaid,"应发转实发");
                Ensure(town.Output.ArrearsPaid==town.Output.Start.Payable && town.Settlement.End.Payable==town.Output.Deferred,"本期旧欠按原数清偿");
                Ensure(town.City.Counters.Sum(x=>x.Next.Owed)==town.Owed && town.Settlement.Combined.Sum(x=>x.Sales)==town.City.Retail,"五柜应收销售核对");
                Ensure(town.Homes.Heavy.Count+town.Homes.Other.Count==town.Output.Input.Roster.Workers,"人数不可凭空变动");
                if (m>1)
                {
                    var prior=h.At(m-1).At(town.City.Name==Sites.ElmCity?0:1);
                    Ensure(town.Output.Start==prior.Settlement.End, "企业完整带入");
                    Ensure(town.Homes.Heavy.Bill.Start.Owed==prior.Homes.Heavy.Bill.End.Owed &&
                           town.Homes.Other.Bill.Start.Savings==prior.Homes.Other.Bill.End.Savings,"两户组不互抵");
                }
            }
        }
        foreach (int year in new[]{1028,1029})
        foreach (int city in new[]{0,1})
        foreach (int group in new[]{0,1})
        {
            var appointments=h.Months.Where(m=>m.Year==year).Select(m=>m.At(city).Homes)
                .Select(v=>group==0?v.Heavy:v.Other).Select(g=>g.Bill).ToArray();
            Ensure(appointments[0].Start.Savings+appointments.Sum(x=>x.Income+x.Grant)
                ==appointments.Sum(x=>x.Collected)+appointments[^1].End.Savings, "年度现金非负且平衡");
            Ensure(appointments[0].Start.Owed+appointments.Sum(x=>x.Credit)
                ==appointments.Sum(x=>x.Returned)+appointments[^1].End.Owed, "年度欠款滚存");
            Ensure(appointments.Sum(x=>x.Need)==appointments.Sum(x=>x.Sales+x.Short),"未满足的需要保留在所属月份");
        }
        var aug=h.At(20);
        var sept=h.At(21);
        Ensure(Enumerable.Range(1,24).Count(x=>!(x==20 || x==21) && h.At(x).Forge.Output.ArrearsPaid!=0)==0,"不在错误月份补发");
        Ensure(aug.Civic.Forge.OffDays == policy.Cut+policy.Strike-aug.Civic.OverlapDays &&
            aug.Forge.Output.LostWorkdays == aug.Civic.Forge.OffDays*aug.Forge.Output.Input.Roster.Workers, "同一工班去重");
        Ensure(sept.Forge.Output.ArrearsPaid == aug.Forge.Settlement.End.Payable && sept.Forge.Settlement.End.Payable==0,"九月按旧欠补足");
        Ensure(aug.Civic.UnionSent==sept.Civic.UnionArrived&&sept.Civic.End.UnionTransit==0,"跨会在途结清");
        Ensure(h.Months.Sum(x=>x.Civic.Elm.Relief.Total)+c0.Unclaimed+c0.AidTransit==h.Months.Sum(x=>x.Civic.AidSent),"累计救助来源");
        Ensure(c0.ElmFund+c0.ForgeFund+c0.UnionTransit+h.Months.Sum(x=>x.Civic.Forge.Mutual.Total)==
            CivicEngine.Open().ElmFund+CivicEngine.Open().ForgeFund,"两地互助储备");
    }

    void CheckReplay(History normal)
    {
        var live = new TwoCitySession(normal.Scenario);
        Invalid(()=>live.Advance(2),"跳月");
        var first=live.Advance(1);
        Invalid(()=>live.Advance(1),"重复");
        first.Elm.Homes.End.Heavy.Debt[0]=999999;
        first.Forge.Output.Input.Indices[0]=1;
        var isolated=live.Advance(2);
        Ensure(isolated.Elm.Homes.Heavy.Bill.Start.Owed==normal.At(2).Elm.Homes.Heavy.Bill.Start.Owed,"快照数组不冒充期初");
        Ensure(isolated.Forge.Output.Input.Indices[0]==normal.At(2).Forge.Output.Input.Indices[0],"价格数组独立");
        for (int t=3;t<=24;t++) live.Advance(t);
        Invalid(()=>live.Advance(25),"不能静默越过两年");
        Invalid(()=>TwoCitySession.Run(new(new(Cut:7))),"非法班簿");
        Invalid(()=>TwoCitySession.Run(new(new((ReliefMode)99))),"未定义政策");
        Invalid(()=>Wire.Parse<Experiment>("{\"policy\":{},\"publicCash\":9999999}"),"拒绝注入余额");
        var concurrent=new TwoCitySession(normal.Scenario);
        int ok=0, rejected=0;
        Parallel.For(0,8,_=>{
            try { concurrent.Advance(1); Interlocked.Increment(ref ok); }
            catch(InvalidOperationException) { Interlocked.Increment(ref rejected); }
        });
        Ensure(ok==1 && rejected==7 && concurrent.ClosedThrough==1,"并发请求只能关同一月一次");
        var partial = TwoCitySession.Run(normal.Scenario,12);
        Ensure(Digest(partial)==Digest(new History(normal.Scenario,normal.Months[..12])),"快进不能改写前一年");
    }
    void CheckInterventions(History h)
    {
        var a=h.At(11);
        var b=h.At(12);
        var late=Sample("late");
        var eq=Sample("equal").At(11);
        var other=Sample("waiting");
        var stock=Sample("freight");
        var basic=Sample("empty");
        Ensure(a.Civic.Approved==eq.Civic.Approved && a.Elm.MoneyGap<eq.Elm.MoneyGap && a.Elm.Paid>eq.Elm.Paid,"同额分配落到不同家庭");
        Ensure(a.Elm.ShortStock==eq.Elm.ShortStock && a.Elm.ShortStock>0,"现金不能消灭供给短缺");
        Ensure(late.At(11).Civic.End.AidTransit==a.Civic.Approved && late.At(11).Civic.Elm.Relief.Total==0
            && late.At(12).Civic.Elm.Relief.Total==a.Civic.Approved && late.At(12).Civic.AidSent==0,
            "跨月冬赈一次领款");
        Ensure(other.At(24).Civic.End.Unclaimed==a.Civic.Approved && other.At(11).Elm.NewSales==basic.At(11).Elm.NewSales &&
            other.At(11).Civic.End.AidTransit==0,"到站未领不抵缺");
        Ensure(a.Elm.Output.Input.Workdays==late.At(11).Elm.Output.Input.Workdays && a.Elm.NewSales>late.At(11).Elm.NewSales &&
            Wage(b.Elm,Industry.LightIndustry)>Wage(late.At(12).Elm,Industry.LightIndustry),"消费传导至下期用工");
        Ensure(stock.At(11).Civic.FreightCost>0 && stock.At(11).Elm.ShortStock<a.Elm.ShortStock &&
            stock.At(12).Civic.End.PublicCash<b.Civic.End.PublicCash, "备用粮路有成本");
        foreach(int t in new[]{11,12})
        {
            var usual = h.At(t).Elm;
            var extra = stock.At(t).Elm;
            Ensure(usual.City.FoodLoss == extra.City.FoodLoss &&
                extra.Output.Input.Policy.ExtraFoodShare == .10m &&
                extra.City.FoodLoss == extra.Output.Input.Policy.FoodLoss + .10m &&
                stock.At(t).Civic.FreightCost == 81.80m, "同城普通货架维持原缺货率，专项只补名册份额");
            Ensure(Wire.Json(Voices.Read(h,t,5,false)) == Wire.Json(Voices.Read(stock,t,5,false)),
                "没有把磨坊的专门运力送给没药");
        }
        Ensure(stock.At(11).Elm.City.MissingGoods-stock.At(11).Elm.ShortStock ==
            a.Elm.City.MissingGoods-a.Elm.ShortStock && stock.At(11).Elm.City.Real==a.Elm.City.Real,
            "备用运力不改变同月其余居民缺货或全城产出");
        var repair=Sample("repairs");
        var alt=repair.At(11).Elm;
        Ensure(a.Elm.NewSales==alt.NewSales && a.Elm.Paid==alt.Paid && a.Elm.Owed==alt.Owed, "改变次序的受控对照");
        var shift=alt.Homes.Receipts[4].Cash-a.Elm.Homes.Receipts[4].Cash;
        Ensure(shift>0 && shift==a.Elm.Homes.Receipts[3].Cash-alt.Homes.Receipts[3].Cash,"分项回款移位");
        Ensure(a.Elm.City.Real==alt.City.Real && a.Elm.City.WorkingDays==alt.City.WorkingDays,"本月不倒算");
        var later=repair.At(12).Elm;
        Ensure(Wage(later,Industry.HouseholdServices)>Wage(b.Elm,Industry.HouseholdServices)
            && Wage(later,Industry.LightIndustry)<Wage(b.Elm,Industry.LightIndustry)
            && later.City.Sectors[5].Days<b.Elm.City.Sectors[5].Days && later.City.Sectors[12].Value>b.Elm.City.Sectors[12].Value,
            "实际进入次期用工和产出");
        Ensure(Sample("cash").At(11).Elm.NewSales==a.Elm.Paid && a.Elm.NewCredit>0,"赊购不是回款");
        var d=h.At(20);var e=h.At(21);
        var paid=Sample("onTime");
        Ensure(d.Civic.Forge.OffDays==5 && d.Civic.OverlapDays==1 && d.Forge.Output.LostOutput>0 &&
            d.Forge.Output.LostWorkdays==47250,"上下半月减班与停工重叠");
        Ensure(d.Forge.Output.Deferred>0 && d.Forge.Output.Earned==paid.At(20).Forge.Output.Earned &&
            d.Forge.City.Real==paid.At(20).Forge.City.Real,"只延发不增减产出");
        Ensure(e.Forge.Output.ArrearsPaid==d.Forge.Output.Deferred && e.Forge.Recovered>0 &&
            e.Forge.NewSales==e.Forge.Paid+e.Forge.NewCredit,"旧赊偿还与补薪不重复");
        var refused=Sample("refused");
        Ensure(refused.At(20).Civic.UnionSent==0 && d.Civic.UnionSent>0 &&
            d.Civic.Forge.Mutual.Total==refused.At(20).Civic.Forge.Mutual.Total &&
            e.Civic.Forge.Mutual.Total>refused.At(21).Civic.Forge.Mutual.Total,"出资授权与汇回");
        var old=Sample("oldRate");
        Ensure(d.Forge.Output.Earned==old.At(20).Forge.Output.Earned && e.Forge.Output.ArrearsPaid==old.At(21).Forge.Output.ArrearsPaid
            && e.Forge.Output.Earned>old.At(21).Forge.Output.Earned,"新约不追溯改工资");
        Ensure(h.At(24).Forge.City.TaxesPaid>=0 && d.Forge.Settlement.LocalRevenue < Sample("noCuts").At(20).Forge.Settlement.LocalRevenue,
            "实际税源与生产同向传导");
        Console.WriteLine($"PASS 白榆 11 月实付 {alt.Paid:F2}，成交 {alt.NewSales:F2}，转移 {shift:F2}。12 月轻工临工 {Wage(b.Elm,Industry.LightIndustry):F2} → {Wage(later,Industry.LightIndustry):F2}，服务临工 {Wage(b.Elm,Industry.HouseholdServices):F2} → {Wage(later,Industry.HouseholdServices):F2}。");
        Console.WriteLine($"PASS 铎林 8 月欠薪 {d.Forge.Output.Deferred:F2}、互助实发 {d.Civic.Forge.Mutual.Total:F2}、在途 {d.Civic.UnionSent:F2}。9 月补发 {e.Forge.Output.ArrearsPaid:F2}，实际还赊 {e.Forge.Recovered:F2}。");
    }

    void CheckViews(History h)
    {
        var delayReference=Sample("late");
        foreach(var pair in Catalog.Pairs) { _=Catalog.Find(pair.A); _=Catalog.Find(pair.B); }
        for (int i=1;i<=24;i++)
        for (int r=1;r<=5;r++)
        {
            var projection=Voices.Read(h,i,r,true);
            var full=Wire.Json(projection);
            Ensure(!full.Contains("cashPay")&&!full.Contains("publicCash")&&!full.Contains("unionTransit")&&!full.Contains("choices"),"角色不泄漏总账");
            if (r!=4) Ensure(projection.Attached==false&&full==Wire.Json(Voices.Read(h,i,r,false)), "来访者授权范围");
            if(i<11) Ensure(full == Wire.Json(Voices.Read(delayReference,i,r,true)),"来报不得预读未来");
        }
        var allowed=Voices.Read(h,11,4,true);
        var without=Voices.Read(h,11,4,false);
        Ensure(allowed.Attached&&!without.Attached&&!without.Paragraphs.Any(t=>t.Contains("赊购字据")), "当事人授权单独开关");
        Ensure(!Voices.Read(h,11,5,true).Paragraphs.Any(t=>t.Contains("班条")||t.Contains("温特")), "没药没有委托内容");
        Ensure(Wire.Json(Voices.Read(h,11,1,false))==Wire.Json(Voices.Read(Sample("late"),11,1,false)),
            "同批复不推知实领");
        Ensure(Wire.Json(Voices.Read(h,12,2,false))!=Wire.Json(Voices.Read(Sample("late"),12,2,false)),
            "公主收到清册后可区分");
        string Letter(string plan,int time,int role=2) =>
            string.Join("", Voices.Read(Sample(plan),time,role,false).Paragraphs);
        Ensure(Voices.Read(h,1,2,false).Office=="受托查访" && Letter("regular",1).Contains("呈报意见") &&
            Voices.Read(h,2,2,false).Office=="政务会议" && Letter("regular",2).Contains("敕令已经生效") &&
            Voices.Read(h,3,2,false).Office=="政务会议","首次敕令前后依第 74 章核对月末权限");
        foreach(var plan in new[]{"empty","watch","late"})
        {
            var nov = Letter(plan,11);
            Ensure(!nov.Contains("市府已确认") && nov.Contains(plan=="late" ? "仍在路上":"没有拨出"),"未到站不生成收讫记录");
            Ensure(!Letter(plan,12).Contains("清册现已送到"),"上月无款不生成签领册");
            Ensure(Letter(plan,13).Contains("清册现已送到") == (plan=="late"),"迟到款与未拨款分开");
        }
        Ensure(Letter("late",12).Contains("市府已确认") &&
            Letter("regular",12).Contains("清册现已送到") &&
            Letter("waiting",12).Contains("到站待领 656.00"),"收款与到户异月核对");
        Ensure(Letter("onTime",21).Contains("月底没有未付") &&
            Letter("regular",21).Contains("仍欠工钱") && Letter("regular",22).Contains("已结清") &&
            !Letter("regular",22).Contains("是否已经补发"),"欠薪凭据以送到的时期为准");
        Ensure(Voices.Read(h,1,4,false).Person=="温特" && Letter("regular",1,4).Contains("尚未赴任") &&
            Letter("regular",4,4).Contains("前史") && !Letter("regular",6,5).Contains("试买") &&
            Letter("regular",7,5).Contains("一篮"),"第四篇登记前按真实经历和称呼回看");
        Invalid(()=>Voices.Read(h,11,6,false),"未知人物");
    }

    private static void Sweep()
    {
        // 穷举界面可选的完整输入，每条历史都从同一起点重建。最大并行四条，不写共享状态。
        const int count=5*2*2*2*3*3*3*2*2*2*2;
        int verified=0;
        Parallel.For(0,count,new ParallelOptions{MaxDegreeOfParallelism=Math.Min(4,Environment.ProcessorCount)},key=>
        {
            int cursor=key;
            int Pull(int options){int v=cursor%options;cursor/=options;return v;}
            bool Flag()=>Pull(2)==1;
            var ex=new Experiment(new((ReliefMode)Pull(5),Flag(),Flag(),(PaymentOrder)Pull(2),
                2*Pull(3),4*Pull(3),Pull(3),Flag(),Flag(),Flag()),Flag());
            try
            {
                var run=TwoCitySession.Run(ex);
                new Suite().CheckHistory(run);
                Interlocked.Increment(ref verified);
            }
            catch (Exception err) { throw new InvalidOperationException($"组合 {key} · {ex}",err); }
        });
        if(verified!=count) throw new InvalidOperationException("未跑完全部组合");
        Console.WriteLine($"PASS 穷举 {verified:N0} 条 24 个月路径，{verified*48:N0} 个城市月、{verified*48*5:N0} 份柜台月结。");
    }
}
