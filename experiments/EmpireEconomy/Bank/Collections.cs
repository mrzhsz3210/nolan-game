namespace Nolan.EmpireEconomy;

public sealed partial class BankModule
{
    private readonly record struct Collection(decimal Late,decimal CouponOwed,decimal Marked,decimal Change);

    // 按同一笔合同的累计应计额取偶，再减既往已入账额。已入账但未实收的利息另记欠息。
    // 三个月各 0.005 的合同合计应收 0.02，末月只对当月余量取偶会少收一赫勒。
    private static decimal PostCoupon(Book b,string postedKey,string fractionKey,decimal earned,bool settled=false)
    {
        var prior=b.Get(postedKey);
        var exact=prior+b.Get(fractionKey)+earned;
        var total=Book.Round(exact);
        if(total<prior) throw new InvalidOperationException("累计应息不能倒扣。");
        b.Set(postedKey,settled?0:total);
        b.Set(fractionKey,settled || exact==total?0:exact-total);
        return total==prior ? 0 : total-prior;
    }

    private static Collection Collect(Book b,Firm f)
    {
        var tag=$"{f.C}.{f.K}";
        var oldLate=b.Get($"Bank.late.{tag}");
        var previous=b.Get($"Bank.impairment.{tag}");
        var owed=b.Get($"Bank.couponDue.{tag}");
        decimal check=oldLate, maturing=0, accrued=0;
        for(int i=0;i<Tenor;i++)
        {
            var key=Tranche(f,i);
            var balance=b.Get(key);
            if(balance==0)continue;
            check+=balance;
            bool matured=i==b.Month%Tenor;
            accrued+=PostCoupon(b,key+".posted",key+".fraction",balance*b.Get(key+".rate")/12,matured);
            if(matured)
            {
                maturing=balance;
                b.Set(key,0);
            }
        }
        if(check!=f.Loan)throw new InvalidOperationException($"企业贷款分批合计不符 {tag}");
        // 已欠工资保留给企业偿付。旧息未收则单列，不向欠息计复利。逾期合同不重新报价。
        decimal Usable()=>Math.Max(0,b.Balance(f.Account)-f.Arrears);
        f.Interest=b.Pay(f.Account,Acct.Bank,Math.Min(Usable(),owed+accrued),"企业支付原合同利息");
        f.Principal=b.Pay(f.Account,Acct.Bank,Math.Min(Usable(),oldLate+maturing),"企业偿还周转本金");
        f.Loan-=f.Principal;
        b.State.BankInterest+=f.Interest;
        b.State.BankPrincipal+=f.Principal;
        var late=oldLate+maturing-f.Principal;
        var firstLate=maturing-Math.Max(0,f.Principal-oldLate);
        var nextOwed=owed+accrued-f.Interest;
        var age=late==0?0:f.Principal>=oldLate?1:b.Get($"Bank.age.{tag}")+1;
        var loss=Book.Round(late*Math.Min(.75m,age*.25m));
        b.State.Defaults+=firstLate;
        b.Set($"Bank.late.{tag}",late);
        b.Set($"Bank.age.{tag}",age);
        b.Set($"Bank.impairment.{tag}",loss);
        b.Set($"Bank.couponDue.{tag}",nextOwed);
        return new(late,nextOwed,loss,loss-previous);
    }

    private static void PayHouseholds(Book b,Town[] towns,decimal panic)
    {
        var requests=new decimal[towns.Length];
        var coupons=new decimal[towns.Length];
        var rate=Math.Max(0,b.State.Rate-.02m);
        for(int i=0;i<towns.Length;i++)
        {
            var t=towns[i];
            var floor=Book.Round(t.Firms.Sum(f=>f.BaseWage*f.Jobs)*.35m);
            var living=Math.Max(0,floor-b.Balance(Acct.Home(t.Id)));
            var run=Book.Round(t.Deposit*.12m*panic);
            requests[i]=Math.Min(t.Deposit,Math.Max(b.Get($"Bank.wait.{t.Id}"),living+run));
            var posted=PostCoupon(b,$"Bank.saverPosted.{t.Id}",$"Bank.saverFraction.{t.Id}",t.Deposit*rate/12);
            coupons[i]=Math.Max(0,posted+b.Get($"Bank.saverDue.{t.Id}"));
        }

        // 先按期初实际存款结息，再按提款请求分摊剩余清算现金。存息未清时不得先销完本金，
        // 否则下一期将没有原持有人分配迟到的利息。两批都按城市顺序分配最后的赫勒。
        var interest=Distribute(b.Balance(Acct.Bank),coupons);
        for(int i=0;i<towns.Length;i++)
        {
            var t=towns[i];
            t.DepositInterest=b.Pay(Acct.Bank,Acct.Home(t.Id),interest[i],"家庭存息到账");
            b.Set($"Bank.saverDue.{t.Id}",coupons[i]-t.DepositInterest);
        }
        var cash=Distribute(b.Balance(Acct.Bank),requests);
        for(int i=0;i<towns.Length;i++)
        {
            var t=towns[i];
            t.Withdrawn=b.Pay(Acct.Bank,Acct.Home(t.Id),cash[i],"家庭提取原存款");
            t.Deposit-=t.Withdrawn;
            if(t.Deposit==0)
            {
                // 在月末可能再存钱之前结清旧存款，不能让新存款继承上笔的正负余量。
                b.Set($"Bank.saverPosted.{t.Id}",0);
                b.Set($"Bank.saverFraction.{t.Id}",0);
            }
            b.Set($"Bank.wait.{t.Id}",requests[i]-t.Withdrawn);
        }
        b.Set("Bank.requests",requests.Sum());
        b.Set("Bank.waiting",requests.Sum()-towns.Sum(x=>x.Withdrawn));
    }

