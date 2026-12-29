using System.Collections.Immutable;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace BankOperations;

internal sealed record Roll(string OldId, string? NewId, decimal Due, decimal Issued, decimal Cash,
    decimal Unpaid, decimal OldRate, decimal NewRate, int Matures);
internal sealed record FiscalReceipt(decimal Opening, decimal Closing, decimal Free, decimal Restricted, decimal Revenue,
    decimal Spending, decimal Freight, decimal Grants, decimal Borrowed, decimal PaidPrincipal, decimal Interest,
    decimal PaidInterest, decimal CreditDraw, decimal Issued, decimal Limit, decimal Outstanding, decimal Payable,
    decimal OriginalDebt, decimal Overdue, decimal Carry, decimal AnnualAuthority, decimal AnnualUsed,
    decimal VotedEnvelope, decimal UsedEnvelope, decimal Deferred, decimal Transferred, int TransferUsed, decimal Rollovers, ImmutableArray<Roll> Renewal);
internal sealed record TreasuryState(decimal OutstandingInterest = 0, decimal EnvelopeUsed = 0,
    decimal UnfundedInterest = 0, int TransferUsed = 0);
internal sealed record TreasuryResult(PublicPurse Purse, DebtBook Debt, TreasuryState Memo, FiscalReceipt Record,
    decimal ReliefAdvance);

/// <summary>每期独立核款。原 800 万中的 10 万利息只留位置，按实际合同记账。</summary>
internal sealed class Treasury
{
    private static readonly EconomyTrial Basis = WinterCalibration.OpeningTrial();
    public static readonly decimal Authority = Basis.Authorized.Total;
    public static readonly decimal FixedCosts = Authority - Basis.Authorized.Lines[BudgetItem.Interest].Original
        - Basis.Authorized.Lines[BudgetItem.Contingency].Original;
    public const decimal Line = 400_000;
    private readonly State prior;
    private readonly TreasuryState memo;
    private readonly Policy policy;
    private readonly int month, t;
    private readonly List<BondSeries> series = [];
    private readonly List<Roll> deals = [];
    private decimal funds, room, ceiling, pledged, carry, spent, issued, creditDraw, repayment, coupon,
        paidCoupon, rollovers, bankRoom, orders, grants;
    private readonly decimal programLimit, authorization, transferredToFreight;
    private readonly int transferUsed;
    private readonly CreditReview review;

    public static decimal BankShare(DebtBook book) => book.Series.Sum(b => b.Holdings[0]);
    public static int DueIn(int term) => term switch { 6 => 6, 24 => 24, 60 => 60, _ => throw new ArgumentOutOfRangeException(nameof(term)) };
    public static Maturity Tenor(int months) => months == 6 ? Maturity.Short : months == 24 ? Maturity.Medium : Maturity.Long;
    public static decimal Yield(Policy p) => new CreditReview(CreditStanding.Normal)
        .Rate(Borrower.Central,Tenor(p.Term),p.RateRatio)!.Value;

    public static decimal TransferAmount(int points) => Basis.Authorized.Lines[BudgetItem.Works].Original * points / 100;

    public static decimal CheckTransfer(State world, TreasuryState ledger, int additional)
    {
        if (additional==0) return 0;
        int month = world.Month%12;
        int used = month==0 ? 0 : ledger.TransferUsed;
        decimal amount = TransferAmount(additional);
        var plan = Basis.Authorized;
        var previous = TransferAmount(used);
        var posted = Post(plan.Lines[BudgetItem.Works].Original*month/12)-previous;
        plan = plan.Transfer(BudgetItem.Works,BudgetItem.Postal,previous).Record(BudgetItem.Works,posted);
        if (world.FreeCash<amount || world.Treasury.Payable>0 || world.WorkRisk.Phase==EmergencyPhase.National ||
            amount > plan.Lines[BudgetItem.Works].Transferable)
            throw new InvalidOperationException("调剂超出本年累计 5% 余量，或缓建期间没有支用条件。");
        plan.Transfer(BudgetItem.Works,BudgetItem.Postal,amount).Record(BudgetItem.Postal,amount);
        return amount;
    }

