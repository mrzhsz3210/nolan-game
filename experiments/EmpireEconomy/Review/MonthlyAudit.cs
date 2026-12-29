using Nolan.Core.Winter.Economy;
using Nolan.EmpireEconomy;

namespace Nolan.EmpireReview;

/// <summary>仅使用交接前后两份账。逐笔复算余额，不依赖引擎的断言和汇总函数。</summary>
internal sealed class MonthlyAudit
{
    private readonly decimal total;
    private readonly int population;
    private readonly int labor;
    private readonly string name;
    public long Payments { get; private set; }
    public long Routes { get; private set; }

    public MonthlyAudit(Book start, string id)
    {
        name = id;
        total = start.Cash.Values.Sum();
        population = start.Cities.Sum(c => c.Residents);
        labor = start.Cities.Sum(c => c.Jobless + c.Firms.Sum(f => f.Jobs));
        if (start.Month != 0 || population != 4040000 || start.Cities.Length != 20 || labor <= 0)
            throw new InvalidDataException($"{name} 期初人口或日期不符。");
        foreach (var c in start.Cities)
        {
            var seed = WinterCalibration.Cities[c.Id];
            if (c.Name != seed.Name || c.Residents != seed.Population || c.Firms.Length != 16)
                throw new InvalidDataException($"{name} {c.Name} 未与二十城初值对应。");
            if ((c.Id is not (1 or 2)) && c.Firms[7].Normal != 0)
                throw new InvalidDataException($"{c.Name} 不应在开局制造法术器材。");
        }
    }

