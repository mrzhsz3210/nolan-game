namespace Nolan.EmpireEconomy;

/// <summary>完全按公共账户转账的小型复算，不依赖其他模块和界面。</summary>
public sealed partial class BankModule
{
    public void Check()
    {
        CheckCollections();
        CheckCashAndCredit();
        CheckGovernment();
        CheckBoundaries();
        CheckPricing();
        CheckTieRounding();
        CheckLongRun();
    }

    private static void Expect(bool ok,string what)
    {
        if(!ok)throw new InvalidOperationException("银行独立核对 · "+what);
    }

    private static Book Example(decimal bank=1_000m,decimal firm=200m,decimal debt=0,
        decimal saving=100m,decimal family=200m,int towns=1,int sectors=1)
    {
        var b=new Book {Cities=new Town[towns],State=new Nation {PublicDebt=100,PublicLimit=200}};
        b.Cash[Acct.Bank]=bank;
        b.Cash[Acct.Central]=100;
        for(int c=0;c<towns;c++)
        {
            var city=b.Cities[c]=new Town { Id=c, Deposit=saving, Firms=new Firm[sectors],
                LocalDebt=90,LocalLimit=100 };
            b.Cash[Acct.Home(c)]=family;
            b.Cash[Acct.Local(c)]=10;
            for(int k=0;k<sectors;k++)
            {
                var f=city.Firms[k]=new Firm { C=c,K=k,Normal=1000,Loan=debt,Jobs=1,BaseWage=10 };
                b.Cash[f.Account]=firm;
            }
        }
        return b;
    }

    // 正式流水由核心清月字段。这里只在离线核对的示例里执行同样的职责。
    private static void NextExample(Book b)
    {
        b.Month++;
        b.Payments.Clear();
        var s=b.State;
        b.State=new Nation { PublicDebt=s.PublicDebt,PublicLimit=s.PublicLimit,BankLoss=s.BankLoss,BankRisk=s.BankRisk };
        foreach(var t in b.Cities)
        {
            t.Withdrawn=t.Saved=t.DepositInterest=t.LocalInterest=t.LocalPrincipal=t.LocalBorrowed=0;
            t.SaveOffer=t.LocalBorrowNeed=0;
            foreach(var f in t.Firms) f.Principal=f.Interest=f.CreditNeed=f.Borrowed=0;
        }
    }

    private void Settle(Book b)
    {
        Step(b,Phase.BankOpen);
        Step(b,Phase.BankClose);
    }

    private void CheckCollections()
    {
        var b=Example(firm:.2m,debt:120);
        Step(b,Phase.Init);
        NextExample(b);
        var f=b.Cities[0].Firms[0];
        f.CreditNeed=100;
        Settle(b);
        Expect(f.Interest==.20m && f.Principal==0 && f.Loan==120 && f.Borrowed==0,"实收与欠息");
        Expect(b.Get("Bank.couponDue.0.0")==.40m && b.State.BankLoss==10 && b.State.Defaults==40,
            "第一批逾期，不把欠息滚入本金");
        NextExample(b);
        Settle(b);
        Expect(b.State.Defaults==40 && b.Get("Bank.overdue")==80 && b.State.BankLoss==40,"不重复记逾期");
        NextExample(b);
        b.Pay(Acct.Home(0),f.Account,130,"例中居民实际购货");
        Settle(b);
        Expect(f.Loan==0 && f.Principal==120 && f.Interest==1 && b.State.Defaults==0 &&
            b.Get("Bank.release")==40 && b.State.BankLoss==0,"实际收款后冲还与解除损失准备");
    }

