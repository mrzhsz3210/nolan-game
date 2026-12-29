using System.Text.Json;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using static BankOperations.Instrument;
using static Nolan.Core.Winter.Economy.Settlement;
using static BankOperations.Study;

namespace BankOperations;

internal static class Verification
{
    private static int count;
    private static readonly JsonSerializerOptions Web=new(JsonSerializerDefaults.Web);
    private static JsonElement Json(object data)=>JsonSerializer.SerializeToElement(data,Web);
    private static void Assert(bool value,string label)
    {
        if(!value)throw new InvalidOperationException("FAIL "+label);
        count++;
    }
    private static void Reject(Action action)
    {
        try { action(); } catch(InvalidOperationException){count++;return;}
        throw new InvalidOperationException("Expected a refusal");
    }

    internal static void Check()
    {
        Calendars();
        Paths();
        Interventions();
        Recovery();
        ArchiveChecks();
        Accounting();
        Mix();
        Console.WriteLine($"PASS 连续经营 {count} 项断言");
    }
    private static void Calendars()
    {
        foreach(var month in Enumerable.Range(12,60))
        foreach(var tool in Enum.GetValues<Instrument>())
        {
            var due=Mandates.Start(tool,month);
            Assert(due>month,"after close");
            if(tool is Reserve or Notes)
                Assert(due%3==1 && (due<=month+3 || tool==Notes && due==19),"quarter");
            else if(tool==Year)
                Assert(due%12==1 && due>=month+3 && due<=month+14,"approval");
            else Assert(due==month+1,"monthly");
            var value=tool switch { Rate=>150, Term=>60, Notes=>1, Reserve=>25, Year=>8, Budget=>1, Repay=>25, _=>1 };
            var single=new Change(tool,value);
            if(due>72) { Reject(()=>Mandates.Initial.Submit(month,[single])); continue; }
            var trial=Mandates.Initial.Submit(month,[single]);
            Assert(trial.Withdraw(tool,month).Queue.IsEmpty,"recall");
            for(int n=month+1;n<due;n++)
            {
                trial=trial.Advance(n,FinanceMode.Manual);
                Assert(trial.Current==Mandates.Initial.Current && trial.Queue.Length==1,"early");
            }
            trial=trial.Advance(due,FinanceMode.Manual);
            Assert(trial.Current==Mandates.Initial.Current.Set(single)&&trial.Queue.IsEmpty,"effective");
        }
        var g=Begin().Do(new("tick",3));
        var staged=g.Do(new("draft",Changes:[new(Rate,150)]));
        Assert(staged.Do(new("discard")).Current==g.Current,"no effect of draft");
        var once=staged.Do(new("issue"));
        Reject(()=>once.Do(new("issue")));
        var returned=once.Do(new("retrieve",(int)Rate));
        Assert(once.Current==returned.Current && returned.Orders.Queue.IsEmpty && returned.Draft.Single().Value==150,
            "retrieve without posting");
        var refiled=returned.Do(new("draft",Changes:[new(Rate,350)])).Do(new("issue"));
        Assert(refiled.Do(new("recall",(int)Rate)).Orders.Queue.IsEmpty && refiled.Current==g.Current,
            "revise and recall");
        var changed=once.Do(new("tick",1));
        var reference=g.Do(new("tick",1));
        Assert(changed.Current.Credit!.NewRate==.045m &&
            changed.Current.Credit.OldInterest==reference.Current.Credit!.OldInterest,"old fixed contracts");
        var twice=changed.Issue(new Change(Rate,650)).Do(new("tick",1));
        Assert(twice.Current.Credit!.NewRate==.095m &&
            twice.Current.Banks.Lines.Any(x=>x.Start==16&&x.Rate==.045m),"second adjustment");
        var month13=Begin().Do(new("tick",1)).Issue(new Change(Reserve,25));
        var revised=month13.Do(new("tick",1)).Issue(new Change(Reserve,22)).Do(new("tick",2));
        Assert(revised.Current.Effective.Single().Request==new Change(Reserve,22),"quarter revision");
        Console.WriteLine("PASS 所有 60 个月、8 种指令的生效窗口，季中替换、撤回与反向调息");
    }

