using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.EmpireEconomy;

/// <summary>合并商业银行现金池。所有账目随 Book 结转，按月先偿旧，先付储户，再办新贷。</summary>
public sealed partial class BankModule : IModule
{
    private const decimal NormalRate = .03m, CapitalRatio = .08m, ReserveRatio = .15m;
    private const int Tenor = 3;

    public void Step(Book b, Phase phase)
    {
        ArgumentNullException.ThrowIfNull(b);
        switch (phase)
        {
            case Phase.Init:
                Initialize(b);
                break;
            case Phase.BankOpen:
                if (b.Month < 1 || b.Get("Bank.ready") != 1) throw new InvalidOperationException("银行尚未建账。");
                if (b.Get("Bank.open") == b.Month) return;
                if (b.Get("Bank.closed") != b.Month - 1) throw new InvalidOperationException("银行上月未结。");
                OpenMonth(b);
                b.Set("Bank.open",b.Month);
                break;
            case Phase.BankClose:
                if (b.Month < 1 || b.Get("Bank.open") != b.Month) throw new InvalidOperationException("银行尚未开账。");
                if (b.Get("Bank.closed") == b.Month) return;
                CloseMonth(b);
                b.Set("Bank.closed",b.Month);
                break;
        }
    }

    private static void Initialize(Book b)
    {
        if (b.Month != 0) throw new InvalidOperationException("不能用期初数重置在途合同。");
        if (b.Get("Bank.ready") == 1) return;
        b.State.Rate = NormalRate;
        foreach (var town in b.Cities)
        foreach (var f in town.Firms)
        {
            // 存量贷款假设等分为三批，未来三个期末依次到期。新合同以提款月起锁息三个月。
            var shares = Split(f.Loan==0?0:f.Loan,1,1,1);
            for (int m=1;m<=Tenor;m++)
            {
                var key = Tranche(f,m);
                b.Set(key,shares[m-1]);
                b.Set(key+".rate",NormalRate+.03m);
            }
        }
        Snapshot(b);
        b.Set("Bank.ready",1);
    }

    private static decimal[] Distribute(decimal available,decimal[] requests)
    {
        // 十进制相减可能留下带负号的 0.00。标准分摊库会把这种权重拒为负值。
        for (int i=0;i<requests.Length;i++)
            if (requests[i]==0) requests[i]=0m;
        var total=requests.Sum();
        if(total==0 || available==0)return new decimal[requests.Length];
        return total<=available ? requests : Split(available,requests).ToArray();
    }

    private static string Tranche(Firm f,int period) => $"Bank.bill.{f.C}.{f.K}.{period%Tenor}";
    private static decimal Down(decimal cash) => decimal.Floor(Math.Max(0,cash)*100)/100;
    private static decimal Rate(Policy p) => NormalRate + p.RateBps/10000m;
    private static decimal Government(Book b) => b.State.PublicDebt + b.Cities.Sum(t=>t.LocalDebt);
    private static decimal Outstanding(Book b) => b.Cities.Sum(c=>c.Firms.Sum(f=>f.Loan));
    private static decimal Deposits(Book b) => b.Cities.Sum(t=>t.Deposit);
    private static decimal InterestOwed(Book b) => b.Cities.Sum(t=>b.Get($"Bank.saverDue.{t.Id}"));
    private static decimal Impaired(Book b) => b.State.BankLoss;
    private static decimal Capital(Book b) => b.Balance(Acct.Bank) + Government(b) + Outstanding(b) -
        Impaired(b) - Deposits(b) - InterestOwed(b);

    private static void Snapshot(Book b)
    {
        b.Set("Bank.cash",b.Balance(Acct.Bank));
        b.Set("Bank.loans",Outstanding(b));
        b.Set("Bank.government",Government(b));
        b.Set("Bank.deposits",Deposits(b));
        b.Set("Bank.interestOwed",InterestOwed(b));
        b.Set("Bank.impaired",Impaired(b));
        b.Set("Bank.capital",Capital(b));
    }

