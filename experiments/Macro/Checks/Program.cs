using Nolan.Macro;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using System.Text.Json;
using static Nolan.Core.Winter.Economy.Settlement;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static void Throws(Action invalid)
{
    try { invalid(); } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return; }
    throw new InvalidOperationException("Expected rejection");
}
static State Point(Story story, Policy policy = Policy.Wait, FinanceMode mode = FinanceMode.Manual, int offset = 0,
    decimal severity = 1, decimal feedback = .35m, decimal verified = .8m)
{
    var sim = new Empire(new(story, policy, mode, severity, feedback, verified));
    return sim.Through(sim.Open(), sim.Plan.Start + offset);
}

foreach (var cause in Enum.GetValues<Cause>())
{
    var one = Workshop.Close(cause, Remedy.Defer);
    Assert(one.Days == 1920 && one.Shortfall == 480 && one.Pay == 1920, "First signal");
    Assert(one.Delivered == (cause == Cause.Machine ? 6000 : 4800), "Physical goods");
    foreach (var remedy in Enum.GetValues<Remedy>())
    {
        var two = Workshop.Close(cause, remedy, one);
        bool right = (int)remedy == (int)cause + 1;
        Assert((two.Shortfall == 0) == right, "Specificity");
        Assert(two.ValueAdded == two.TotalPay + two.Balance && two.NextOrder == two.TotalPay * .6m, "Wages");
        foreach (var second in Enum.GetValues<Remedy>())
        {
            var three = Workshop.Close(cause, second, two);
            Assert((three.Shortfall == 0) == (right || (int)second == (int)cause+1), "Correction");
            Assert(two.Collected + three.Collected + three.Due == one.Due, "Receivable double collection");
            Assert(three.ValueAdded == three.TotalPay + three.Balance, "Settlement");
            if (cause == Cause.Machine) Assert(three.Days == 1920 && three.Delivered == 6000, "No fake days");
        }
    }
}
Console.WriteLine("PASS workshop / 4 x 5 x 5 full histories");

var shop = WhiteElm.Compare();
Assert(shop[0].Outcome.Funded==2400 && shop[1].Outcome.Funded==2320 && shop[1].Savings==80 &&
    shop[2].Outcome.RealSales==2400 && shop[2].Outcome.Collected==2320 &&
    shop[2].Outcome.Funded==2320 && shop[2].Outcome.Next.Owed==80 && shop[3].Outcome.Funded==2400 &&
    shop[4].Outcome.SourcingRequest==80 && shop[4].Outcome.Signal(1)==1 &&
    shop[1].Outcome.Signal(1)<1 && shop[5].Outcome.Next.Owed==0 && shop[5].Outcome.Collected==2480 &&
    shop[5].Outcome.RealSales==2400 && shop[5].Outcome.Funded==2400,"Receipts and purchasing power");
var delivered = shop[0].Receipt;
var counter = new Shop("白榆",Counter.Goods);
Throws(()=>counter.Close(delivered with{CreditSales=80},1));
Throws(()=>counter.Close(delivered with{Repaid=80},1));
Throws(()=>shop[0].Outcome.Next.Close(delivered,1));
Throws(()=>counter.Close(delivered with{City="铎林"},1));
Assert(counter.Close(delivered with{PriceIndex=120, Cash=2880, Sales=2880},1).RealSales==2400,"Real sales");
Console.WriteLine("PASS white elm / 6 settlement cases, price, geography, double-post checks");
var aidCases = ReceiptTest.Compare();
foreach (var a in aidCases.Take(3))
    Assert(a.Income == 2400 && a.Sales == 2320 && a.Saved == 80 && a.Gap == 80 &&
        a.ShortHomes == 20 && a.NextOrder == 2320, "Do not budget from approval or arrival");
Assert(aidCases[1].Batch.InTransit == 80 && aidCases[2].Batch.Waiting == 80 &&
    aidCases[3].ShortHomes == 10 && aidCases[3].Gap == 40 && aidCases[3].Batch.Waiting == 40,
    "In transit and collection");
Assert(aidCases[4] is { Income:2480, Sales:2400, Saved:80, Gap:0, ShortHomes:0, NextOrder:2400 } &&
    aidCases[5] is { Income:2480, Sales:2336, Saved:144, Gap:64, ShortHomes:20, NextOrder:2336 },
    "Income dispersion");