    private static void CloseMonth(Book b)
    {
        var n=b.State;
        foreach(var town in b.Cities)
        {
            if(town.SaveOffer<0)throw new InvalidOperationException("家庭可存入金额为负。");
            town.Saved=b.Pay(Acct.Home(town.Id),Acct.Bank,Down(town.SaveOffer),"家庭新存实收");
            town.Deposit+=town.Saved;
        }
        n.DepositFlow=b.Cities.Sum(t=>t.Saved-t.Withdrawn);
        decimal reserve=CashFloor(b,b.Active?b.Policy.Panic:0);
        decimal risk=Government(b)+Outstanding(b)-Impaired(b);
        decimal liquid=Math.Max(0,reserve-b.Balance(Acct.Bank));
        decimal capitalShort=Math.Max(0,risk*CapitalRatio-Capital(b));
        decimal unpaid=b.Get("Bank.waiting")+InterestOwed(b);
        static decimal Fraction(decimal amount,decimal total)=>Math.Clamp(amount/Math.Max(.01m,total),0,1);
        n.BankRisk=Math.Max(Math.Max(Fraction(b.Get("Bank.overdue"),Outstanding(b)),Fraction(liquid,reserve)),
            Math.Max(Fraction(capitalShort,risk*CapitalRatio),Fraction(unpaid,b.Get("Bank.requests")+InterestOwed(b))));
        b.Set("Bank.reserve",reserve);
        b.Set("Bank.liquidityGap",liquid);
        VerifyLedger(b);
        Snapshot(b);
    }

    private static void VerifyLedger(Book b)
    {
        var n=b.State;
        var towns=b.Cities;
        var firms=towns.SelectMany(c=>c.Firms);
        var governmentInterest=n.Interest+towns.Sum(t=>t.LocalInterest);
        var governmentPrincipal=n.Principal+towns.Sum(t=>t.LocalPrincipal);
        var governmentDraw=n.Borrowed+towns.Sum(t=>t.LocalBorrowed);
        var homeInterest=towns.Sum(t=>t.DepositInterest);
        var cash=b.Balance(Acct.Bank);
        void Require(bool valid,string message)
        {
            if(!valid)throw new InvalidOperationException($"银行月结 {b.Month} · {message}");
        }
        var paidIn=b.Payments.Where(p=>p.To==Acct.Bank).Sum(p=>p.Amount);
        var paidOut=b.Payments.Where(p=>p.From==Acct.Bank).Sum(p=>p.Amount);
        Require(cash==b.Get("Bank.cash")+paidIn-paidOut,"银行现金与流水不符");
        Require(paidIn==n.BankInterest+n.BankPrincipal+governmentInterest+governmentPrincipal+towns.Sum(t=>t.Saved),
            "利息、本金或存入回单不符");
        Require(paidOut==governmentDraw+n.LoanFlow+homeInterest+towns.Sum(t=>t.Withdrawn),
            "融资、提款或存息回单不符");
        Require(Government(b)==b.Get("Bank.government")+governmentDraw-governmentPrincipal,"政府债权不符");
        Require(Outstanding(b)==b.Get("Bank.loans")+n.LoanFlow-n.BankPrincipal,"企业在贷余额不符");
        Require(Deposits(b)==b.Get("Bank.deposits")+n.DepositFlow,"家庭存款负债不符");
        Require(Capital(b)==b.Get("Bank.capital")+governmentInterest+n.BankInterest-homeInterest-
            (InterestOwed(b)-b.Get("Bank.interestOwed"))-(n.BankLoss-b.Get("Bank.impaired")),"净资产变化不符");
        Require(n.BankLoss==b.Get("Bank.impaired")+b.Get("Bank.provision")-b.Get("Bank.release"),"损失准备不符");
        Require(cash>=0 && towns.All(t=>t.Deposit>=0) && firms.All(f=>f.Loan>=0 &&
            f.Borrowed<=b.Get($"Bank.limit.{f.C}.{f.K}") && f.Borrowed<=f.CreditNeed),"余额或授信越界");
    }
}
