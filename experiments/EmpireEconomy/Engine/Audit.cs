namespace Nolan.EmpireEconomy;

// 将交易记录重放到另一份余额，核对每个账户、每一类库存和全国人口。不要用两份派生汇总互证。
internal static class Audit
{
    static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool test,string problem)
    {
        if (!test) throw new InvalidDataException("联合核账失败 · "+problem);
    }
    internal static void Shape(Book b,Book opening)
    {
        Presets.Validate(b.Policy);
        Require(b.Month is >=0 and <=240 && b.Cities is {Length:20} &&
            b.State is not null && b.Extra is not null && b.Cash is not null && b.Payments is not null &&
            b.Shipments is not null && b.Notices is not null,"账册结构或期间");
        Require(b.Cash.Count==opening.Cash.Count &&
            opening.Cash.Keys.All(k=>b.Cash.TryGetValue(k,out var x) && x>=0 && x==Book.Round(x)) &&
            b.Cash.Values.Sum()==opening.Cash.Values.Sum(),"期初以来货币总额或账户不符");
        long residents=0,labor=0;
        for(int c=0;c<20;c++)
        {
            var t=b.Cities[c];
            var origin=opening.Cities[c];
            Require(t!=null && t.Id==c && t.Name==origin.Name && t.Firms is {Length:16} &&
                t.BaseResidents==origin.BaseResidents && t.BaseRevenue==origin.BaseRevenue,"城市结构");
            Require(t.Jobless>=0 && t.Residents>=0 && t.Deposit>=0 && t.TradeDebt>=0 &&
                t.LocalDebt>=0 && t.LocalDebt<=t.LocalLimit,t.Name+" 人口、存款或地方债");
            long people=t.Jobless;
            for(int k=0;k<16;k++)
            {
                var f=t.Firms[k];
                var src=origin.Firms[k];
                Require(f!=null && f.C==c && f.K==k && f.BaseJobs==src.BaseJobs &&
                    f.Normal==src.Normal && f.Annual==src.Annual,"行业结构");
                if(f.Licensed<0 || f.Trainees<0 || f.Jobs<0 || f.Licensed+f.Trainees>f.Jobs ||
                    f.Loan<0 || f.Arrears<0 || f.Stock<0 || f.Price<=0 || f.Capacity<0 || f.Orders<0)
                    throw new InvalidDataException($"第 {b.Month} 月 {t.Name}/{k} 人员、库存、报价或负债错误。就业 {f.Jobs} 持证 {f.Licensed} 学员 {f.Trainees}");
                people+=f.Jobs;
            }
            Require(people<=t.Residents,t.Name+" 劳动力超过人口");
            residents+=t.Residents;
            labor+=people;
        }
        Require(labor==1_939_200 && residents==4_040_000,"劳动力总数或总人口");
        Require(b.State.PublicDebt>=0 && b.State.PublicDebt<=b.State.PublicLimit,"中央未偿本金");
    }

    internal static void Check(Book old,Book b)
    {
        Require(b.Month==old.Month+1 && b.Policy==old.Policy,"月序与起始参数");
        Shape(b,old);
        var cash=new Dictionary<string,decimal>(old.Cash,StringComparer.Ordinal);
        var transfers=new Dictionary<(string,string),decimal>();
        var receipts=new decimal[320];
        var boughtByBank=new decimal[320];
        var sold=new decimal[320];
        var exports=new decimal[320];
        var imports=new decimal[320];
        var used=new bool[b.Payments.Count];
        foreach(var line in b.Payments)
        {
            if(line.Amount<=0 || Book.Round(line.Amount)!=line.Amount || line.From==line.To ||
                cash.GetValueOrDefault(line.From)<line.Amount || !cash.ContainsKey(line.To))
                throw new InvalidDataException($"第 {b.Month} 月支付错误 {line}");
            cash[line.From]-=line.Amount;
            cash[line.To]+=line.Amount;
            var pair=(line.From,line.To);
            transfers[pair]=transfers.GetValueOrDefault(pair)+line.Amount;
        }
        decimal Paid(string a,string receiver)=>transfers.GetValueOrDefault((a,receiver));
        foreach(var pair in cash)
            if(pair.Value!=b.Balance(pair.Key)) throw new InvalidDataException($"账户 {pair.Key} 缺付款凭据。");
        foreach(var s in b.Shipments)
        {
            int id=s.PaymentNumber-1;
            Require(id>=0 && id<used.Length && !used[id] && s.From is >=0 and <20 && s.To is >=0 and <20 &&
                s.Industry is >=0 and <16 && s.Units>0,"货单缺付款或重复认领");
            var line=b.Payments[id];
            Require(line.To==Acct.Firm(s.From,s.Industry) && line.Amount==s.Paid && line.Reason==s.Reason,
                "收款人、金额或用途不符");
            used[id]=true;
            int index=s.From*16+s.Industry;
            receipts[index]+=s.Paid;
            if(line.From==Acct.Bank) boughtByBank[index]+=s.Paid;
            sold[index]+=s.Units;
            if(s.From!=s.To)
            {
                Require(!b.Active || b.Policy.Freight!=0 || (s.From!=b.Policy.Target && s.To!=b.Policy.Target),
                    "断运期禁运方向出现交货");
                exports[index]+=s.Paid;
                imports[s.To*16+s.Industry]+=s.Paid;
            }
        }
        foreach(var item in b.Foreign)
        {
            int id=item.PaymentNumber-1;
            Require(id>=0 && id<used.Length && !used[id] && b.Payments[id].To==Acct.Outside &&
                b.Payments[id].Amount==item.Paid && item.Units>0,"外购物料与付款");
            used[id]=true;
        }
        Require(b.Payments.Where(p=>p.To==Acct.Outside).Sum(p=>p.Amount)==b.Foreign.Sum(item=>item.Paid),
            "境外收款与进口交货不符");
        var n=b.State;
        Require(n.PublicDebt==old.State.PublicDebt+n.Borrowed-n.Principal &&
            Paid(Acct.Bank,Acct.Central)==n.Borrowed && Paid(Acct.Central,Acct.Bank)==n.Principal+n.Interest,
            "中央银行往来与国债");
        decimal loan=0,principal=0,interest=0,deposit=0;
        foreach(var t in b.Cities)
        {
            var prev=old.Cities[t.Id];
            string home=Acct.Home(t.Id),local=Acct.Local(t.Id);
            Require(t.Revenue>=0 && t.LocalDebt==prev.LocalDebt+t.LocalBorrowed-t.LocalPrincipal &&
                Paid(Acct.Bank,local)==t.LocalBorrowed && Paid(local,Acct.Bank)==t.LocalPrincipal+t.LocalInterest,
                t.Name+" 地方债与结算");
            Require(Paid(home,Acct.Bank)==t.Saved && Paid(Acct.Bank,home)==t.Withdrawn+t.DepositInterest &&
                t.Deposit==prev.Deposit+t.Saved-t.Withdrawn,t.Name+" 存取及实际付息");
            Require(t.TradeDebt==prev.TradeDebt+t.CreditSales-t.Repayment && t.Need==t.Consumption+t.StockGap+t.MoneyGap &&
                t.Consumption==t.CashSpent+t.CreditSales && Paid(Acct.Union(t.Id),home)==t.Mutual &&
                Paid(home,Acct.Shop(t.Id))==t.Repayment,t.Name+" 购买、缺口、互助与偿旧");
            Require(t.Imports==t.Firms.Sum(x=>x.Import) && t.Exports==t.Firms.Sum(x=>x.Export),t.Name+" 调入与调出");
            deposit+=t.Saved-t.Withdrawn;
            foreach(var f in t.Firms)
            {
                int index=t.Id*16+f.K;
                var prior=prev.Firms[f.K];
                if(f.Stock!=prior.Stock+f.Output-f.Waste-sold[index] || f.Sold!=sold[index] ||
                    f.Sales!=receipts[index] || f.Export!=exports[index] || f.Import!=imports[index])
                    throw new InvalidDataException($"第 {b.Month} 月 {t.Name}/{f.K} 存货或收款不符。");
                if(f.Wages!=Paid(f.Account,home) || f.Arrears!=prior.Arrears+f.Payroll-f.Wages || f.OldWages>prior.Arrears)
                    throw new InvalidDataException($"第 {b.Month} 月 {t.Name}/{f.K} 工资应付 {f.Payroll} 实付 {f.Wages} 原欠 {prior.Arrears} 结欠 {f.Arrears}。");
                if(f.Loan!=prior.Loan+f.Borrowed-f.Principal-b.Get($"Bank.writeoff.{t.Id}.{f.K}") ||
                    Paid(Acct.Bank,f.Account)!=f.Borrowed+boughtByBank[index] || Paid(f.Account,Acct.Bank)!=f.Principal+f.Interest)
                    throw new InvalidDataException($"第 {b.Month} 月 {t.Name}/{f.K} 借款实放或还款不符。");
                loan+=f.Borrowed; principal+=f.Principal; interest+=f.Interest;
            }
        }
        Require(loan==n.LoanFlow && principal==n.BankPrincipal && interest==n.BankInterest && deposit==n.DepositFlow,
            "合并银行与逐户贷款、存款本金变动不符");
        decimal earnedInterest=interest+n.Interest+b.Cities.Sum(c=>c.LocalInterest);
        decimal expenses=n.BankOperations+b.Cities.Sum(c=>c.DepositInterest);
        decimal netFlows=principal+n.Principal+b.Cities.Sum(c=>c.LocalPrincipal)+deposit-
            loan-n.Borrowed-b.Cities.Sum(c=>c.LocalBorrowed);
        Require(n.BankOperations==b.Shipments.Where(x=>b.Payments[x.PaymentNumber-1].From==Acct.Bank).Sum(x=>x.Paid)
            && old.Balance(Acct.Bank)+earnedInterest+netFlows-expenses==b.Balance(Acct.Bank),
            "银行存取、购入服务、实际本息与经营支出不平");
        Require(b.Balance(Acct.Bank)+n.PublicDebt+b.Cities.Sum(x=>x.LocalDebt+x.Firms.Sum(f=>f.Loan))-
            n.BankLoss-b.Cities.Sum(x=>x.Deposit)-b.Get("Bank.interestOwed")==b.Get("Bank.capital"),
            "月末银行净资产");
        Require(n.Revenue==n.ExternalRevenue+b.Cities.Sum(t=>t.Remitted),"上缴与中央入库");
        Require(b.Cities.Sum(x=>x.MovedIn)==b.Cities.Sum(x=>x.MovedOut),"迁居人数未配平");
    }
}