    private static void Interventions()
    {
        var open = Begin();
        var baseline = Traverse(open);
        var high = Traverse(Traverse(open,15).Issue(new Change(Rate,450)));
        var changed = Traverse(Traverse(Traverse(open,15).Issue(new Change(Rate,450)),19)
            .Issue(new Change(Rate,150)));
        EconomyMonth Row(Run g,int t) => g.Months[t-12];
        var april=Row(changed,16);
        var august=Row(changed,20);
        Assert(april.Credit!.OldInterest==11563.85m && april.Credit.NewRate==.075m &&
            april.Credit.OldInterest==Row(baseline,16).Credit!.OldInterest, "April coupon");
        Assert(august.Credit!.NewRate==.045m &&
            august.World.At("铎林").TempDays!=Row(high,20).World.At("铎林").TempDays, "August jobs");
        Console.WriteLine($"PASS 先不动三月，四月新约 7.5% 旧息 {april.Credit.OldInterest:F2}，八月新约 4.5% 铎林机械业临工 {august.World.At("铎林").TempDays:F4} 天，维持高息 {Row(high,20).World.At("铎林").TempDays:F4} 天");

        var adjustment = open.Issue(new Change(Transfer,4)).Do(new("tick",1));
        Assert(adjustment.Current.Fiscal is { Transferred:22000,TransferUsed:4 } &&
            adjustment.Current.World.Spending==Row(baseline,13).World.Spending,"transfer no duplicate spend");
        Reject(()=>adjustment.Issue(new Change(Transfer,2)));
        var last=adjustment.Issue(new Change(Transfer,1)).Do(new("tick",1));
        Assert(last.Current.Fiscal!.TransferUsed==5,"cumulative limit");
        Reject(()=>last.Issue(new Change(Transfer,1)));
        var yearEnd=Traverse(last,24);
        Assert(yearEnd.Issue(new Change(Transfer,5)).Do(new("tick",1)).Current.Fiscal!.TransferUsed==5,"fresh year");
        var year=open.Issue(new Change(Year,8));
        var october=Traverse(year,22);
        Assert(october.Votes.IsEmpty && october.Current.Active.Year==6,"October draft");
        var november=october.Do(new("tick",1));
        Assert(november.Votes.Single().Granted==8 && november.Current.Active.Year==6,"November vote");
        Reject(()=>november.Do(new("recall",(int)Year)));
        var january=november.Do(new("tick",2));
        Assert(january.Current.Active.Year==8 && january.Current.Fiscal!.VotedEnvelope==240000,"January");
        var autumn=Traverse(january,35);
        Assert(autumn.Votes[^1] is { Returned:true,Granted:null },"returned bill");
        var december=autumn.Do(new("tick",1));
        Assert(december.Votes[^1].Granted==6 && december.Current.Active.Year==8,"amended");
        Reject(()=>december.Issue(new Change(Budget,5,3)));
        Assert(december.Do(new("tick",1)).Current.Active.Year==6,"amended authority");
        var poor=Traverse(open.Issue(new Change(Budget,0,0)),22);
        var freight=Traverse(open.Issue(new Change(Budget,6,0)),22);
        Assert(freight.Current.World.Work>poor.Current.World.Work &&
            freight.Current.Fiscal!.Freight==15000,"freight and production");
        var relief=Traverse(open.Issue(new Change(Budget,0,6)),22);
        Assert(relief.Current.Fiscal!.Grants>0 && relief.Current.World.Gap<poor.Current.World.Gap,"real aid");
        var notes=Traverse(open.Issue(new Change(Notes,6)),18);
        Assert(notes.Current.Banks.Office is { Regime:CurrencyRegime.Coin,Outstanding:0 } &&
            notes.Current.World.FreeCash==Row(baseline,18).World.FreeCash,"no authority");
        notes=notes.Do(new("tick",1));
        Assert(notes.Current.Banks.Office is { Regime:CurrencyRegime.Convertible,Outstanding:200000 } &&
            notes.Current.Credit!.Printed==200000 && notes.Current.World.Received==Row(baseline,19).World.Received &&
            notes.Current.World.Treasury.Principal==Row(baseline,19).World.Treasury.Principal,"convertible ceiling");
        Assert(notes.Current.Credit!.Approved!=Row(baseline,19).Credit!.Approved,"rediscount affects new lending");
        var shrink=Traverse(notes.Issue(new Change(Notes,0)),22);
        Assert(shrink.Current.Credit!.Recalled>0 && shrink.Current.Banks.Office.Outstanding<200000,"retirement");
        var carry=Traverse(open.Issue(new Change(Term,60)),24);
        var cash=Traverse(open.Issue(new Change(Term,60),new Change(Repay,100)),24);
        Assert(cash.Current.Fiscal is { PaidPrincipal:500000,Rollovers:0 } &&
            carry.Current.Fiscal is { PaidPrincipal:20000,Rollovers:480000 },"cash vs rollover");
        Assert(cash.Current.World.Debt.Principal==1500000 &&
            carry.Current.World.Debt.Series.Any(x=>x.Starts==24&&x.DueMonth==84&&x.AnnualRate==.05m),"maturity");
        var first=Traverse(open.Issue(new Change(Term,6)),25);
        var longRun=Traverse(open.Issue(new Change(Term,60)),25);
        Assert(first.Current.Banks.Bank.Bonds!=longRun.Current.Banks.Bank.Bonds &&
            first.Current.Credit!.Approved!=longRun.Current.Credit!.Approved, "duration and bank position");
        // 同一项监管在两家银行单独试算，资本充足的一家仍按实际申请放贷。
        var thin = open.Current.Banks;
        var liquid = thin with {Bank = thin.Bank with {Cash = thin.Bank.Cash + 900000}};
        var tight = new Policy(Reserve:25);
        var weak=thin.Refinance(tight,13,0,0);
        var strong=liquid.Refinance(tight,13,0,0);
        Assert(weak.Report.Approved==0 && strong.Report.Approved>0 && strong.Position.Lines.Count(x=>x.Start<13)==2,
            "actual constraint");
        Console.WriteLine("PASS 五类政策实际传导、预算退回与复议、普通科目 5% 调剂、储备与到期偿还");
    }