    public Treasury(State opening, TreasuryState ledger, Policy active, Lending banks, int transfer)
    {
        prior = opening;
        memo = ledger;
        policy = active;
        t = prior.Month + 1;
        month = (t-1)%12+1;
        var publicAccount = prior.Treasury;
        if (publicAccount.Principal != prior.Debt.Principal || prior.Debt.ClosedThrough != prior.Month ||
            BankShare(prior.Debt) != banks.Bank.Bonds)
            throw new InvalidOperationException("借款清册与上期账不符。");
        // 固定的年度决议在样本内按月释放额度。预留全部法定义务，未用临时额度不产生开支。
        authorization = Annual(active.Year);
        funds = prior.FreeCash;
        ceiling = publicAccount.Limit;
        room = month == 1 ? authorization : publicAccount.Budget;
        pledged = month == 1 ? 0 : ledger.EnvelopeUsed;
        programLimit = active.Year * Policy.Unit;
        carry = publicAccount.Payable;
        transferredToFreight = CheckTransfer(prior,ledger,transfer);
        transferUsed = (month == 1 ? 0 : ledger.TransferUsed) + transfer;
        funds -= transferredToFreight;
        spent += transferredToFreight;
        room -= transferredToFreight;
        bankRoom = Math.Max(0, banks.Bank.Cash - Post(banks.Bank.Deposits * policy.Reserve / 100));
        review = new CreditReview(carry > 0 ? CreditStanding.Strained : CreditStanding.Normal);
        var change = prior.Debt.Series.Where(x=>x.DueMonth<=t).Sum(x=>x.Principal);
        // 当月未取得认购的旧券先留还款余量。没有确定资金时不开新项目。
        decimal reserve = Period(FixedCosts,month) + change * .22m;
        var amount = active.Freight * Policy.Unit;
        if (carry==0 && funds >= reserve + amount && amount <= OptionalRoom) orders = PayProgram(amount);
    }

    internal decimal Freight => orders + transferredToFreight;
    private decimal OptionalRoom => Math.Max(0,room - FixedCosts + Post(FixedCosts * (month-1) / 12));
    internal static decimal Annual(int units)
    {
        // 议会只在已备妥的三份年度方案中表决，不得改动救济、国防等原有开支总额。
        var appropriation = units * Policy.Unit * 12;
        var basis = Basis.Authorized.Lines.OrderBy(x=>x.Key).Select(line =>
            new BudgetRequest(line.Key, line.Key == BudgetItem.Contingency ? appropriation :
                line.Value.Original, line.Value.Original));
        var budget = BudgetDraft.Prepare(Authority,basis,FinanceParticipation.Unopened.Select(FinanceMode.Managed));
        return budget.Enact(true,true)?.Total ?? throw new InvalidOperationException("年度预算未取得授权。");
    }

    private decimal PayProgram(decimal amount)
    {
        if (amount < 0 || amount > programLimit - grants - orders || amount > funds || amount > room)
            throw new InvalidOperationException("超出当月授权。");
        funds -= amount;
        room -= amount;
        spent += amount;
        pledged += amount;
        return amount;
    }

    public decimal PayAid(decimal eligible)
    {
        var limit = policy.Relief * Policy.Unit;
        var allowed = Math.Min(limit, Math.Max(0, funds - Period(FixedCosts,month)));
        var request = Math.Min(Post(eligible * .8m), Math.Min(OptionalRoom, allowed));
        grants = carry == 0 ? PayProgram(request) : 0;
        return grants;
    }

