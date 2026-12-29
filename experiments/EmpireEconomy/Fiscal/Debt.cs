using Nolan.Core.Winter.Economy;

namespace Nolan.EmpireEconomy;

public sealed partial class FiscalModule
{
    // 按合同累计应计额取偶，再减已入账额。只汇总同月实付计划，不混用不同合同的舍入尾数。
    private static void Issue(Fund g, int due, decimal principal, decimal rate)
    {
        if (principal == 0) return;
        int start = g.B.Month;
        if (due <= start) throw new ArgumentOutOfRangeException(nameof(due));
        decimal posted = 0;
        for (int m = start + 1; m <= due; m++)
        {
            decimal cumulative = Round(principal * rate * (m - start) / 12);
            g[$"Coupon.{m}"] += cumulative - posted;
            posted = cumulative;
        }
        g[$"Face.{due}"] += principal;
        g["Performing"] += principal;
    }

    private static void StartDebt(Fund g)
    {
        if (g.City == null)
        {
            var split = Divide(g.Debt, 50, 90, 60);
            Issue(g, 12, split[0], .05m);
            Issue(g, 36, split[1], .05m);
            Issue(g, 84, split[2], .05m);
        }
        else
        {
            // 地方存量分四批，次年以后才到期，错开不同城市的兑付月。
            var amounts = Divide(g.Debt, 1, 1, 1, 1);
            for (int i = 0; i < amounts.Length; i++)
                Issue(g, 25 + g.City.Id % 12 + i * 18, amounts[i], .05m);
        }
    }

    private static void Service(Fund g)
    {
        int t = g.B.Month;
        if (g["Performing"] + g["PrincipalDue"] != g.Debt || g.Free < 0)
            throw new InvalidOperationException($"期初债务或专款不符，{g.Account}。");
        g["StartCash"] = g.Cash;
        g["StartDebt"] = g.Debt;

        // 月初旧债先计一期息，月中实借从下月起息。到期未还的本金仍占债限，不再计罚息。
        decimal accrued = g[$"Coupon.{t}"];
        g.Remove($"Coupon.{t}");
        g["Accrued"] = accrued;
        decimal matured = g[$"Face.{t}"];
        if (matured > 0)
        {
            g["Performing"] -= matured;
            g.Remove($"Face.{t}");
        }
        decimal oldInterest = g["InterestDue"], oldPrincipal = g["PrincipalDue"];
        g["Matured"] = matured;
        g["PrincipalDue"] += matured;
        g["InterestDue"] += accrued;
        // 先清以前月份的欠息及本金。当月息不能挤掉本已够付的上期本金。
        decimal interestRoom = Math.Max(oldInterest, g.Free - oldPrincipal);
        decimal interest = g.B.Pay(g.Account, Acct.Bank, Math.Min(g.Free, Math.Min(interestRoom, g["InterestDue"])), "公债付息");
        g["InterestDue"] -= interest;
        decimal principal = g.B.Pay(g.Account, Acct.Bank, Math.Min(g.Free, g["PrincipalDue"]), "公债还本");
        g["PrincipalDue"] -= principal;
        g["PastGrace"] = Math.Max(0, oldPrincipal - principal) + Math.Max(0, oldInterest - interest);
        g["InterestPaid"] = interest;
        g["PrincipalPaid"] = principal;
        g["InterestYtd"] += interest;
        g["SpentYtd"] += interest;
        if (g.City is { } town)
        {
            town.LocalInterest = interest;
            town.LocalPrincipal = principal;
            town.LocalDebt -= principal;
        }
        else
        {
            g.B.State.Interest = interest;
            g.B.State.Principal = principal;
            g.B.State.PublicDebt -= principal;
        }
    }

    private static decimal Line(Fund g) => g.City is { } town ? Round(town.BaseRevenue * .05m) : 400_000m;

    private static decimal SetAside(Fund g)
    {
        // 月末留足旧欠、下期实际利息（包括本月实借和计息尾差），未来一季到期本金分三步备付。
        int t = g.B.Month;
        decimal coupon = g[$"Coupon.{t + 1}"];
        decimal reserve = g[$"Face.{t + 1}"] + Round((2 * g[$"Face.{t + 2}"] + g[$"Face.{t + 3}"]) / 3);
        return g["PrincipalDue"] + g["InterestDue"] + reserve + coupon;
    }