    private static void Recovery()
    {
        var paused=Begin().Issue(Tight).Do(new("until",48));
        Assert(paused.Month==15 && paused.Pending==Petition.None && paused.Do(new("until",1)).Month==16,
            "first severe warning, no forced answer");
        var crisis=Study.Path("tight");
        var late=Study.Path("late");
        var fixedSoon=Study.Path("repair");
        Assert(crisis.Months.First(x=>x.World.WorkRisk.Phase==EmergencyPhase.National).World.Month==15,"loss threshold");
        Assert(crisis.Current.Fiscal is { Payable:>0,Outstanding:4000000 },"debt limit");
        Assert(late.Months[48-12].World.Treasury.Payable>0 &&
            late.Current.Fiscal is { Payable:0,Outstanding:4000000 } && late.Current.World.WorkRisk.Phase==EmergencyPhase.Clear,
            "late recovery");
        Assert(fixedSoon.Current.World.Treasury.Payable==0 && fixedSoon.Current.World.Treasury.Principal<
            late.Current.World.Treasury.Principal,"timely recovery");
        foreach (var mode in Enum.GetValues<FinanceMode>())
        {
            var run=Begin(mode);
            if(mode!=FinanceMode.Manual) Reject(()=>run.Issue(new Change(Rate,450)));
            var stop=run.Do(new("tick",60));
            Assert(mode==FinanceMode.Guided ? stop.Pending!=Petition.None && stop.Month<60 : stop.Finished,
                "mode stop");
            var finish=Traverse(stop,60).Do(new("extend"));
            while(finish.Month<68)
                finish=finish.Pending==Petition.None?finish.Do(new("tick",60)):finish.Do(new("answer",0));
            Assert(finish.Pending==Petition.Story && !finish.MandatoryDone,"story");
            Reject(()=>finish.Do(new("tick",1)));
            var a=Traverse(finish.Do(new("answer",0)),72);
            var b=Traverse(finish.Do(new("answer",1)),72);
            Assert(a.Months[69-12].Fiscal!.Freight!=b.Months[69-12].Fiscal!.Freight &&
                a.Advice.Choices.Count(x=>x.Kind==Petition.Story)==1,"real political choice");
        }
        var lowered = Begin().Issue(Tight).Do(new("tick",3));
        var after = lowered.Do(new("lower",1));
        Assert(after.Pending == Petition.Credit && after.Current==lowered.Current,"warning");
        var take = after.Do(new("lower",0));
        Assert(take.Pending==Petition.None && take.Current==after.Current && take.Do(new("tick",4)).Month==19,
            "delegation");
        Reject(()=>take.Do(new("lower",2)));
        Console.WriteLine("PASS 三档权限、早晚纠偏、债限与危机退出、外层政治选择");
    }