    private void CheckCashAndCredit()
    {
        var b=Example(bank:19,firm:0,family:10);
        Step(b,Phase.Init);
        NextExample(b);
        var town=b.Cities[0];
        var f=town.Firms[0];
        f.CreditNeed=100;
        Step(b,Phase.BankOpen);
        Expect(b.Get("Bank.limit.0.0")==90 && f.Borrowed==3.92m &&
            b.Balance(Acct.Bank)==15 && b.Balance(f.Account)==3.92m,"可提额度与可清算现金");
        town.SaveOffer=100;
        Step(b,Phase.BankClose);
        Expect(town.Saved==10.08m && town.Deposit==110.08m && b.State.DepositFlow==10.08m,"存款以实付为准");
        var count=b.Payments.Count;
        Settle(b);
        Expect(b.Payments.Count==count && town.Deposit==110.08m,"重复开账与关账");
        var stress=Example(bank:2.01m,firm:0,family:0,towns:2);
        stress.Policy=new() { Start=1,Panic=1 };
        Step(stress,Phase.Init);
        NextExample(stress);
        Settle(stress);
        Expect(stress.Cities[0].Withdrawn==.93m && stress.Cities[1].Withdrawn==.92m &&
            stress.State.DepositFlow==-1.85m && stress.Get("Bank.waiting")>0 &&
            stress.Get("Bank.interestOwed")==0 && stress.Cities[0].DepositInterest==.08m &&
            stress.State.BankRisk>0,"两笔存息和同时提款，按赫勒分配");
        var late=Example(bank:.01m,family:0);
        Step(late,Phase.Init);
        NextExample(late);
        Settle(late);
        Expect(late.Cities[0].Withdrawn==0 && late.Cities[0].Deposit==100 &&
            late.Cities[0].DepositInterest==.01m && late.Get("Bank.interestOwed")==.07m,
            "欠息不改变存款本金");
        NextExample(late);
        late.State.Interest=late.Pay(Acct.Central,Acct.Bank,6,"样本国债实付利息");
        Settle(late);
        Expect(late.Get("Bank.interestOwed")==0 && late.Cities[0].DepositInterest==.16m &&
            late.Cities[0].Withdrawn==3.5m,"旧息和本期应息支付一次，原提款申请保持");
    }

    private void CheckTieRounding()
    {
        Expect(Book.Round(.005m)==0 && Book.Round(.015m)==.02m && Book.Round(-.015m)==-.02m &&
            Book.Round(-.005m)==0 && decimal.GetBits(Book.Round(-.005m))[3]>=0,"半赫勒取偶且零值无负号");
        var b=Example(saving:6,towns:2);
        var low=b.Cities[0];
        var high=b.Cities[1];
        high.Deposit=18;
        var first=low.Firms[0];
        var second=high.Firms[0];
        Step(b,Phase.Init);
        NextExample(b);
        first.CreditNeed=1.12m;
        second.CreditNeed=3.34m;
        Settle(b);
        Expect(first.Borrowed==1 && second.Borrowed==3 && low.DepositInterest==0 && high.DepositInterest==.02m &&
            b.Get("Bank.saverFraction.0")==.005m && b.Get("Bank.saverFraction.1")==-.005m,"0.005 与 0.015 存息留正负余量");
        NextExample(b);
        Settle(b);
        Expect(low.DepositInterest==.01m && high.DepositInterest==.01m &&
            first.Interest==0 && second.Interest==.02m,"存息余量转下月，贷款首月半赫勒分别取偶");
        NextExample(b);
        Settle(b);
        Expect(first.Interest==.01m && second.Interest==.01m && low.DepositInterest==.01m &&
            high.DepositInterest==.01m,"贷款次月补余量，存款累计 0.015 和 0.045 分别入账 0.02 和 0.04");
        NextExample(b);
        b.Policy=new Policy { Start=4,RateBps=-200 };
        Settle(b);
        Expect(first.Principal==1 && second.Principal==3 && first.Interest==.01m && second.Interest==.01m &&
            b.Get(Tranche(first,1)+".fraction")==0 && b.Get(Tranche(second,1)+".fraction")==0 &&
            b.Get(Tranche(first,1)+".posted")==0 && b.Get(Tranche(second,1)+".posted")==0,
            "不同批次累计应息独立取偶，三月到期不遗留正负半赫勒");
        Expect(low.DepositInterest==0 && high.DepositInterest==0,"零利率下旧余量不收不退");

        var reset=Example(saving:6,family:0);
        var t=reset.Cities[0];
        t.Firms[0].BaseWage=30;
        Step(reset,Phase.Init);
        NextExample(reset);
        t.SaveOffer=6;
        Settle(reset);
        Expect(t.Withdrawn==6 && t.Saved==6 && t.Deposit==6 && reset.Get("Bank.saverFraction.0")==0,
            "原存款已全部提走，当月再存不能继承原存款的半赫勒");
        NextExample(reset);
        Settle(reset);
        Expect(t.DepositInterest==0 && t.Deposit==0 && reset.Get("Bank.saverFraction.0")==0,
            "新存款独立计息，取尽后清余量");
    }

