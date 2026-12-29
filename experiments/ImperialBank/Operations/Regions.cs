using System.Collections.Immutable;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace BankOperations;

/// <summary>按原模型的旧赋税法与实际交付核定。各地只能为自己融资，旧欠按原年度先偿。</summary>
internal static class Regions
{
    public static (City City,decimal Earmark) Close(City city,int month)
    {
        var current = city.Levy;
        var prior = city.Past;
        if (month == 1)
        {
            if (current.Outstanding > 0) prior = prior.Add(current);
            current = new(city.RevenueYear, TaxSchedule.Old.Assess(city.RevenueYear));
        }
        var seed = city.Seed;
        var sources = Receipts.Assess(seed.Population.District);
        var total = Post((sources.Land + sources.Property)*month/12) + Post(sources.Commerce*city.CommerceYtd/12);
        var income = total - (month == 1 ? 0 : city.RevenueYear);
        var account = city.Purse;
        var extra = account.Principal - seed.Purse.Principal;
        var exact = city.LoanResidue + extra * .05m / 12;
        var charge = Post(exact);
        var cumulative = (month == 1 ? 0 : city.InterestYtd) + charge;
        // 各城另有不超过常年开支 1% 的短借利息授权。无授权的新增支出不得进入本地账。
        var headroom = Math.Max(0,Post(seed.FixedExpenses * .01m) - (cumulative - charge));
        var allowed = Math.Min(headroom, charge);
        if (allowed < charge) throw new InvalidOperationException("本地短借利息超出样本授权。");
        account = (account with { Cash=account.Cash+income,
            Budget=(month == 1 ? seed.FixedExpenses : account.Budget) + allowed }).PayArrears();
        var routine = Period(seed.FixedExpenses,month);
        // 遇到实收不足，经市议会授权缓办本月尚未承诺的扩建。已经欠下的工资或税款原额保留。
        var provision = Post(current.Due/12);
        var pause = Math.Min(Post(routine*.16m), Math.Max(0,routine + allowed + provision - account.Cash-account.Credit));
        account = account.Due(routine - pause + allowed);

        decimal paid = 0, designated = 0;
        Levy Collect(Levy old, decimal due)
        {
            var available = due - account.Quote(due).Shortfall;
            // 本地上缴另有法定权限，不能挪用或重复扣减地方普通科目。
            if (!(account with { Budget = available }).TryStart(available,out var next))
                throw new InvalidOperationException("上缴收付不符。");
            account = next with { Budget = account.Budget };
            var result = old.Pay(available);
            paid += available;
            designated += result.Designated - old.Designated;
            return result;
        }
        var overdue = prior.Select(x=>Collect(x,x.Outstanding)).Where(x=>x.Outstanding>0).ToImmutableArray();
        var assessed = Post(current.Due * ((month + 1) / 3) / 4);
        current = Collect(current,Math.Max(0,assessed-current.Paid));
        var drawn = account.Principal - city.Purse.Principal;
        var repaid = Math.Min(extra,account.Cash);
        account = account with { Cash = account.Cash - repaid, Principal = account.Principal-repaid,
            Credit = Math.Min(seed.Purse.Credit, account.Credit + repaid) };
        var grade = CreditReview.Assess(account.Cash+account.Credit,
            Post((current.Due+account.Principal*.05m)/4), false, account.Payable>0);
        return (city with
        {
            Purse=account, Levy=current, Past=overdue, RevenueYear=total, NewTaxes=income, TaxesPaid=paid,
            TaxDue=assessed-current.Paid+overdue.Sum(x=>x.Outstanding), LocalInterest=charge,
            DrawnYtd=(month==1?0:city.DrawnYtd)+drawn, InterestYtd=cumulative,
            LoanResidue=account.Principal>seed.Purse.Principal?exact-charge:0,
            Credit=city.Credit.Update(grade,month%3==0)
        },designated);
    }
}