    private static void ArchiveChecks()
    {
        var root=System.IO.Path.Combine(AppContext.BaseDirectory,"checks",Guid.NewGuid().ToString("N"));
        var desk=new Records(root);
        string Version()=>Json(desk.View()).GetProperty("version").GetString()!;
        void Send(Command cmd)=>desk.Apply(new(Version(),cmd));
        Send(new("save",1));Send(new("open",2));
        for(int i=0;i<150;i++) Send(new("draft",Changes:[new(Rate,i%2==0?200:450)]));
        var issue=new Request(Version(),new("issue"));
        desk.Apply(issue);
        try { desk.Apply(issue);throw new Exception("stale"); } catch(Superseded){count++;}
        Send(new("tick",3));
        Send(new("draft",Changes:[new(Reserve,19)]));Send(new("save",2));Send(new("lower",0));
        Send(new("tick",45));Send(new("save",3));
        var now=Json(desk.View()).GetProperty("state");
        desk=new Records(root);
        Send(new("load",1));Assert(!Json(desk.View()).GetProperty("state").GetProperty("active").GetBoolean(),"before");
        Send(new("load",2));var before=Json(desk.View()).GetProperty("state");
        Assert(before.GetProperty("mode").GetInt32()==2 && before.GetProperty("draft").GetArrayLength()==1,
            "draft recovered");
        Send(new("load",3));
        Assert(now.ToString()==Json(desk.View()).GetProperty("state").ToString(),"cross-year save");
        Reject(()=>desk.ReadBook(61,Version()));
        Console.WriteLine("PASS 150 次改稿、过期重发、首选前后手存、跨年重演和未到的月报");
    }

    private static void Accounting()
    {
        var initial=Begin().Issue(Support);
        var fast=initial.Do(new("tick",48));
        var monthly=initial;
        for(int i=0;i<48;i++)monthly=monthly.Do(new("tick",1));
        Assert(Json(Views.View(fast)).ToString()==Json(Views.View(monthly)).ToString(),"tick and continuous");
        var seed=new BondSeries("fixed","central","loran",Maturity.Short,500000,.05m,0,12,
            Split(500000,4,2,2,1,1,0));
        var roll=seed.Rollover(12,100000,300000,.04m,6);
        Assert(roll.CashPaid==100000 && roll.New?.Principal==300000 && roll.Unpaid?.Principal==100000 &&
            roll.Unpaid.AnnualRate==.05m,"remainder stays");
        var blocked=new CurrencyOffice(CurrencyRegime.Coin,80000,0);
        var purse=initial.Current.World.Treasury;
        Reject(()=>blocked.BuyNewBond(purse,100000,13));
        var permitted=blocked.Reform(CurrencyRegime.Convertible,true,13).Authorize(100000,15,true,true);
        Assert(permitted.Outstanding==0 && purse.Principal==2000000,"unissued");
        var legal=permitted.BuyNewBond(purse,100000,13);
        Assert(legal.Public.Principal-purse.Principal==100000 && legal.Public.Cash-purse.Cash==100000 &&
            legal.Public.Budget==purse.Budget && legal.Issuer.GovernmentHoldings==100000,"isolated new debt");
        Reject(()=>permitted.BuyNewBond(purse,100000,16));
        var note=seed with {Principal=120000,AnnualRate=.06m,Holdings=[120000,0,0,0,0,0]};
        Assert(note.Interest(1,1).Posted==600,"fixed interest");
        // 不只移动控件。跨六十个月保留超过一百二十八条不可合并的已签指令及其结果。
        var root=System.IO.Path.Combine(AppContext.BaseDirectory,"checks",Guid.NewGuid().ToString("N"));
        var desk=new Records(root);
        string stamp=Json(desk.View()).GetProperty("version").GetString()!;
        void Commit(Command c)=>stamp=Json(desk.Apply(new(stamp,c))).GetProperty("version").GetString()!;
        Commit(new("open",2));
        for(int i=0;i<60;i++)
        {
            if(i==48) Commit(new("extend"));
            if(i==56) Commit(new("answer",0));
            Commit(new("draft",Changes:[new(Rate,(i%2==0)?450:250)]));
            Commit(new("issue"));
            Commit(new("tick",1));
        }
        var completed=Json(desk.View()).GetProperty("state");
        var log=JsonSerializer.Deserialize<Archive>(File.ReadAllBytes(System.IO.Path.Combine(root,"account-0.json")))!;
        Assert(log.Trail.Length>180 && completed.GetProperty("month").GetInt32()==72,"many commands");
        desk=new Records(root);
        stamp=Json(desk.View()).GetProperty("version").GetString()!;
        Commit(new("load",0));
        Assert(Json(desk.View()).GetProperty("state").ToString()==completed.ToString(),"long recovery");
        Console.WriteLine("PASS 48 次逐月与连续核对、独立纸面反例、六十个月逐次签发与长档重建");
    }