Throws(()=>aidCases[0].Batch.Deliver(1,0));
Throws(()=>aidCases[1].Batch.Deliver(0,1));
Throws(()=>aidCases[4].Batch.Deliver(0,1));
Throws(()=>new ReliefBatch(80,50,80,0,0,0).Check());
var registers = ReceiptTest.Registers();
Assert(registers[0].Report < registers[1].Report && registers[0].Coverage == 90 &&
    registers[1].Coverage == 80 && registers[1].Unserved == 200, "Registry denominator");
Console.WriteLine("PASS relief / 6 receipt cases, eligibility, partial delivery, 2 registry denominators");
var bands = TaxTest.Bands();
Assert(bands.Where(x => x.Name == "旧法").Select(x => x.Change).SequenceEqual([-4.05m,-24.10m,-99.2m]),"Cliffs");
Assert(bands.Where(x => x.Name != "旧法").All(x => x.Change > 0 && x.TwoYearGain <= 0),"Timing");
Assert(bands[^3].TwoYearGain == 99.8m, "Bunching");
var tax = WinterMarket.TaxBook("b",true,true);
Assert(tax.October.Old == 7149500 && tax.October.B == 6203900 && tax.October.Local == 345600 &&
    tax.Closing.Old == 7191500 && tax.Closing.B == 6196300 && tax.Closing.Gap == 0 &&
    tax.Closing.Local == 395200 && tax.Closing.Postal == 600000, "Forecast vs closing");
Assert(WinterMarket.TaxBook("a",true,true).Closing.Gap == 1700000, "Unfunded target");
Assert(WinterMarket.TaxBook("b",false,true).Closing.Applied == tax.Closing.Old, "Authority");
var taxElm = TaxTest.Elm(true,true);
Assert(taxElm.After == TaxTest.Elm(false,false).After && taxElm.FixedDue == 49000 &&
    taxElm.Revenue == 926100 && taxElm.NextDue == 46305 && taxElm.Advance == taxElm.CityOwes, "Bridge");
Console.WriteLine("PASS tax / three laws, two dated statements, carry, levy and prior authorization");

var large = ActionTest.Run(false,8,1,.85m);
var small = ActionTest.Run(true,8,1,.1m);
Assert(large.LostDays > small.LostDays && large.DownstreamDays < small.DownstreamDays, "Link exposure");
foreach (bool critical in new[]{false,true})
for (int days = 1; days <= 24; days++)
for (int buffer = 0; buffer <= 8; buffer++)
for (int bypass = 0; bypass <= 10; bypass++)
{
    var a = ActionTest.Run(critical,days,buffer,bypass/10m,fund:0,promised:10000);
    Assert(Math.Abs(a.AtRisk-a.Covered-a.Diverted-a.CaughtUp-a.Remaining) < .000001m &&
        a.Remaining >= 0 && a.Aid == 0 && a.RemainingFund == 0 &&
        (bypass != 10 || a.DownstreamDays == 0), "Strike balance");
}
Console.WriteLine($"PASS strike / 4752 combinations, downstream days {large.DownstreamDays:N2} vs {small.DownstreamDays:N2}");

var q = new Empire(new(Story.Quiet, Policy.Wait, FinanceMode.Managed));
var quiet = q.Open();
decimal designated = 0, turnover = 0, baseline = 0;
var old = new EconomicRun(WinterCalibration.OpeningTrial(),FinanceMode.Managed);
var legacy = old.Open();
decimal analog = 0;
for (int month = 1; month <= 12; month++)
{
    quiet = q.Next(quiet);
    legacy = old.Next(legacy);
    analog += legacy.Cities.Sum(x => x.Earnings);
    designated += quiet.Welfare;
    turnover += quiet.Received;
    baseline += quiet.Real;
    Assert(quiet.Treasury.Cash == legacy.Treasury.Cash && quiet.Real == legacy.Real &&
           quiet.Welfare == legacy.WelfareThisMonth, "Legacy opening reconciliation");
    if (month%3 == 0) {
        Assert(designated == new decimal[]{370000, 1394000, 1660000, 1660000}[month/3-1], "Welfare tranche");
        designated = 0;
    }
}
Assert(quiet.Treasury.Cash == 900000 && turnover == 8000000 && baseline == 404000000 && analog == 523584000,
    "Opening control");
