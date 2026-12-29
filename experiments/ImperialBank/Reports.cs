using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;

namespace ImperialBank;

/// <summary>只把每位收件人可以看到的回执发给对应窗口。隐藏信息不进页面、提示或历史列表。</summary>
internal static class Reports
{
    static decimal Pay(City city) => city.Sectors.Single(c => c.Branch == Industry.HouseholdServices).TemporaryPay;
    static object Month(State s)
    {
        var mill = s.At("铎林");
        var town = s.At("白榆");
        return new
        {
            s.Month, s.Real, s.Nominal, s.Cost, s.Received, s.Spending, s.Interest,
            s.FreeCash, s.Restricted, s.Treasury.Principal, s.Treasury.Limit, s.Treasury.Budget, s.Treasury.Credit,
            s.Treasury.Payable, s.Work, s.Gap, s.UnservedTons, s.Optional, s.Relief.Claimed,
            shortage = s.Cities.Sum(x => x.MissingGoods), days = mill.TempDays, whiteElm = Pay(town),
            sectors = s.Cities.SelectMany(x => x.Sectors).GroupBy(q => (int)q.Branch <= 3 ? 0 : (int)q.Branch <= 9 ? 1 : 2)
                .OrderBy(x => x.Key).Select(g => g.Sum(q => q.Value))
        };
    }

    static object CityReport(City c) => new
    {
        c.Name, c.Real, c.Nominal, c.Jobs, c.Seeking, c.Cost, c.NewTaxes, c.TaxesPaid, c.TaxDue,
        c.MissingGoods, c.ShortOfCash, c.WorkingDays, c.SectorPay, c.Purse.Cash, c.Purse.Principal, c.Purse.Limit
    };

    static object Balances(BankLedger b) => new
    {
        b.Cash, recoverable = b.Loans - b.Impairment, b.Deposits, b.OfficialLoan, b.Capital, b.LiquidFloor,
        capitalFloor = Settlement.Post(.08m * b.RiskAssets), b.Ready, b.Closed
    };

    static decimal[] Paid(BankCase c) => [c.ResidentsPaid, c.WagesPaid, c.BusinessPaid];

    static object[] Statements(Campaign g) => Clearing.Ids.Select(id =>
    {
        var opening = Clearing.Original(id, g.Warrant);
        var issued = g.Run?.First.Cases[id];
        var close = g.Run?.Current.Cases[id];
        var morning = g.Settlement?.Cases[id];
        return (object)new
        {
            id, opening = Balances(opening.Bank), opening.Withdrawals, opening.Collateral, opening.AuthorizedFacility,
            due = new[] { opening.ResidentsDue, opening.WagesDue, opening.BusinessDue },
            first = issued == null ? null : Paid(issued),
            initialDebt = issued?.Bank.OfficialLoan, delegated = g.Run?.Delegated(id),
            paid = close == null ? null : Paid(close), close?.Outstanding,
            unused = close?.AuthorizedFacility, collateralLeft = close?.Collateral,
            sameDay = close == null ? null : Balances(close.Bank),
            morning = morning == null ? null : Balances(morning.Bank),
            final = morning == null ? null : Paid(morning),
            recovered = morning == null ? (int?)null : Clearing.Demand
        };
    }).ToArray();

    static object Terms(Refinancing note) => new
    {
        note.Policy, note.Quote, note.Accepted, note.CashPrincipal, note.Cash, note.Interest, note.NewInterest,
        note.OldInterest, oldRate = note.Existing.AnnualRate, oldPrincipal = note.Existing.Principal,
        due = Refinancing.Due, opening = Refinancing.OpeningCash
    };

    public static object Preview(Campaign g, Order command)
    {
        var next = g.Do(command);
        return command.Act switch
        {
            "pay" => new { banks = Statements(next), next.Run!.Borrowed, next.Run.Unpaid, next.Run.BlockedSales },
            // 只交付已报价且具备承购书的合同测算和用途，不交付试算分支的未来月报。
            "plan" => new { budget = next.Budget, terms = Terms(next.Contract!) },
            "delegate" => new
            {
                extra = next.Stage == Phase.Receipts ? next.Run!.Borrowed - g.Run!.Borrowed : 0,
                perBank = next.Stage == Phase.Receipts ? Clearing.Ids.Select(id =>
                    next.Run!.Delegated(id) - g.Run!.Delegated(id)).ToArray() : []
            },
            _ => throw new InvalidOperationException("本次无需试算。")
        };
    }

    public static object Sovereign(Campaign g)
    {
        if (g.Stage == Phase.Cover) return new { stage = "Cover" };
        object? banks = g.Routine ? null : Statements(g);
        object? local = g.Mode == FinanceMode.Manual && g.Local is { } spot ?
            new { spot.Touched, spot.Item.Outstanding, spot.Item.Bank.OfficialLoan, closed = spot.Closed != null } : null;
        object? close = g.Exit == null ? null : new
        {
            taken = g.Exit.B.Closed, owner = Balances(g.Exit.Owner),
            investor = Clearing.NewMoney - g.Exit.InvestorCash,
            priorBuyer = g.Exit.B.Closed ? Balances(g.Settlement!.Outside) : null
        };
        object? shops = g.Shops == null ? null : new
        {
            g.Shops.Held, g.Shops.Sales, g.Shops.Frozen, g.Shops.EarlierPay,
            report = g.Stage == Phase.Aftermath ? new { g.Shops.FollowingPay, g.Shops.FollowingDays } : null
        };
        return new
        {
            stage = g.Stage.ToString(), mode = (int)g.Mode, g.Routine, g.Warrant,
            banks, priority = g.Run?.Current.Cases["A"].Priority, g.Run?.Borrowed, g.Run?.BlockedSales,
            g.Run?.Unpaid, close, shops, local, g.Budget, terms = g.Contract == null ? null : Terms(g.Contract),
            months = g.Months.Select(Month).ToArray(),
            cities = g.Months[^1].Cities.Select(CityReport).ToArray()
        };
    }

    public static object Recipient(Campaign g, Audience role)
    {
        if (g.Run == null || role == Audience.Sovereign) throw new InvalidOperationException("尚无回执。");
        var before = g.Run.Current.Cases["A"];
        var actual = g.Settlement?.Cases["A"] ?? before;
        var paid = actual.WagesPaid;
        var first = before.WagesPaid;
        var sample = HouseholdDistribution(paid);
        return role switch
        {
            Audience.Office => new
            {
                recipient = "伊蕾娜", role = "office", reply = g.Reply, canAnswer = g.Stage == Phase.Receipts,
                direction = (int)before.Priority!, awaiting = g.Settlement == null ? g.Run.Unpaid : 0,
                total = 2 * Clearing.Demand, settled = g.Settlement != null
            },
            Audience.Union => new
            {
                recipient = "卡拉", role = "union", due = before.WagesDue, received = paid, first,
                workers = 5000, settled = g.Settlement != null
            },
            Audience.Household => new
            {
                recipient = "白榆的一户工人", role = "home", due = 20, received = sample,
                first = HouseholdDistribution(first), rent = 8, settled = g.Settlement != null
            },
            _ => throw new InvalidOperationException("收件人有误。")
        };
    }

    public static decimal HouseholdDistribution(decimal wage)
    {
        // 甲行的独立批次有五千份等额工资单，已经包含在该行十万存款中。
        var share = wage / 5000;
        if (Settlement.Post(share) != share) throw new InvalidOperationException("工资单无法按赫勒分配。");
        return share;
    }
}