    private void CheckBoundaries()
    {
        var b=Example(bank:33.09m,firm:0,sectors:2);
        var city=b.Cities[0];
        var pair=city.Firms;
        Step(b,Phase.Init);
        NextExample(b);
        b.State.BorrowNeed=5;
        city.LocalBorrowNeed=3;
        pair[0].CreditNeed=pair[1].CreditNeed=100;
        Settle(b);
        Expect(b.Get("Bank.available")==18.01m && b.Get("Bank.approved")==180 && b.Get("Bank.publicDraw")==8 &&
            pair[0].Borrowed==5.01m && pair[1].Borrowed==5m && b.Get("Bank.cash")==15 &&
            b.State.Defaults==0,"同一笔钱先付两级政府，企业同分余额，最后一赫勒按序");

        var limited=Example(bank:101.08m,firm:0);
        limited.State.PublicDebt=limited.Cities[0].LocalDebt=0;
        Step(limited,Phase.Init);
        NextExample(limited);
        limited.Cities[0].Firms[0].CreditNeed=100;
        Settle(limited);
        Expect(limited.Get("Bank.capital")==1 && limited.Get("Bank.cash")==88.50m &&
            limited.State.LoanFlow==12.50m && limited.Get("Bank.approved")==90,
            "留足准备金仍须满足资本底线");

        var wages=Example(firm:70.40m,debt:120);
        var employer=wages.Cities[0].Firms[0];
        employer.Arrears=30;
        Step(wages,Phase.Init);
        NextExample(wages);
        employer.CreditNeed=100;
        Settle(wages);
        Expect(wages.Balance(employer.Account)==30 && employer.Interest==.60m &&
            employer.Principal==39.8m && employer.Loan==80.2m && employer.Borrowed==0 &&
            wages.State.Defaults==.2m,"留足旧欠工资，部分偿还本金，逾期不追加借款");
    }

    private void CheckGovernment()
    {
        var b=Example();
        Step(b,Phase.Init);
        NextExample(b);
        var city=b.Cities[0];
        b.State.Interest=b.Pay(Acct.Central,Acct.Bank,3,"国债利息");
        b.State.Principal=b.Pay(Acct.Central,Acct.Bank,5,"国债还本");
        b.State.PublicDebt-=b.State.Principal;
        city.LocalInterest=b.Pay(Acct.Local(0),Acct.Bank,1,"市债利息");
        city.LocalPrincipal=b.Pay(Acct.Local(0),Acct.Bank,2,"市债还本");
        city.LocalDebt-=city.LocalPrincipal;
        city.LocalBorrowNeed=100;
        b.State.BorrowNeed=200;
        Settle(b);
        Expect(b.State.PublicDebt==200 && city.LocalDebt==100 && city.LocalBorrowed==12 &&
            b.State.Borrowed==105 && b.State.LoanFlow==0 && b.State.BankPrincipal==0 &&
            b.State.BankInterest==0,"政府按各自债限借款，企业分账");
    }

    private void CheckPricing()
    {
        var b=Example();
        b.Policy=new() { Start=2,Duration=1,RateBps=500 };
        Step(b,Phase.Init);
        var f=b.Cities[0].Firms[0];
        NextExample(b);
        f.CreditNeed=100;
        Settle(b);
        Expect(f.Borrowed==90 && f.Interest==0,"新贷下期起息");
        NextExample(b);
        f.CreditNeed=100;
        Settle(b);
        Expect(b.State.Rate==.08m && f.Borrowed==67.50m && f.Interest==.45m,"活动期只改新约报价");
        NextExample(b);
        Settle(b);
        Expect(b.State.Rate==.03m && f.Interest==1.07m,"退出后旧约继续按年率 11% 计息");
        NextExample(b);
        Settle(b);
        Expect(f.Principal==90 && f.Loan==67.5m && f.Interest==1.07m,"三月到期与未到期分开");
    }

    private void CheckLongRun()
    {
        var b=Example(bank:60_000,firm:2_000,debt:120,saving:1000,family:500,towns:20,sectors:16);
        b.Policy=new() { Start=37,Duration=18,RateBps=250,Panic=.8m,Credit=.35m };
        Step(b,Phase.Init);
        var cash=b.Cash.Values.Sum();
        decimal before=0;
        for(int m=1;m<=240;m++)
        {
            NextExample(b);
            foreach(var city in b.Cities)
            {
                city.SaveOffer=1;
                foreach(var f in city.Firms)f.CreditNeed=10;
            }
            Settle(b);
            Expect(cash==b.Cash.Values.Sum() && b.Cash.Values.All(x=>x>=0) && b.State.BankRisk is >=0 and <=1,
                $"第 {m} 月现金和风险");
            if(m==36)before=b.State.LoanFlow;
            if(m==37)Expect(before>b.State.LoanFlow && b.State.DepositFlow<0,"紧缩和提款压力");
            if(m==55)Expect(before==b.State.LoanFlow && b.State.Rate==NormalRate,"恢复新报价");
        }
        Expect(b.Get("Bank.closed")==240 && b.Get("Bank.loans")==Outstanding(b),"连续二十年关账");
    }
}