Console.WriteLine($"PASS opening / real {baseline:N0}, Winter service income proxy {analog:N0}");
var plans = (from story in Enum.GetValues<Story>() from policy in Enum.GetValues<Policy>()
             from mode in Enum.GetValues<FinanceMode>() select new Plan(story,policy,mode)).ToArray();
Parallel.ForEach(plans, new ParallelOptions {MaxDegreeOfParallelism=4}, plan =>
{
    var sim = new Empire(plan);
    var s = sim.Open();
    for (int t=1;t<=120;t++)
    {
        var before = s;
        s = sim.Next(s);
        Assert(s.Month==t && s.Cities.Length == 20 && s.Cities.Sum(c=>c.Residents)==4040000 &&
               s.Cities.Sum(c=>c.Jobs+c.Seeking)==1939200, "Population");
        Assert(s.FreeCash>=0 && s.Restricted>=0 &&
            s.Restricted - s.ReliefAdvanced == before.Restricted - (t%12==1?0:before.ReliefAdvanced)
            + s.Welfare-Period(5084000,(t-1)%12+1),"Restricted account");
        Assert(s.Treasury.Cash >= 0 && s.Treasury.Budget >= 0 && s.Treasury.Limit >= s.Treasury.Principal &&
            s.Treasury.Cash - before.Treasury.Cash == s.Received-s.Spending + s.Treasury.Principal -
            before.Treasury.Principal && s.Received == Period(1050500,(t-1)%12+1)+s.Cities.Sum(c=>c.TaxesPaid),
            "Treasury stock/flows");
        Assert(s.Real>0 && s.Nominal>0 && s.Stability is >= 0 and <= 100 && s.Optional <= Empire.Envelope &&
            s.Optional - before.Optional >= s.Cities.Sum(c=>c.Given), "Budget");
        Assert(s.Relief.Check().Claimed==s.Cities.Sum(c=>c.Given) &&
            s.Relief.Eligible==s.Cities.Sum(c=>c.Given+c.ShortOfCash), "Benefit dispatch");
        if (plan.Story == Story.Quiet) Assert(s.Gap==0 && s.Treasury.Payable==0 && s.Treasury.Principal==2000000 &&
            s.Nominal==s.Real && s.Cities.All(c=>c.TaxDue==0 && c.Purse.Payable==0 && c.Cost==100 &&
                c.Sectors.All(v=>v.Nominal==v.Value)), "Drift");
        Assert(s.Harvest.Sum(c=>c.ImportedFromCities)==s.Harvest.Sum(c=>c.ExportedToCities) &&
            s.Harvest.All(c=>c.Unused>=0 && c.Unmet>=0 && c.Local+c.ImportedFromCities+c.Buffer+c.Unmet==c.Uses)
            && s.SupplyTons <= before.FreeGrain && (t%12==10 || s.SupplyTons==0), "Grain balance");
        for (int i=0;i<s.Cities.Length;i++) {
            var town = s.Cities[i]; var prev = before.Cities[i];
            Assert(town.Real == town.Sectors.Sum(x=>x.Value) && town.Sectors.Length==16 &&
                town.Jobs == town.Sectors.Sum(x=>x.Jobs) && town.Sectors.All(x=>x.Delivered<=x.Orders &&
                x.Delivered<=x.Capacity && x.Delivered>=0 && x.Days<=x.Jobs*24+.00000001m &&
                x.Revenue-x.Inputs == x.Nominal), "Sector");
            if (plan.Mode == FinanceMode.Guided && (t == plan.Start || t == plan.Start + 2)) {
                foreach (var part in town.Sectors) {
                    var payroll = PayrollBand.From(part);
                    Assert(payroll.Sum(b=>b.Workers)==part.Jobs &&
                        payroll.Where(b=>b.DaysEach>=22).Sum(b=>b.Workers)==PayrollBand.NormalCount(part) &&
                        Math.Abs(payroll.Sum(b=>b.Workdays)-part.Days) < .00000001m &&
                        payroll.Sum(b=>b.Paid)==part.Payroll &&
                        payroll.Where(b=>b.Temporary).Sum(b=>b.Paid)==part.TemporaryPay &&
                        payroll.All(b=>b.Paid>=0 && b.Workers>0 && b.DaysEach>=0 && b.DaysEach<24.000001m),
                        "Payroll bands");
                }
            }
            Assert(town.ShortOfCash>=0 && town.Needs==town.Retail+town.Unmet &&
                town.Income+town.Given==town.Retail+town.NetSaved+town.Reserve &&
                town.Savings==prev.Savings+town.NetSaved && town.Deposits.All(x=>x>=0), "Household");
            Assert(town.Counters.Length==5 && town.Counters.Sum(x=>x.Collected)==town.Retail &&
                town.Counters.All(x=>x.Next.Month==t && x.Next.City==town.Name) &&
                town.Counters.Skip(1).All(x=>x.SourcingRequest==0), "Five counters");
            Assert(town.NewTaxes>=0 && town.Purse.Cash>=0 && town.Purse.Principal<=town.Purse.Limit &&
                town.Levy.Paid<=town.Levy.Due && town.NextOrder is >= 0 and <= 1, "Town");
            Assert(town.Purse.Cash - prev.Purse.Cash == town.NewTaxes - town.TaxesPaid -
                Period(town.Seed.FixedExpenses,(t-1)%12+1)-town.LocalInterest+town.Purse.Payable-prev.Purse.Payable+
                town.Purse.Principal-prev.Purse.Principal, "Local settlement");
        }
    }
    Assert(s.RequiredEntries == (plan.Story == Story.Required ? 1 : 0),"Mandatory");
});
Console.WriteLine($"PASS {plans.Length} branches x 120 months x 20 cities x 16 sectors / monthly balances");

