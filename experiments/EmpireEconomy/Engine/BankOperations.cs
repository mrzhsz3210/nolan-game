namespace Nolan.EmpireEconomy;

public sealed partial class NationalEngine
{
    // 银行先完成法定存贷、确认逾期和损失准备。再用真实净息余款购入本月清算、稽核、邮运和耗材。
    // 这是结息后的一道独立结账。按月末可用库存成交，企业下月开工前收到款，未买到不发生付款。
    static void SettleBankOperations(Book old,Book b)
    {
        var n=b.State;
        var t=b.Cities;
        decimal publicInterest=n.Interest+t.Sum(x=>x.LocalInterest);
        decimal home=t.Sum(x=>x.DepositInterest);
        decimal cashMargin=n.BankInterest+publicInterest-home;
        decimal provision=n.BankLoss-old.State.BankLoss;
        decimal unpaid=b.Get("Bank.interestOwed")-old.Get("Bank.interestOwed");
        decimal net=cashMargin-provision-unpaid;
        decimal earned=b.Get("Engine.operatingMargin")+net;
        decimal cashProfit=b.Get("Engine.cashMargin")+cashMargin;
        b.Set("Engine.netInterest",cashMargin);
        decimal capital=b.Get("Bank.capital");
        decimal activeAssets=b.Get("Bank.loans")+b.Get("Bank.government")-n.BankLoss;
        decimal free=Math.Min(b.Balance(Acct.Bank)-b.Get("Bank.reserve"),capital-.08m*activeAssets);
        decimal envelope=decimal.Floor(Math.Max(0,Math.Min(free,Math.Min(cashProfit,earned)*.85m))*100)/100;
        decimal paid=0;
        if(envelope>0 && b.Get("Bank.waiting")==0 && b.Get("Bank.interestOwed")==0)
        {
            // 按各地存贷业务量分摊需求。每笔都有收款企业和实际交货，未售出的货依然留在原业。
            decimal effort=t.Sum(x=>x.Deposit+x.LocalDebt+x.Firms.Sum(f=>f.Loan));
            if(effort>0)
            {
                foreach(var city in t)
                {
                    decimal weight=(city.Deposit+city.LocalDebt+city.Firms.Sum(f=>f.Loan))/effort;
                    foreach(var (k,ratio) in Services)
                    {
                        decimal amount=Math.Min(envelope-paid,Book.Round(envelope*weight*ratio));
                        if(amount>0) paid+=b.Buy(Acct.Bank,city.Id,k,amount,"银行结算、查核及经营服务").Paid;
                    }
                }
            }
        }
        n.BankOperations=paid;
        b.Set("Engine.operatingMargin",earned-paid);
        b.Set("Engine.cashMargin",cashProfit-paid);
        if(paid==0) return;
        // 同一银行现金池在每月末的最后一笔。核完存贷环节后，向下一期交出扣除实购额的现金和净资产。
        if(b.Get("Bank.cash")-paid!=b.Balance(Acct.Bank))
            throw new InvalidDataException("银行经营支出与结息后现金不符。");
        b.Set("Bank.cash",b.Balance(Acct.Bank));
        b.Set("Bank.capital",capital-paid);
    }
    static readonly (int Industry,decimal Ratio)[] Services=[(11,.45m),(14,.2m),(10,.15m),(6,.12m),(5,.08m)];
}
