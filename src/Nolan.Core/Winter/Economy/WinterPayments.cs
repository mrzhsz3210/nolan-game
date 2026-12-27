using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.Settlement;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

/// <summary>
/// Day 从 1028 元旦起计。ResearchCost 为已发生的累计科研费用，FundDay 未签准取 -1。
/// Travel 只传获准办理的 post、rush 或 loan。Cleared 表示行政条件齐备，仍须等到最早拨款日。
/// OpeningReserve 与 ConfirmedCredit 专用于机动收付，均不可挪用仓场或科研额度。
/// DayMinute 为当日已过分钟。关账传 1440 只计足当日利息，不提前办理次日交易。
/// </summary>
public sealed record PaymentInput(int Day, bool Built, decimal ResearchCost, string Coal, int FundDay,
    string Travel, string BudgetPlan, string Interest, string Mode, bool Cleared = true,
    bool BudgetApproved = false, decimal OpeningReserve = 2239m, decimal ConfirmedCredit = 0m, int DayMinute = 0, int ReliefThousands = 10);

public sealed record PaymentLine(int Day, string Id, string Title, decimal Paid, decimal Borrowed,
    decimal Due, string Payer);

/// <summary>利率用百分点。计息至查询分钟，合同次年才到期，未到期利息不记为已付。</summary>
public sealed record PaymentLoan(int Day, string Id, decimal Principal, decimal Rate, decimal Accrued, Holder Holder);

/// <summary>
/// 白榆专项的累计收付视图。中央实付包含转市库款，合并时抵销内部转拨，市库补发另核。
/// NextRelief 和 NextWorks 为来年的拟列金额。YearInterest 是每借一万洛朗的一年利息报价。
/// </summary>
public sealed record PaymentView(decimal Opening, decimal Cash, decimal Reserve, decimal Research,
    decimal CentralWorks, decimal LocalWorks, decimal WorksCash, decimal WorksCredit, decimal WorksBonds,
    decimal FareLimit, decimal Fare, decimal FareDue, decimal Authorized, int TransferDay,
    decimal Transfer, decimal Due, decimal NewLoan, decimal Rate, decimal MerchantDeposit, decimal MerchantDebt,
    decimal MerchantBalance, decimal Tariff, decimal NextRelief, decimal NextWorks, bool BudgetApproved,
    PaymentLine[] Entries, PaymentLoan[] Loans)
{
    public decimal Paid => Research + CentralWorks + Fare + Transfer;
    public decimal Debt => WorksCredit + WorksBonds + NewLoan;
    public decimal Payable => FareDue + Due;
    public decimal ConsolidatedPaid => Paid - Transfer + LocalWorks;
    public decimal YearInterest => Post(10000 * Rate / 100);
    public decimal AccruedInterest => Loans.Sum(x => x.Accrued);
    public decimal MerchantCash => MerchantDeposit - MerchantDebt;
    public decimal MerchantPaid => MerchantDeposit + MerchantBalance + Tariff;
}