    public void Check(Book prior, Book b, int month)
    {
        void Test(bool ok, string what, int city=-1, int industry=-1)
        {
            if (ok) return;
            string location = city < 0 ? "全国" : b.Cities[city].Name;
            throw new InvalidDataException($"{name} 第 {month} 月 {location} 行业 {industry+1:00}，{what}。");
        }
        Test(prior.Month+1==month && b.Month==month && b.Year==1028+(month-1)/12 &&
             b.Calendar==1+(month-1)%12, "月序错误");
        Test(b.Cities.Length==20 && b.Cities.Sum(c=>c.Residents)==population,"全国人口未守恒");
        Test(b.Cities.Sum(c=>c.Jobless+c.Firms.Sum(f=>f.Jobs))==labor, "劳动力总数改变");
        Test(b.Cities.Sum(c=>c.MovedIn-c.MovedOut)==0, "迁出与迁入不符");
        var cash = new Dictionary<string,decimal>(prior.Cash);
        foreach (var tx in b.Payments)
        {
            Test(tx.Amount>0 && decimal.Round(tx.Amount,2)==tx.Amount && tx.From!=tx.To &&
                !string.IsNullOrWhiteSpace(tx.Reason), "付款缺少有效金额、对象或用途");
            var rest = cash.GetValueOrDefault(tx.From)-tx.Amount;
            if(rest<0)throw new InvalidDataException($"{name} {month} 月 {tx.From} 付款后透支 {rest}，{tx.Reason}");
            cash[tx.From]=rest;
            cash[tx.To]=cash.GetValueOrDefault(tx.To)+tx.Amount;
        }
        Payments+=b.Payments.Count;
        foreach (var (key,amount) in cash)
            if (amount!=b.Balance(key)) throw new InvalidDataException($"{name} {month} 月，{key} 应为 {amount}，实际 {b.Balance(key)}");
        Test(b.Cash.Values.Sum()==total && b.Cash.Values.All(x=>x>=0),"含外部往来的各账户总现金未守恒");
        var state=b.State;
        Test(state.PublicDebt==prior.State.PublicDebt+state.Borrowed-state.Principal && state.PublicDebt>=0,"中央债本金不符");
        Test(b.Cities.Sum(c=>c.Saved-c.Withdrawn)==state.DepositFlow &&
             b.Cities.Sum(c=>c.Deposit)-prior.Cities.Sum(c=>c.Deposit)==state.DepositFlow,"存取款结转不符");
        Test(b.Cities.Sum(c=>c.Remitted)+state.ExternalRevenue==state.Revenue,"上缴与中央实收不符");
        var restricted=b.Get("Fiscal.C.Restricted");
        Test(restricted>=0 && restricted<=b.Balance(Acct.Central),"受限民生款超出国库现金");
        Test(state.AidPaid==b.Cities.Sum(c=>c.AidPaid) && state.AidPaid>=0,"救济实领的合计与各地不符");
        decimal interest=0,principal=0,loans=0;
        foreach (var c in b.Cities)
        {
            int i=c.Id;
            var prev=prior.Cities[i];
            Test(c.Name==prev.Name && c.Firms.Length==16 && c.Residents==prev.Residents+c.MovedIn-c.MovedOut &&
                c.Residents>=c.Jobless+c.Firms.Sum(f=>f.Jobs) && c.Jobless>=0,"人口迁居、岗位与居民不符",i);
            Test(c.Deposit>=0 && c.TradeDebt>=0 && c.MoneyGap>=0 && c.StockGap>=0,"存款、欠款或缺口为负",i);
            decimal basic=b.Get($"Homes.{i}.basic"), improved=b.Get($"Homes.{i}.improved");
            Test(c.Need==basic+improved && c.Consumption>=improved &&
                basic==c.Consumption-improved+c.MoneyGap+c.StockGap,"家庭基本需要与成交和缺口不符",i);
            decimal lost=b.Get($"Engine.strikeDays.{i}"), award=b.Get($"Homes.{i}.strikePaid");
            Test(lost>=0 && award>=0 && award<=Book.Round(Book.Round(lost*c.Firms[6].BaseWage/24)*.25m)
                && (b.Target(i) && b.Policy.Strike>0 || lost==0), "停工互助超出实际影响",i);
            Test(c.Consumption==c.CashSpent+c.CreditSales, "赊购与现购之和不等于消费",i);
            Test(c.LocalDebt==prev.LocalDebt+c.LocalBorrowed-c.LocalPrincipal && c.LocalDebt>=0,"地方债本金不符",i);
            foreach (var f in c.Firms)
            {
                int k=f.K;
                var last=prev.Firms[k];
                Test(f.C==i && f.Stock>=0 && f.Jobs>=0 && f.Price>0 && f.Sold>=0 && f.Output>=0,"行业状态无效",i,k);
                Test(f.Stock==last.Stock+f.Output-f.Sold-f.Waste,"库存、合格产出、售出与报损不符",i,k);
                Test(f.Licensed>=0 && f.Licensed+f.Trainees<=f.Jobs && f.Trainees>=0 && f.MagicDays>=0 &&
                    f.Fatigue is >=0 and <=1 && f.Equipment>=0 && f.MagicDays<=f.JobDays,"持证、受训、设备或施术量无效",i,k);
                Test(f.Arrears==last.Arrears+f.Payroll-f.Wages && f.Arrears>=0, "企业欠薪与应付、实发不符",i,k);
                Test(f.Loan==last.Loan+f.Borrowed-f.Principal-b.Get($"Bank.writeoff.{i}.{k}") &&
                    f.Loan>=0, "企业贷款与偿本不符",i,k);
                if(f.MagicDays>0)
                {
                    var crew=ArcanaModule.Read(b,f);
                    Test(crew.WorkerFocus>=0 && crew.WorkerMana>=0 && crew.WorkerFocus<=crew.NextFocus &&
                        crew.NextFocus<=1 && crew.WorkerMana<=crew.NextMana && crew.NextMana<=1,"施术余力与恢复不符",i,k);
                    Test(crew.Element is "自然" or "水" or "水相" or "火" or "常规凋亡","民用法术种类不符",i,k);
                }
                interest+=f.Interest;
                principal+=f.Principal;
                loans+=f.Borrowed;
            }
        }
        Test(interest==state.BankInterest && principal==state.BankPrincipal && loans==state.LoanFlow,
            "银行企业端与逐行利息、还本、实放不符");
        decimal assets=b.Balance(Acct.Bank)+state.PublicDebt+b.Cities.Sum(c=>c.LocalDebt+c.Firms.Sum(f=>f.Loan));
        decimal liabilities=b.Cities.Sum(c=>c.Deposit+b.Get($"Bank.saverDue.{c.Id}"));
        Test(assets-state.BankLoss-liabilities==b.Get("Bank.capital"),"银行净资产与逐笔贷款、城市存款不符");
        Span<decimal> outgoing=stackalloc decimal[20], incoming=stackalloc decimal[20];
        outgoing.Clear();
        incoming.Clear();
        foreach(var s in b.Shipments)
        {
            Test(s.Units>=0 && s.Paid>=0,"货物数量或收款为负");
            if(s.From==s.To) continue;
            outgoing[s.From]+=s.Paid;
            incoming[s.To]+=s.Paid;
            Routes++;
        }
        foreach(var c in b.Cities)
            Test(outgoing[c.Id]==c.Exports && incoming[c.Id]==c.Imports,"跨城进出不等于逐单成交",c.Id);
    }
}
