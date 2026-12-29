using System.Collections.Immutable;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace BankOperations;

internal sealed record Facility(int Start, int End, decimal Principal, decimal Rate, decimal Remainder = 0);
internal sealed record CreditReport(decimal Maturing, decimal OldInterest, decimal NewRate, decimal Applied,
    decimal Approved, decimal Balance, decimal Target, decimal Fill, decimal Printed, decimal Recalled,
    decimal NoteCost, decimal Buffer, decimal RecognizedLoss, decimal DepositRate, decimal Retained,
    decimal Coverage, decimal Collateral, decimal NoteTarget);
internal sealed record Lending(BankLedger Bank, CurrencyOffice Office, ImmutableArray<Facility> Lines)
{
    public const decimal Demand = 2_400_000, TermLoans = 4_160_000;
    public static Lending Open(decimal bonds) => new(new(1_344_000, TermLoans + Demand, bonds, 8_000_000),
        new(CurrencyRegime.Coin, 80_000, 0), [new(10,13,800_000,.06m),new(11,14,800_000,.06m),new(12,15,800_000,.06m)]);
    public decimal Working => Lines.Sum(x => x.Principal);

    public (Lending Position, CreditReport Report) Refinance(Policy policy, int t, decimal priorWorkLoss,
        decimal earlierCashGap)
    {
        var b = Bank;
        var bills = ImmutableArray.CreateBuilder<Facility>();
        decimal principal = 0, coupon = 0;
        foreach (var old in Lines)
        {
            decimal accrued = old.Principal * old.Rate / 12 + old.Remainder;
            coupon += Post(accrued);
            if (old.End == t) principal += old.Principal;
            else bills.Add(old with { Remainder = accrued - Post(accrued) });
        }
        // 本金从借户在本行的存款划回。利息按原约记，银行支付同业贴现息和经营成本。
        b = b.RepayFromDeposit(principal, coupon);
        var cost = Post(b.OfficialLoan * .02m / 12);
        var retain = Math.Min(Math.Max(0,coupon - cost), Post(Math.Max(0, 740_000-b.Capital) * .1m));
        var expenses = Math.Max(0,coupon - cost - retain);
        b = b with { Cash = b.Cash - cost, Deposits = b.Deposits + expenses };
        // 风险只来自已经发生的停工与未满足的现金需求。旧账只认新增损失，纠偏不会重置。
        var expected = Post(Math.Min(112_000,Math.Max(0,priorWorkLoss-.06m)*620_000 + earlierCashGap * .015m));
        var damage = Math.Max(0,expected - b.Impairment);
        if (damage > 0) b = b.RecognizeLoss(b.Impairment + damage);

        var office = t == Mandates.NoteLaw ? Office.Reform(CurrencyRegime.Convertible,true,t) : Office;
        var target = policy.Notes * Policy.NoteUnit;
        var collateral = Post(Math.Min(250_000, .12m * (TermLoans - b.Impairment) *
            Math.Max(.15m, 1 - priorWorkLoss*3)));
        decimal print = 0, recall = 0;
        // 授权只允许对已核合格商业票据再贴现。在外银行券与对应周转贷款逐笔对应。
        if (office.Regime == CurrencyRegime.Convertible && t % 3 == 1)
        {
            var allowed = Math.Min(target,collateral);
            print = Math.Min(office.ConvertibleRoom,Math.Max(0,allowed - office.Outstanding));
            recall = Math.Min(Math.Max(0,office.Outstanding-allowed),b.Transferable);
            office = office with { Outstanding = office.Outstanding + print - recall };
            b = b with { Cash = b.Cash + print - recall, OfficialLoan = b.OfficialLoan + print - recall };
        }
        if (office.Outstanding != b.OfficialLoan || office.Reserves < .4m * office.Outstanding)
            throw new InvalidOperationException("票券与抵押周转款未对平。");

        var credit = new CreditReview(CreditStanding.Normal);
        var marketRate = credit.Rate(Borrower.Business,Maturity.Short,policy.RateRatio)!.Value;
        var depositRate = credit.Rate(Borrower.Depositor,Maturity.Short,policy.RateRatio)!.Value;
        // 商业银行按报价、旧合同和上月营业情况筛选申请。保留三个月固定利率梯次。
        var outstanding = bills.Sum(x => x.Principal);
        var applications = Math.Min(1_200_000, Demand - outstanding);
        var qualifiedShare = Math.Clamp(1 - Math.Max(0,marketRate-.05m)*5 -
            Math.Min(.10m,priorWorkLoss*.3m), .55m, 1);
        var qualified = Post(applications * qualifiedShare);
        decimal room = Math.Max(0,decimal.Floor(b.Cash * 10000 / policy.Reserve)/100m - b.Deposits);
        decimal capitalRoom = Math.Max(0,decimal.Floor(b.Capital / .08m * 100)/100m-b.RiskAssets);
        decimal authorized = Math.Min(qualified, Math.Min(room,capitalRoom));
        if (authorized > 0)
        {
            b = b.Lend(authorized,true);
            bills.Add(new(t,t+3,authorized,marketRate));
        }
        var result = new Lending(b.Validate(),office,bills.ToImmutable());
        if (result.Working + TermLoans != b.Loans || b.Cash < 0 || authorized > applications)
            throw new InvalidOperationException("商业贷款批次与总账不符。");
        var report = new CreditReport(principal,coupon,marketRate,applications,authorized,
            result.Working,Demand,result.Working / Demand,print,recall,cost,
            b.Cash - Post(b.Deposits * policy.Reserve / 100),damage,depositRate,retain,
            office.Outstanding == 0 ? 0 : office.Reserves / office.Outstanding,collateral,target);
        return (result,report);
    }

    // 银行认购公债时以原有清算现金交割。票券持有额只按六类持有人中的真实份额变动。
    public Lending SettleBonds(decimal total)
    {
        decimal paid = total - Bank.Bonds;
        var b = Bank with { Cash = Bank.Cash - paid, Bonds = total };
        if (b.Cash < 0 || b.Capital != Bank.Capital) throw new InvalidOperationException("银行持债交割超出现金。");
        return this with { Bank = b.Validate() };
    }
}