var growth = Point(Story.Growth);
var dorlin = growth.At("铎林");
Assert(dorlin.RealWage < 100 && dorlin.SkilledIndex>100 && dorlin.TempDays==22.08m && dorlin.Hired>0 &&
       dorlin.OpenedPlaces>0 && growth.Real > Point(Story.Quiet).Real, "Distribution");
Assert(Point(Story.Growth, Policy.Market, offset:1).At("铎林").TempDays==24 &&
       Point(Story.Growth,Policy.Market,offset:7).At("铎林").TempDays==22.08m,"Expiry");
var elm = Point(Story.Elm);
Assert(elm.FreeGrain>0 && elm.UnservedTons>0 && elm.Harvest.Single(c=>c.Name=="白榆").Unmet == elm.UnservedTons,
       "Blocked shipment");
var grant = Point(Story.Elm,Policy.Households);
Assert(grant.Gap < elm.Gap && grant.UnservedTons==elm.UnservedTons &&
       grant.At("白榆").MissingGoods==elm.At("白榆").MissingGoods &&
       Point(Story.Elm,Policy.Supply).UnservedTons < elm.UnservedTons, "Food vs budget");
Assert(Point(Story.Elm,Policy.Households,verified:0).Optional==0, "No false receipt");
Assert(Point(Story.Grain,Policy.Supply).UnservedTons==24000 && Point(Story.Grain).UnservedTons==48000 &&
       Point(Story.Grain,Policy.Supply,offset:1).SupplyTons==0, "Grain carry");
Assert(Point(Story.Coal).At("白榆").Prices.Heating == 100 &&
    Point(Story.Mixed, Policy.Clearing).At("铎林").TempDays == Point(Story.Coal).At("铎林").TempDays, "Real vs cash");
foreach(var mode in Enum.GetValues<FinanceMode>()) {
    Assert(Point(Story.Required,mode:mode).Response==FinanceResponse.Takeover,"Required intervention");
    Assert(Point(Story.Grain,mode:mode).UnservedTons==48000 && Point(Story.Coal,mode:mode).At("铎林").TempDays==16.8m,"Safety boundary");
}
Assert(Point(Story.Panic,mode:FinanceMode.Managed).Banking==-.005m &&
       Point(Story.Upswing,mode:FinanceMode.Managed).Banking==.005m &&
       Point(Story.Panic,Policy.Clearing).Banking==-.004m, "Symmetry");
var first = Point(Story.Autumn);
var report = Witness.From(first,Point(Story.Autumn,offset:-1));
var wallet = new Visit(5,100);
Assert(report.SoldOut && wallet.Purchase(report,true,true)==wallet, "No stock");
var normal = Witness.From(Point(Story.Quiet),null);
var buy = wallet.Purchase(normal,true,true);
Assert(buy.Personal==2 && buy.Household==100 && buy.Purchase(normal,true,true)==buy &&
       wallet.Purchase(normal,false,true)==wallet && wallet.Purchase(normal,true,false)==wallet,"Joint history");