internal sealed record EconomyMonth(State World, Lending Banks, TreasuryState Treasury, CreditReport? Credit,
    FiscalReceipt? Fiscal, Policy Active, decimal LostDays, decimal Crop, decimal Route,
    ImmutableArray<Signed> Effective)
{
    private static readonly EconomyTrial Basis = WinterCalibration.OpeningTrial();
    public static readonly Lazy<ImmutableArray<State>> History = new(() =>
    {
        var model = new Empire(new(Story.Quiet,Nolan.Macro.Policy.Wait,FinanceMode.Managed));
        var now = model.Open();
        var months = ImmutableArray.CreateBuilder<State>(12);
        for(int i=0;i<12;i++){ now=model.Next(now); months.Add(now); }
        return months.MoveToImmutable();
    });

    public static EconomyMonth Open()
    {
        var m = History.Value[^1];
        return new(m,Lending.Open(BankOperations.Treasury.BankShare(m.Debt)),new(),null,null,new(),0,0,0,[]);
    }

    public EconomyMonth Next(Policy policy,FinanceParticipation participation,ImmutableArray<Signed> changes)
    {
        int t=World.Month+1, month=(t-1)%12+1, year=(t-1)/12-1;
        var plan = World.Trial with { Mode=participation.Mode!.Value };
        var (portfolio,credit)=Banks.Refinance(policy,t,LostDays,World.Cities.Sum(x=>x.ShortOfCash));
        var shift = changes.FirstOrDefault(x=>x.Request.Tool==Instrument.Transfer)?.Request.Value ?? 0;
        var funds = new Treasury(World,Treasury,policy,portfolio,shift);
        var freight = Math.Min(1m,funds.Freight / (8 * Policy.Unit));
        // 试验年景只给粮食收成和煤运条件，不预制银行事件。上年陈粮有限且只在十月动用。
        decimal[] yields = [.02m,.095m,.035m,.115m,.045m];
        decimal crop = month==10 ? yields[year] : 0;
        var seasonal = month is 1 or 2 or 12 ? .15m : month is 9 or 10 or 11 ? .115m : .06m;
        var delay = Delivery.Loss(seasonal,freight*.80m);
        var supply = new Pulse(t,false,crop,delay,0,0,null,freight,0);
        var grain = Grain.Close(World,plan,supply,Basis);
        var shortage = grain.Sum(x=>x.Unmet);
        var sectors = World.Cities.Select((c,i) =>
        {
            // 银行提供的普通周转信贷决定可负担开工量，不能直接指定产出、工日或成交价格。
            var industry = c.Seed.Population.Industries.Skip(3).Take(6).Sum(x=>x.Total);
            var exposure = Math.Clamp(.74m + industry / (decimal)c.Jobs,.75m,1);
            var shock = new EconomicImpact(0,(credit.Fill-1)*100*exposure,0);
            var effect = new FinanceSafeguards(.25m,.5m).Combine(participation,[shock]);
            return Market.Produce(c,World,supply with { CreditShock=effect.OutputPercent/100 },grain[i]);
        }).ToArray();
        var households = sectors.Select(x=>new Households(x)).ToArray();
        var needs = households.Select(x=>x.Eligible).ToArray();
        var paid = funds.PayAid(needs.Sum());
        var aid = new ReliefBatch(needs.Sum(),Post(needs.Sum()*.8m),paid,paid,0,0).Deliver(paid,paid);
        var shares = Split(paid,needs);
        decimal transferred=0, designated=0;
        for(int i=0;i<sectors.Length;i++)
        {
            var close = Regions.Close(households[i].Close(plan,shares[i]),month);
            sectors[i]=close.City;
            transferred+=close.City.TaxesPaid;
            designated+=close.Earmark;
        }
        var central = funds.Close(transferred,designated);
        var ledger = central.Record;
        var bank = portfolio.SettleBonds(BankOperations.Treasury.BankShare(central.Debt));
        var loss = sectors.Sum(s=>s.LocalLoss*s.Jobs)/sectors.Sum(s=>s.Jobs);
        var worst = sectors.Max(s=>s.LocalLoss);
        var observation = new RiskObservation(worst,loss,loss>.045m,ledger.Payable>0,
            SovereignDefault:ledger.Overdue>0,GoalMet:loss<.12m && ledger.Overdue==0);
        var fresh = World with
        {
            Trial=plan, Month=t, Cities=[..sectors], Treasury=central.Purse, Debt=central.Debt,
            Received=ledger.Revenue, Welfare=designated, Spending=ledger.Spending, Interest=ledger.Interest,
            AnnualInterest=(month==1?0:World.AnnualInterest)+ledger.Interest, InterestCarry=0,
            Restricted=ledger.Restricted, ReliefAdvanced=central.ReliefAdvance,
            Optional=ledger.UsedEnvelope, Prepared=ledger.Freight, Relief=aid, Harvest=grain,
            SupplyTons=month==10?grain.Sum(x=>x.Buffer):0, FreeGrain=grain.Sum(x=>x.Unused), UnservedTons=shortage,
            Banking=credit.Fill-1, Response=null, WorkRisk=World.WorkRisk.Review(observation),
            FoodRisk=World.FoodRisk.Review(new(grain.Max(x=>x.Share),shortage/Basis.FoodUses))
        };
        return new(fresh,bank,central.Memo,credit,ledger,policy,loss,crop,delay,changes);
    }
}
