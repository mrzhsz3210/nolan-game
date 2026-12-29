using System.Collections.Immutable;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;

namespace ImperialBank;

/// <summary>本次支付和后来移交共用原案号。所有金额都用洛朗。</summary>
internal sealed record Clearing(int Warrant, BankDesk First, BankDesk Current)
{
    internal const int Wan = 10_000, Demand = 25 * Wan;
    internal const int Reserve = 30 * Wan, NewMoney = 20 * Wan;
    internal static readonly string[] Ids = ["A", "B"];
    internal static BankLedger Correspondent => new(150 * Wan, 0, 0, 115 * Wan);

    internal static BankCase Original(string id, int warrant)
    {
        if (warrant is not (2 or 15) || !Ids.Contains(id)) throw new InvalidOperationException("没有这份批文。");
        var bank = new BankLedger(10 * Wan, 90 * Wan, 0, 90 * Wan).RecognizeLoss(id == "A" ? 0 : 25 * Wan);
        return new(id, FinanceOrigin.RequiredStory, FinanceSeverity.Major,
            bank, Demand, 15 * Wan, warrant * Wan) { WagesDue = 10 * Wan, BusinessDue = 5 * Wan };
    }

    public static Clearing Issue(FinanceMode mode, int warrant, RescuePriority priority, int? a, int? b)
    {
        // BankDesk 的手动接口也供后台执行已选的宏观方案。只有全面管理读取两笔具体金额。
        int[] amounts = mode switch
        {
            FinanceMode.Manual when a is >= 0 && b is >= 0 && a <= warrant && b <= warrant => [a.Value, b.Value],
            FinanceMode.Guided when a is 0 or 1 && b == null => [warrant, a == 0 ? warrant : 0],
            FinanceMode.Managed when a == null && b == null => [warrant, warrant],
            _ => throw new InvalidOperationException("这份支用指令超出本档权限或批文。")
        };
        var desk = new BankDesk().Select(mode == FinanceMode.Managed ? mode : FinanceMode.Manual);
        for (var i = 0; i < Ids.Length; i++)
        {
            string id = Ids[i];
            desk = desk.Register(Original(id, warrant)).Choose(id, priority);
            if (desk.Participation.Mode == FinanceMode.Manual) desk = desk.Pay(id, amounts[i] * Wan);
        }
        return new Clearing(warrant, desk, desk).Check();
    }

    public decimal Borrowed => Current.Cases.Values.Sum(c => c.Bank.OfficialLoan);
    public decimal Unpaid => Current.Cases.Values.Sum(c => c.Outstanding);
    public decimal BlockedSales => Current.Cases.Values.Sum(c => c.BusinessDue - c.BusinessPaid);
    public decimal Delegated(string id) => Current.Cases[id].Bank.OfficialLoan - First.Cases[id].Bank.OfficialLoan;
    public Clearing Lower(FinanceMode mode) => (this with { Current = Current.Select(mode) }).Check();

    private Clearing Check()
    {
        foreach (var id in Ids)
        {
            var item = Current.Cases[id];
            var prior = Original(id, Warrant);
            if (item.Bank.Cash != 0 || item.Bank.Capital != prior.Bank.Capital ||
                item.Bank.Deposits != prior.Bank.Deposits - Demand + item.Outstanding ||
                item.Bank.OfficialLoan + item.AuthorizedFacility != prior.AuthorizedFacility ||
                item.Bank.OfficialLoan + item.Collateral != prior.Collateral ||
                item.WagesPaid > item.WagesDue || item.BusinessPaid > item.BusinessDue ||
                item.ResidentsPaid > item.ResidentsDue || item.Outstanding < 0 ||
                item.Priority != First.Cases[id].Priority || Delegated(id) < 0)
                throw new InvalidOperationException("兑付与存款未对平。");
        }
        if (Borrowed > Reserve) throw new InvalidOperationException("周转准备不足。");
        return this;
    }