    public TreasuryResult Close(decimal transferred, decimal designated)
    {
        var income = transferred + Period(Basis.OtherAnnualRevenue,month);
        var promisedRelief = Period(Basis.Authorized.Lines[BudgetItem.Relief].Original,month);
        var reliefPot = prior.Restricted + designated;
        var target = promisedRelief + (month == 1 ? 0 : prior.ReliefAdvanced);
        var relief = Math.Min(reliefPot,target);
        funds += income - designated + relief;
        var restricted = reliefPot - relief;
        var expected = prior.Debt.Principal;
        foreach(var bond in prior.Debt.Series)
        {
            var charge = bond.Interest(1,1);
            coupon += charge.Posted;
            var original = bond with { InterestResidue = charge.Remainder };
            if (bond.DueMonth > t) { series.Add(original); continue; }
            decimal quote = review.Rate(Borrower.Central,Tenor(policy.Term),policy.RateRatio)!.Value;
            // 较短期限易获认购但让银行承接较多，较长期限在低报价下也会部分流标。
            decimal demand = Math.Clamp(.99m + (quote - .04m)*3 -
                (policy.Term == 60 ? .06m : 0) - (prior.Treasury.Payable > 0 ? .18m : 0), .65m, 1m);
            var deliberateCash = Math.Min(funds,Post(bond.Principal*policy.Repay/100));
            decimal subscribed = Math.Min(bond.Principal - deliberateCash,Post(bond.Principal * demand));
            var paid = original.Rollover(t,funds,subscribed,quote,DueIn(policy.Term));
            var returning = bond.Holdings[0] - (paid.Unpaid?.Holdings[0] ?? 0);
            bankRoom += returning;
            if (paid.New != null)
            {
                var next = Allocate(paid.New with { Term = Tenor(policy.Term) });
                series.Add(next);
                rollovers += next.Principal;
            }
            if (paid.Unpaid != null) series.Add(paid.Unpaid);
            funds -= paid.CashPaid;
            expected -= paid.CashPaid;
            repayment += paid.CashPaid;
            deals.Add(new(original.Id,paid.New?.Id,original.Principal,paid.New?.Principal ?? 0,paid.CashPaid,
                paid.Unpaid?.Principal ?? 0,original.AnnualRate,quote,t + policy.Term));
        }

        // 本息分账。先给本年余下的常规义务留授权，实际票息超出授权的部分另记待补。
        decimal deferred = carry>0 || prior.WorkRisk.Phase == EmergencyPhase.National
            ? Period(Basis.Authorized.Lines[BudgetItem.Postal].Original + Basis.Authorized.Lines[BudgetItem.Works].Original,month)
            : 0;
        decimal fixedDue = Period(FixedCosts,month) - deferred - transferredToFreight;
        decimal later = FixedCosts - Post(FixedCosts * month / 12);
        decimal approved = Math.Min(Math.Max(0,room - fixedDue - later), coupon + memo.UnfundedInterest);
        decimal unfunded = coupon + memo.UnfundedInterest - approved;
        room -= fixedDue + approved;
        if (room < 0) throw new InvalidOperationException("常规授权不足。");
        var due = fixedDue + approved + carry;
        var credit = Math.Max(0,Line - series.Where(x=>x.Id.StartsWith("line-",StringComparison.Ordinal) &&
            !x.Id.Contains('/')).Sum(x=>x.Principal));
        decimal confirmed = prior.Treasury.Payable > 0 ? 50_000 : policy.Term == 60 ? 100_000 : 160_000;
        var finance = TreasuryFacility.Quote(due,funds,expected,ceiling,credit,confirmed);
        creditDraw = finance.Credit;
        issued = finance.Placements;
        if (creditDraw > 0) NewSeries("line",creditDraw,6);
        if (issued > 0) NewSeries("issue",issued,policy.Term);
        funds -= finance.Cash;
        decimal delivered = due - finance.Shortfall;
        spent += delivered;
        paidCoupon = Math.Min(memo.OutstandingInterest + approved,delivered);
        var remainingInterest = memo.OutstandingInterest + approved - paidCoupon;
        carry = finance.Shortfall;
        var closedDebt = new DebtBook(t,[..series]);
        decimal leftLine = credit - creditDraw;
        var account = new PublicPurse(funds + restricted,room,closedDebt.Principal,ceiling,leftLine,0,carry);
        if (account.Principal != expected + creditDraw + issued ||
            account.Principal > Math.Max(ceiling,prior.Treasury.Principal) ||
            prior.Treasury.Cash + income + creditDraw + issued != account.Cash + spent + repayment ||
            account.Cash < restricted || pledged > programLimit * 12)
            throw new InvalidOperationException("中央收入、融资与实际支付未对平。");
        decimal late = series.Where(x=>x.DueMonth<=t).Sum(x=>x.Principal);
        var receipt = new FiscalReceipt(prior.Treasury.Cash,account.Cash,funds,restricted,income,spent,orders,grants,
            finance.Borrowing,repayment,coupon,paidCoupon,creditDraw,issued,ceiling,account.Principal,carry,
            prior.Debt.Principal,late,unfunded,authorization,authorization - room,programLimit*12,pledged,deferred,transferredToFreight,transferUsed,rollovers,[..deals]);
        return new(account,closedDebt,new(remainingInterest,pledged,unfunded,transferUsed),receipt,target - relief);
    }

    private void NewSeries(string tag,decimal amount,int length)
    {
        var rate = review.Rate(Borrower.Central,Tenor(length),policy.RateRatio)!.Value;
        var seriesItem = new BondSeries($"{tag}-{t}","central","loran",Tenor(length),amount,rate,t,t+length,[]);
        series.Add(Allocate(seriesItem));
    }

    private BondSeries Allocate(BondSeries issue)
    {
        decimal bank = Math.Min(bankRoom,Post(issue.Principal *
            (issue.Term == Maturity.Short ? .60m : issue.Term == Maturity.Medium ? .4m : .2m)));
        bankRoom -= bank;
        // 试演中承销团只确认有出资人愿意承接的总量。银行之外的已确认份额由另外五类按权重分配。
        var others = Split(issue.Principal-bank, 2,2,1,1,0);
        return (issue with { Holdings = [bank,..others] }).Validate();
    }
}