Assert(normal.Notes.Length==5 && normal.Notes[0].Evidence.Contains("没有送达") &&
    !report.Notes[4].Evidence.Contains("来访") && !report.Notes[0].Evidence.Contains("受访"), "Views");
Console.WriteLine("PASS conditional delivery, order expiry, transfer vs supply, financial boundary and private spending");

foreach(int k in new[]{3, 21, 33, 34, 36, 39, 69, 84, 117}) {
    var model = new Empire(new(Story.Autumn,Policy.Supply,FinanceMode.Managed));
    var s = model.Through(model.Open(),k);
    var a = model.Through(s,120);
    var b = model.Open();
    for(int t=0;t<120;t++) b=model.Next(b);
    Assert(JsonSerializer.Serialize(a)==JsonSerializer.Serialize(b), "In-memory restore");
    Assert(ReferenceEquals(model.Through(s,k),s), "Same month");
    Throws(()=>model.Through(s,k-1));
    Throws(()=>q.Next(s));
}
Throws(()=>new Empire(new(Story.Coal,Policy.Wait,FinanceMode.Manual,-1)));
Throws(()=>TaxTest.Elm(false,true));
Throws(()=>ActionTest.Run(true,25,0,0));
Console.WriteLine("PASS 9 snapshot/step/skip comparisons and invalid input rejection");
foreach (decimal severity in new[]{.5m,1m,1.5m})
foreach (decimal feedback in new[]{0m,.35m,.70m}) {
    var regular = Point(Story.Autumn,offset:1,severity:severity,feedback:feedback);
    var safe = Point(Story.Autumn,Policy.Supply,offset:1,severity:severity,feedback:feedback);
    Assert(safe.Real>regular.Real && safe.UnservedTons<=regular.UnservedTons,"Sensitivity");
    Console.WriteLine($"shock {severity:P0} feedback {feedback:P0} extra real {(safe.Real-regular.Real)/10000:N2} wan / smaller gap {(regular.Gap-safe.Gap)/10000:N2} wan");
}
var taxLow = Point(Story.Autumn,offset:14).At("铎林");
var taxHigh = Point(Story.Autumn,Policy.Market,offset:14).At("铎林");
var follow = Point(Story.Autumn,Policy.Market,offset:26);
var borrower = follow.At("铎林");
Assert(taxLow.RevenueYear < 5000000 && taxHigh.RevenueYear >= 5000000 &&
    borrower.Levy.Due == TaxSchedule.Old.Assess(taxHigh.RevenueYear) &&
    borrower.DrawnYtd>0 && borrower.InterestYtd>0 && borrower.Purse.Principal==borrower.Seed.Purse.Principal &&
    follow.Restricted > 1000000, "Endogenous tax band change");