    private static void RequestLoan(Fund g)
    {
        // 预计税入仅用于缩小申请。BankOpen 不放款就没有现金和新本金。
        decimal forecast = g.City is { } town
            ? Round(town.LastRevenue / 12)
            : MonthPart(1_050_500m, g.B.Calendar) + g.B.Cities.Sum(c => new Fund(g.B, c)["Call"]);
        decimal bill = g["Planned"] + g["Call"] + SetAside(g);
        decimal shortfall = Math.Max(0, bill - forecast - g.Free - Math.Min(g["Restricted"], g["SocialPlan"]));
        decimal headroom = Math.Max(0, g.Limit - g.Debt);
        decimal ratio = (CreditStanding)g["Grade"] switch
        {
            CreditStanding.Normal => 1m, CreditStanding.Strained => .75m,
            CreditStanding.HighRisk => .35m, _ => 0
        };
        // 置换已还旧债也要求实际认购。代偿、授信、到期欠款本身均不给账户添钱。
        decimal offer = Round((Line(g) + g["PrincipalPaid"]) * ratio);
        decimal request = Zero(Math.Min(shortfall, Math.Min(headroom, offer)));
        if (g.City is { } city) city.LocalBorrowNeed = request;
        else g.B.State.BorrowNeed = request;
        g["FundingGap"] = shortfall;
    }

    private static void AcceptLoan(Fund g)
    {
        if (g.Borrowed < 0 || g.Borrowed > g.Need || g.Debt != g["StartDebt"] - g["PrincipalPaid"] + g.Borrowed ||
            g.Cash != g["StartCash"] - g["PrincipalPaid"] - g["InterestPaid"] + g.Borrowed ||
            g.Borrowed > 0 && g.Debt > g.Limit)
            throw new InvalidOperationException($"银行拨款与财政本金不符，{g.Account}。");

        var review = new CreditReview((CreditStanding)g["Grade"]);
        decimal policy = g.B.State.Rate;
        var rate = review.Rate(g.City == null ? Borrower.Central : Borrower.Municipal, Maturity.Short, policy);
        g["NewRate"] = rate ?? 0;
        if (g.Borrowed > 0)
            Issue(g, g.B.Month + 12, g.Borrowed, rate ?? throw new InvalidOperationException("无报价却已放款。"));
        g["SetAside"] = SetAside(g);
        g["Unfunded"] = g["FundingGap"] - g.Borrowed;
    }

    // 仅正常化数值为零的参数；负一赫勒仍由共享核心拒绝。
    private static CreditStanding Assess(decimal available, decimal due, bool missed, bool exceptional) =>
        CreditReview.Assess(Zero(available), Zero(due), missed, exceptional);

    private static void ReviewCredit(Fund g)
    {
        // 不把当季缴款进度差直接判为公债违约。合同欠款宽限一个月，不能用新到期账单延长旧账。
        int t = g.B.Month;
        decimal due = g["InterestDue"] + g["PrincipalDue"];
        bool missed = g["PastGrace"] > 0;
        decimal service = due;
        for (int m = t + 1; m <= t + 3; m++)
            service += g[$"Face.{m}"] + g[$"Coupon.{m}"];
        decimal headroom = Math.Max(0, g.Limit - g.Debt);
        decimal available = g.Free + Math.Min(headroom, Line(g));
        var grade = Assess(available, Round(service), missed,
            due > 0 || g["OldLevy"] > 0);
        var last = new CreditReview((CreditStanding)g["Grade"], (int)g["Improving"]);
        var next = last.Update(grade, t % 3 == 0);
        g["Grade"] = (decimal)next.Grade;
        g["Improving"] = next.ImprovementQuarters;
        g["Service3"] = Round(service);
        if (next.Grade == CreditStanding.Defaulted && last.Grade != next.Grade)
            g.Note($"公债宽限后仍有欠付，{g.Account} 暂停普通新借。");
    }
}