    public Reconciliation NextMorning()
    {
        // 借款人从外行的已有存款还本。划入本行形成过渡存款，随即冲还同一笔本金。
        var outside = Correspondent;
        var reserve = Reserve - Borrowed;
        var records = ImmutableDictionary.CreateBuilder<string, BankCase>();
        foreach (var id in Ids)
        {
            var item = Current.Cases[id];
            var transfer = BankLedger.Clear(outside, item.Bank, Demand, false);
            outside = transfer.Sender;
            var received = transfer.Receiver.RepayFromDeposit(Demand, 0);
            var settled = received.Assist(0, 0, item.Outstanding);
            var repaid = settled.RepayAssistance(settled.OfficialLoan);
            reserve += settled.OfficialLoan;
            if (repaid.Capital != item.Bank.Capital || repaid.OfficialLoan != 0 ||
                repaid.Deposits != item.Bank.Deposits - item.Outstanding ||
                repaid.Cash != item.Bank.Cash + Demand - item.Outstanding - item.Bank.OfficialLoan)
                throw new InvalidOperationException("回款未对平。");
            records.Add(id, item with
            {
                Bank = repaid, Paid = true, ResidentsPaid = item.ResidentsDue,
                BusinessPaid = item.BusinessDue, WagesPaid = item.WagesDue
            });
        }
        if (reserve != Reserve || outside.Deposits != Correspondent.Deposits - 2 * Demand)
            throw new InvalidOperationException("跨行回单未对平。");
        return new(records.ToImmutable(), outside);
    }
}

internal sealed record Reconciliation(ImmutableDictionary<string, BankCase> Cases, BankLedger Outside)
{
    internal Resolution Close(int action)
    {
        var weak = Cases["B"].Bank;
        var clean = weak.WriteOff(weak.Impairment);
        if (!Cases["A"].Bank.Ready || weak.Ready || clean.Capital != weak.Capital ||
            Cases.Values.Any(c => c.Outstanding != 0 || c.Bank.OfficialLoan != 0))
            throw new InvalidOperationException("仍有未了结的提款或债务。");
        // 新股东交割现款，或由同意承接的外行吸收整本账。原股东均退出。
        var result = action switch
        {
            0 => new Resolution(clean.Recapitalize(Clearing.NewMoney, true), Outside, 0),
            1 => Transfer(),
            _ => throw new InvalidOperationException("没有这份接续协议。")
        };
        if (!result.Owner.Ready ||
            result.B.Cash + result.Outside.Cash + result.InvestorCash != clean.Cash + Outside.Cash + Clearing.NewMoney ||
            result.B.Deposits + result.Outside.Deposits != clean.Deposits + Outside.Deposits ||
            result.B.RiskAssets + result.Outside.RiskAssets != clean.RiskAssets + Outside.RiskAssets)
            throw new InvalidOperationException("接续机构的经营条件不足。");
        return result;

        Resolution Transfer()
        {
            var pair = BankLedger.Assume(clean, Outside, true);
            return new(pair.Closed, pair.Acquirer, Clearing.NewMoney);
        }
    }
}

internal sealed record Resolution(BankLedger B, BankLedger Outside, decimal InvestorCash)
{
    public BankLedger Owner => B.Closed ? Outside : B;
}

/// <summary>与剧情两行独立的日常清算。只在全面管理时可主动查办，略过则由后台处理。</summary>
internal sealed record OrdinaryClearing(BankDesk Desk, bool Touched = false, BankLedger? Closed = null)
{
    internal const string Id = "seasonal";
    public BankCase Item => Desk.Cases[Id];
    public static OrdinaryClearing Open(FinanceMode mode) => new(new BankDesk().Select(mode).Register(
        new(Id, FinanceOrigin.Market, FinanceSeverity.Minor,
            new(100_000, 900_000, 0, 900_000), 130_000, 30_000, 30_000)));

    public OrdinaryClearing Assist(int amount)
    {
        if (Touched || Closed != null || amount is < 0 or > 3 || Desk.Response(Id) != FinanceResponse.Optional)
            throw new InvalidOperationException("本批普通结算已经处理。");
        return this with { Desk = Desk.Pay(Id, amount * Clearing.Wan), Touched = true };
    }

    public OrdinaryClearing Delegate(FinanceMode mode) => Closed != null ? this : this with { Desk = Desk.Select(mode) };

    public OrdinaryClearing Advance()
    {
        if (Closed != null) throw new InvalidOperationException("到期款已收。");
        // 主动办过就等回款补尾，不能在跨月时擅自追加借款。显式降档已按移交规则另外受理。
        var done = Touched ? this : Delegate(FinanceMode.Managed);
        var bank = done.Item.Bank;
        var receipt = BankLedger.Clear(new(150_000, 0, 0, 150_000), bank, 150_000, false);
        var closed = receipt.Receiver.RepayFromDeposit(150_000, 0).Assist(0, 0, done.Item.Outstanding)
            .RepayAssistance(bank.OfficialLoan);
        if (closed.Deposits != 770_000 || !closed.Ready || closed.Capital != 100_000 || closed.OfficialLoan != 0)
            throw new InvalidOperationException("普通清算未对平。");
        return done with { Closed = closed };
    }
}