Console.WriteLine($"PASS two years later / {taxHigh.RevenueYear:N2} ledger -> {borrower.Levy.Due:N2} due, draw {borrower.DrawnYtd:N2} interest {borrower.InterestYtd:N2} loran");
var drafts = Cabinet.Compare();
Assert(drafts.Length==56, "All budget allocations");
foreach (var d in drafts) {
    Assert(d.September==d.Budget.UpFront &&
        d.September+d.OctoberRelief+d.NovemberRelief+d.Unused==Empire.Envelope, "Draft ledger");
    Assert(decimal.Round(d.MayDays,2)==22.08m && decimal.Round(d.DecemberDays,2)==22.08m+.32m*d.Budget.Sales,
        "Contract duration");
    if(d.Weather==Story.Autumn) Assert(d.Shortage==48000-4000*d.Budget.Freight,"Reserve draw");
    else Assert(d.Shortage==0 && d.OctoberDays==22.08m,"No imaginary shock");
    var both = d.Awards[(int)Supplier.Both];
    var east = d.Awards[(int)Supplier.Dolin];
    var west = d.Awards[(int)Supplier.Witting];
    Assert(east.Dolin.Days > both.Dolin.Days && west.Dolin.Days < both.Dolin.Days &&
        east.Witting.Days < both.Witting.Days && west.Witting.Days > both.Witting.Days &&
        both.Dolin.Short == 0 && both.Witting.Short == 0 &&
        east.Dolin.Short == 0 && west.Witting.Short == 0 &&
        west.Dolin.Short > 0 && east.Witting.Short > 0 &&
        east.Dolin.Payroll > both.Dolin.Payroll && east.Witting.Payroll < both.Witting.Payroll &&
        d.Awards.All(x=>x.CentralExpense==both.CentralExpense && x.Dolin.MoreOrders+x.Witting.MoreOrders==0 &&
            x.Tender.Dolin+x.Tender.Witting==45000 && x.Dolin.NextDue==TaxSchedule.Old.Assess(x.Dolin.Receipts) &&
            x.Witting.NextDue==TaxSchedule.Old.Assess(x.Witting.Receipts)), "Public procurement reallocation");
    if (d.Weather == Story.Autumn && d.Budget.Sales == 6)
        foreach (var choice in d.Awards)
            Console.WriteLine($"{choice.Tender.Choice} jobs {choice.Dolin.Days:N2} vs {choice.Witting.Days:N2} receipts {choice.Dolin.Receipts:N2} due {choice.Dolin.NextDue:N2} credit {choice.Dolin.NextBorrowed:N2} free {choice.NextCentralFree:N2}");
    if(d.Budget.Sales==6 || d.Budget.Freight==6 || d.Budget.Relief==6) {
        Console.WriteLine($"{d.Weather} {d.Budget.Freight}/{d.Budget.Sales}/{d.Budget.Relief} Oct {d.OctoberDays:N2} Dec {d.DecemberDays:N2} GDP {d.RealThroughApril/10000:N2} gap {d.UnmetThroughApril/10000:N2} Feb {d.NextFebruary/10000:N2}");
    }
}
Throws(()=>Cabinet.Try(Story.Autumn,new(5,2)));
var adverse = drafts.Where(d=>d.Weather==Story.Autumn).ToArray();
var ordinary = drafts.Where(d=>d.Weather==Story.Growth).ToArray();
var bestAutumn = adverse.Min(d=>d.UnmetThroughApril);
var bestGrowth = ordinary.Min(d=>d.UnmetThroughApril);
var robust = (from bad in adverse join good in ordinary on bad.Budget equals good.Budget
    let badYearLoss = bad.UnmetThroughApril - bestAutumn
    let ordinaryLoss = good.UnmetThroughApril - bestGrowth
    orderby Math.Max(badYearLoss,ordinaryLoss)
    select new { bad.Budget, badYearLoss, ordinaryLoss }).First();
Assert(adverse.MinBy(d=>d.UnmetThroughApril)!.Budget.Freight==6 &&
    ordinary.MinBy(d=>d.UnmetThroughApril)!.Budget.Sales==6 &&
    ordinary.MinBy(d=>d.OctoberUnmet)!.Budget.Relief==6 && robust.Budget==new Appropriation(5,1),
    "Different goals or histories should give different preferences");
Console.WriteLine($"PASS objectives / worst regret {Math.Max(robust.badYearLoss, robust.ordinaryLoss)/10000:N2} wan from 5/1/0");
var simulator = new Empire(new(Story.Autumn,Policy.Wait,FinanceMode.Guided) {Draft=new(0,6)});
var june = simulator.Through(simulator.Open(),42);
var transfer = new Tender(Supplier.Dolin);
var shifted = transfer.Sign(june);
Throws(()=>transfer.Sign(shifted));
Throws(()=>transfer.Sign(simulator.Next(june)));
Throws(()=>transfer.Sign(q.Through(q.Open(),42)));
var fromJuly = simulator.Next(shifted);
var normalJuly = simulator.Next(june);
decimal delta = 0;
foreach (var name in new[]{"铎林","维廷根"}) {
    var fact = fromJuly.At(name).Sectors[6].Revenue-normalJuly.At(name).Sectors[6].Revenue;
    Assert(Math.Abs(fact-(transfer.Assigned(name)-Tender.Half))<=.02m,"Quantity conversion");
    delta += fact;
}
Assert(Math.Abs(delta)<=.03m && shifted.Treasury == june.Treasury && shifted.Cities == june.Cities &&
    simulator.Through(shifted,49).At("铎林").TempDays==22.08m, "Same history before or after contract");
Console.WriteLine("PASS 56 budget branches x 3 procurement paths");
Console.WriteLine("PASS all local macro checks");