public static partial class WinterMarket
{
    /// <summary>
    /// 对同一笔仓场受理、课题和公文按查询时点投影，引用相同的融资及进口规则。
    /// 只对照分账，不调用 OperationSession、行政发放或全国月结，不产生第二次支付。
    /// </summary>
    public static PaymentView Payments(PaymentInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegative(input.Day);
        CheckDayMinute(input.DayMinute);
        ArgumentOutOfRangeException.ThrowIfLessThan(input.FundDay, -1);
        Amounts(input.ResearchCost, input.OpeningReserve, input.ConfirmedCredit);
        const decimal studyLimit = 3 * ResearchPerMonth;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(input.ResearchCost, studyLimit);
        int now = Math.Min(input.Day, Day(12, 31) + 1);
        var entries = new List<PaymentLine>();
        var loans = new List<PaymentLoan>();
        decimal oldRate = new CreditReview().Rate(Borrower.Central, Maturity.Short)!.Value;
        decimal policy = now >= Day(10, 23) && input.Mode == "full" && input.Interest == "ease" ? .025m : .03m;
        decimal newRate = new CreditReview().Rate(Borrower.Central, Maturity.Short, policy)!.Value;

        // 科研累计数来自同一课题的在研时间。拆回各月后，只有本月未结的部分用查询日作凭据日期。
        var studies = new PublicPurse(studyLimit, studyLimit);
        decimal remaining = input.ResearchCost;
        for (int month = 5; month <= 7 && remaining > 0 && now >= Day(month); month++)
        {
            decimal amount = Math.Min(remaining, ResearchPerMonth);
            studies = studies.Due(amount);
            entries.Add(new(Math.Min(now, Day(month + 1) - 1), $"study-{month}", "研究院冬季课题",
                amount, 0, 0, "central"));
            remaining -= amount;
        }

        // 地方配套与中央专款整笔受理。初始条件与 FinanceExample.Granary 的试演参数相同。
        var works = new JointFunding(new(12000m, 20000m, Limit: 8000m, Credit: 5000m, Placements: 3000m),
            new(10000m, 10000m));
        decimal opening = works.Central.Cash + studyLimit + input.OpeningReserve;
        decimal central = 0, local = 0;
        FundingQuote funded = default;
        if (input.Built && now >= Day(9))
        {
            central = works.Central.Budget;
            local = works.Local.Budget;
            funded = works.Central.Quote(central);
            if (!works.TryStart(central, local, true, out var started))
                throw new InvalidOperationException("Warehouse financing is incomplete.");
            works = started;
            entries.Add(new(Day(9), "works", "仓场中央款", central, funded.Borrowing, 0, "central"));
            entries.Add(new(Day(9), "matching", "白榆市库配套", local, 0, 0, "city"));
            Loan(Day(9), "works-credit", funded.Credit, oldRate, Holder.Banks);
            Loan(Day(9), "works-bond", funded.Placements, oldRate, Holder.Industry);
        }

        // 商行先付定金，尾款、关税等到港结算。关税入中央一般收入，不归白榆专项。
        decimal deposit = 0, merchantLoan = 0, balance = 0, duty = 0;
        if (input.Coal == "import" && now >= Day(9, 25))
        {
            var order = WinterDelivery.Project(WinterFreight, FinanceMode.Managed, input.Coal, "", false, default, Guard);
            deposit = order.Prepaid;
            merchantLoan = order.Borrowed;
            entries.Add(new(Day(9, 25), "coal-deposit", "进口行预付煤款", deposit, merchantLoan, 0, "merchant"));
            if (now >= Day(12, 18))
            {
                balance = order.FinalPayment;
                duty = order.Duty;
                entries.Add(new(Day(12, 18), "coal-close", "进口行结清尾款", balance, 0, 0, "merchant"));
                entries.Add(new(Day(12, 18), "coal-duty", "进口行缴关税", duty, 0, 0, "merchant"));
            }
        }

        // 御前或代办只解决授权。车费与追加分别受限，即使同用机动现款也不得借用对方的预算。
        const decimal fareCap = 240, reliefCap = 2000;
        decimal fareLimit = now >= Day(11, 6) && input.Travel is "post" or "rush" or "loan" ? fareCap : 0;
        decimal authorized = input.FundDay >= 0 && now >= input.FundDay ? reliefCap : 0;
        if (authorized > 0)
            entries.Add(new(input.FundDay, "grant-approval", "冬赈追加获准", 0, 0, 0, "central"));
        decimal backed = fareLimit==0 ? 0 : input.Mode=="auto" ? fareCap : input.Travel=="loan" ? 1m : 0;
        var reserve = new PublicPurse(input.OpeningReserve, fareLimit + authorized,
            Limit: fareCap + reliefCap, Credit: Math.Max(input.ConfirmedCredit, backed));
        decimal fare = 0, fareDue = 0;
        if (fareLimit > 0 && now >= Day(11, 18))
        {
            decimal invoice = input.Travel == "post" ? 239 : fareCap;
            (fare, fareDue) = Pay(Day(11, 18), "fare", "卷宗往返车费", invoice);
        }
        decimal transfer = 0, due = 0;
        int transferredOn = -1;
        if (authorized > 0 && input.Cleared)
        {
            int day = Math.Max(Day(12, 11), input.FundDay + 2);
            if (now >= day)
            {
                (transfer, due) = Pay(day, "relief", "冬赈转白榆市库", authorized);
                if (transfer > 0) transferredOn = day;
            }
        }

        // 明年两万机动安排只记提案及批准状态，今年不得提前支出。
        string proposed = now < Day(10, 22) ? "" : input.Mode == "auto" ? "relief" : input.BudgetPlan;
        if(proposed=="divide" && (input.Mode!="full" || input.ReliefThousands is <1 or >19))
            throw new ArgumentException("分项预算需要全面管理，资金不得超出机动额度。");
        bool budgetApproved = input.BudgetApproved && now >= Day(11) && proposed is "works" or "relief" or "divide";
        decimal nextRelief=proposed switch { "relief"=>20000m, "divide"=>1000m*input.ReliefThousands,_=>0 };
        decimal nextPost=proposed switch {"works"=>20000m,"divide"=>20000m-nextRelief,_=>0};
        var result = new PaymentView(opening, works.Central.Cash + studies.Cash + reserve.Cash, reserve.Cash,
            studyLimit - studies.Cash, central, local, funded.Cash, funded.Credit, funded.Placements,
            fareLimit, fare, fareDue, authorized, transferredOn, transfer, due, reserve.Principal, newRate * 100,
            deposit, merchantLoan, balance, duty, nextRelief, nextPost,
            budgetApproved, [.. entries.OrderBy(e => e.Day)], [.. loans]);
        if (result.Cash != opening + result.Debt - result.Paid || result.Payable != reserve.Payable ||
            loans.Sum(l => l.Principal) != result.Debt)
            throw new InvalidOperationException("Winter accounts do not reconcile.");
        return result;

        (decimal Paid, decimal Due) Pay(int day, string id, string title, decimal invoice)
        {
            var before = reserve;
            reserve = before.Due(invoice);
            decimal unpaid = reserve.Payable - before.Payable;
            decimal borrowed = reserve.Principal - before.Principal;
            entries.Add(new(day, id, title, invoice - unpaid, borrowed, unpaid, "central"));
            Loan(day, id, borrowed, newRate, Holder.Banks);
            return (invoice - unpaid, unpaid);
        }

        void Loan(int day, string id, decimal principal, decimal rate, Holder holder)
        {
            if (principal == 0) return;
            var start = Epoch.AddDays(day);
            decimal[] holdings = new decimal[6];
            holdings[(int)holder] = principal;
            var contract = new BondSeries(id, "central", "loran", Maturity.Short, principal, rate,
                start.Month - 1, start.Month + 11, [.. holdings]).Validate();
            decimal accrued = 0;
            int through = now * Academy.DayMinutes + input.DayMinute;
            for (int m = start.Month; m <= 12; m++)
            {
                int first = Day(m) * Academy.DayMinutes;
                if (through <= first) break;
                int length = DateTime.DaysInMonth(Year, m) * Academy.DayMinutes;
                int active = Math.Min(through, first + length) - Math.Max(day * Academy.DayMinutes, first);
                var interest = contract.Interest(active, length);
                accrued += interest.Posted;
                contract = contract with { InterestResidue = interest.Remainder };
            }
            loans.Add(new(day, id, principal, rate * 100, accrued, holder));
        }
    }
}