    private static void Mix()
    {
        var random=new Random(102812);
        for(int seed=0;seed<20;seed++)
        {
            var run=Begin();
            while(run.Month<72)
            {
                if(run.Finished)run=run.Do(new("extend"));
                if(run.Pending!=Petition.None){run=run.Do(new("answer",seed%2));continue;}
                var budget=run.Orders.ActiveAt(run.Month+1).Year;
                var freight=random.Next(budget+1);
                Change[] changes=[
                    new(Rate,100+random.Next(15)*50),new(Term,new[]{6,24,60}[random.Next(3)]),
                    new(Budget,freight,random.Next(budget-freight+1)),new(Reserve,new[]{15,17,19,22,25,27}[random.Next(6)]),
                    new(Repay,random.Next(5)*25),new(Notes,random.Next(7)),new(Year,4+random.Next(3)*2)];
                run=run.Issue([..changes.Where(x=>Mandates.Start(x.Tool,run.Month)<=72)]);
                run=run.Do(new("tick",1));
                Assert(run.Current.Fiscal is { Free:>=0,Restricted:>=0,Closing:>=0 } &&
                    run.Current.World.Treasury.Principal==run.Current.World.Debt.Principal,"mixed histories");
            }
        }
        Console.WriteLine("PASS 20 组混合政策，每次连续 60 个月");
    }

    private static void Paths()
    {
        var normal=Study.Path("neutral");
        foreach(string name in new[]{"neutral","active","tight","repair","late","managed","guided"})
        {
            var game=Study.Path(name);
            Assert(game.Month==60 && game.Months.Length==49,"four years");
            Assert(game.Votes.Count(x=>x.Granted!=null)==4,"budget");
            var fifth=Traverse(game,72);
            Assert(fifth.MandatoryDone&&fifth.Month==72 && fifth.Months.Length==61,"five years");
            foreach(var m in fifth.Months.Skip(1))
            {
                var f=m.Fiscal!;
                var s=m.World;
                Assert(f.Closing==f.Opening + f.Revenue+f.Borrowed-f.PaidPrincipal-f.Spending,"cash");
                Assert(f.Closing==f.Free+f.Restricted && s.FreeCash==f.Free,"restricted");
                Assert(f.Outstanding==f.OriginalDebt+f.Borrowed-f.PaidPrincipal && f.Outstanding==s.Debt.Principal,
                    "principal");
                Assert(f.Outstanding<=f.Limit && f.AnnualUsed<=f.AnnualAuthority &&
                    f.UsedEnvelope<=f.VotedEnvelope && f.TransferUsed<=5,"authorization");
                Assert(s.Cities.Length==20 && s.Cities.Sum(x=>x.Real)==s.Real &&
                    s.Cities.All(x=>x.SectorPay>=0 && x.WorkingDays>=0 && x.Purse.Principal<=x.Purse.Limit),
                    "cities");
                Assert(Treasury.BankShare(s.Debt)==m.Banks.Bank.Bonds &&
                    m.Banks.Bank.OfficialLoan==m.Banks.Office.Outstanding,"bank assets");
                Assert(m.Banks.Office.Reserves>=m.Banks.Office.Outstanding*.4m &&
                    m.Banks.Office.GovernmentHoldings==0,"cover");
                foreach(var d in f.Renewal)
                    Assert(d.Due==d.Cash+d.Issued+d.Unpaid,"settlement");
            }
            if(name=="tight")Assert(game.Current.World.WorkRisk.Phase==EmergencyPhase.National,"national");
            if(name=="repair")Assert(game.Current.World.WorkRisk.Phase==EmergencyPhase.Clear,"recovery");
            if(name=="active")Assert(game.Current.World.Work>normal.Current.World.Work,"positive feedback");
        }
        Console.WriteLine("PASS 七条同开局路径、四年自由经营与正篇衔接年，逐月核对二十城、融资及银行账");
    }
}