    private static void OpenMonth(Book b)
    {
        var plan = b.Policy;
        if (plan.Credit is <0 or >2 || plan.Panic is <0 or >1 || plan.RateBps is <-200 or >500)
            throw new ArgumentOutOfRangeException(nameof(b),"银行试算参数超出范围。");
        var n = b.State;
        n.Rate = b.Active ? Rate(plan) : NormalRate;
        decimal appetite = b.Active ? plan.Credit : 1;
        decimal panic = b.Active ? plan.Panic : 0;
        var towns = b.Cities.OrderBy(t=>t.Id).ToArray();
        var firms = towns.SelectMany(t=>t.Firms.OrderBy(f=>f.K)).ToArray();
        decimal losses=0, late=0, reversals=0, provision=0, uncollected=0;
        foreach (var f in firms)
        {
            var receipt = Collect(b,f);
            losses += receipt.Marked;
            late += receipt.Late;
            provision += Math.Max(0,receipt.Change);
            reversals += Math.Max(0,-receipt.Change);
            uncollected += receipt.CouponOwed;
        }
        n.BankLoss=losses;
        b.Set("Bank.provision",provision);
        b.Set("Bank.release",reversals);
        b.Set("Bank.overdue",late);
        b.Set("Bank.unpaidInterest",uncollected);
        PayHouseholds(b,towns,panic);

        // 审核不动现金。先按各自债限处理同一批政府需求，再由企业按获批比例共同分享剩余清算资金。
        var approved = firms.Select(f=>Assess(b,f,appetite,panic)).ToArray();
        var publicClaims = new decimal[towns.Length+1];
        publicClaims[0] = Bounded(n.BorrowNeed,n.PublicLimit-n.PublicDebt);
        for (int i=0;i<towns.Length;i++)
        {
            var city=towns[i];
            publicClaims[i+1]=Bounded(city.LocalBorrowNeed,city.LocalLimit-city.LocalDebt);
            b.Set($"Bank.localLimit.{city.Id}",publicClaims[i+1]);
        }
        b.Set("Bank.centralLimit",publicClaims[0]);
        decimal reserve = CashFloor(b,panic);
        decimal free = Math.Max(0,b.Balance(Acct.Bank)-reserve);
        decimal capitalRoom = Down(Capital(b)/CapitalRatio - (Outstanding(b)+Government(b)-losses));
        decimal available = Math.Min(free,capitalRoom);
        b.Set("Bank.available",available);
        var awards = Distribute(available,publicClaims);
        n.Borrowed=b.Pay(Acct.Bank,Acct.Central,awards[0],"中央获准融资到账");
        n.PublicDebt+=n.Borrowed;
        decimal publicDraw=n.Borrowed;
        for(int i=0;i<towns.Length;i++)
        {
            var city=towns[i];
            city.LocalBorrowed=b.Pay(Acct.Bank,Acct.Local(city.Id),awards[i+1],"地方获准融资到账");
            city.LocalDebt+=city.LocalBorrowed;
            publicDraw+=city.LocalBorrowed;
        }
        var offered=approved.Sum();
        b.Set("Bank.approved",offered);
        var draw=Distribute(available-publicDraw,approved);
        for(int i=0;i<firms.Length;i++)
        {
            var f=firms[i];
            f.Borrowed=b.Pay(Acct.Bank,f.Account,draw[i],"企业周转贷款实放");
            if(f.Borrowed==0)continue;
            var key=Tranche(f,b.Month);
            if(b.Get(key)!=0)throw new InvalidOperationException("未到期旧约不能改报新价。");
            b.Set(key,f.Borrowed);
            b.Set(key+".rate",b.Get($"Bank.quote.{f.C}.{f.K}"));
            f.Loan+=f.Borrowed;
            n.LoanFlow+=f.Borrowed;
        }
        b.Set("Bank.unfilled",firms.Sum(x=>x.CreditNeed)-n.LoanFlow);
        b.Set("Bank.publicDraw",publicDraw);
        static decimal Bounded(decimal request,decimal room)
        {
            if (request<0) throw new ArgumentOutOfRangeException(nameof(request));
            return Down(Math.Min(request,room));
        }
    }

    private static decimal CashFloor(Book b,decimal panic)
    {
        var pending=b.Cities.Sum(c=>b.Get($"Bank.wait.{c.Id}"));
        return Math.Max(pending,Book.Round(Deposits(b)*(ReserveRatio+.10m*panic)))+InterestOwed(b);
    }

    private static decimal Assess(Book b,Firm firm,decimal appetite,decimal panic)
    {
        if (firm.CreditNeed<0) throw new InvalidOperationException("负数融资申请。");
        var slug=$"{firm.C}.{firm.K}";
        decimal mark=b.Get($"Bank.late.{slug}");
        var debtPressure = firm.Arrears>0 || firm.Loan>firm.Normal;
        var quote = b.State.Rate+.03m+(debtPressure ? .02m : 0);
        b.Set($"Bank.quote.{slug}",quote);
        // 同样的订单下，利率决定愿意承担的短借比例，现金、资本和审批额分别受限。
        decimal share=Math.Clamp(.9m*appetite*(1m-.80m*panic)*(1m-5m*(quote-.06m)),0,1);
        decimal line=Down(Math.Min(firm.CreditNeed*share,Math.Max(0,firm.Normal*1.5m-firm.Loan)));
        if (mark>0 || b.Get($"Bank.couponDue.{slug}")>0) line=0;
        b.Set($"Bank.limit.{slug}",line);
        return line;
    }
}
