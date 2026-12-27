using System.Runtime.CompilerServices;
using System.Text.Json;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.WinterCalibration;
using static Nolan.Core.Winter.Economy.WinterMarket;

public static class WinterPaymentChecks
{
    private static readonly PaymentInput Case = new(Day(12, 31) + 1, true, 3600, "import",
        Day(11, 10), "rush", "works", "ease", "full", BudgetApproved: true);

    public static void Run()
    {
        var start = Payments(Case with { Day = 0, ResearchCost = 0 });
        Check(start is { Opening: 17839, Cash: 17839, Reserve: 2239, Paid: 0, Debt: 0, Authorized: 0 });
        Check(start.Entries.Length == 0 && !start.BudgetApproved && start.NextWorks == 0 && start.NextRelief == 0);
        // 逐日采用实际课题的累计费用。月底回看时，已结月份的凭据日期和金额不随查询日改变。
        foreach (string study in new[] { "tools", "audit", "heat" })
        {
            for (int day = Day(5) - 1; day <= Day(8); day++)
            {
                var scene = Evaluate(new(day, "full", study, false, "", "", false, "", "", false));
                var at = Payments(Case with { Day = day, ResearchCost = scene.ResearchCost });
                Check(at.Research == scene.ResearchCost && at.Paid == at.Research);
                Balance(at, day);
            }
            for (int month = 5; month <= 7; month++)
            {
                int closing = Day(month + 1) - 1;
                var view = Payments(Case with { Day = closing, ResearchCost = (month - 4) * ResearchPerMonth });
                Check(view.Entries.Length == month - 4 && view.Entries.All(c => c.Paid == ResearchPerMonth));
                Check(view.Entries[^1].Day == closing && view.Research == (month - 4) * 1200);
            }
        }

        var work = Payments(Case with { Day = Day(9) });
        Check(work is { Cash: 2239, Paid: 23600, Debt: 8000, Research: 3600, CentralWorks: 20000,
            LocalWorks: 10000, WorksCash: 12000, WorksCredit: 5000, WorksBonds: 3000, AccruedInterest: 0 });
        Check(work.Loans.Length == 2 && work.Loans.All(x => x.Rate == 4));
        var skip = Payments(Case with { Built = false });
        Check(skip is { Cash: 12000, Reserve: 0, Debt: 0, CentralWorks: 0, LocalWorks: 0, Transfer: 1999 });
        Check(skip.Loans.Length == 0 && skip.AccruedInterest == 0);

        // 进口行授信与国库授信各有债务人。预付时没有到岸关税，结清后关税也不流入专项。
        var beforeContract = Payments(Case with { Day = Day(9, 24) });
        var deposit = Payments(Case with { Day = Day(9, 25) });
        Check(beforeContract.MerchantPaid == 0 && deposit is { MerchantDeposit: 60000, MerchantCash: 40000,
            MerchantDebt: 20000, MerchantBalance: 0, Tariff: 0 });
        Check(deposit.Debt == beforeContract.Debt && deposit.Paid == beforeContract.Paid);
        var cargo = Payments(Case with { Day = Day(12, 18) });
        Check(cargo is { MerchantPaid: 105000, MerchantBalance: 40000, Tariff: 5000, Debt: 8000 });
        Check(Payments(Case with { Day = Day(12, 17) }).Tariff == 0);
        Check(Payments(Case with { Coal = "rail" }).MerchantPaid == 0);
        Check(Payments(Case with { Coal = "wait" }).Transfer == cargo.Transfer);

        var signed = Payments(Case with { Day = Day(11, 10) });
        Check(signed is { Authorized: 2000, Transfer: 0, TransferDay: -1, Due: 0, Reserve: 2239 });
        Check(Payments(Case with { Day = Day(11, 9) }).Authorized == 0);
        Check(Payments(Case with { FundDay = -1 }) is { Authorized: 0, Transfer: 0, Due: 0, Reserve: 1999 });
        Check(Payments(Case with { Cleared = false }) is { Authorized: 2000, Transfer: 0, TransferDay: -1, Due: 0 });
        Check(Payments(Case with { Day = Day(11, 17) }) is { Fare: 0, FareDue: 0, Reserve: 2239 });
        Check(Payments(Case with { Day = Day(11, 18) }) is { Fare: 240, FareDue: 0, Reserve: 1999 });
        Check(Payments(Case with { Day = Day(12, 10) }) is { Transfer: 0, Due: 0 });
        Check(Payments(Case with { Day = Day(12, 11) }).TransferDay == Day(12, 11));
        Check(Payments(Case with { Day = Day(12, 11), FundDay = Day(12, 10) }).TransferDay == -1);
        Check(Payments(Case with { FundDay = Day(12, 10) }).TransferDay == Day(12, 12));

        var urgent = Payments(Case);
        var ordinary = Payments(Case with { Travel = "post" });
        var backed = Payments(Case with { Travel = "loan" });
        Check(Payments(Case with {Travel="loan",OpeningReserve=2238m}) is {Transfer:1999m,Due:1m,NewLoan:1m});
        Check(Payments(Case with {Travel="loan",FundDay=-1}) is {NewLoan:0m});
        Check(urgent is { FareLimit: 240, Fare: 240, Transfer: 1999, Due: 1, Debt: 8000,
            Paid: 25839, ConsolidatedPaid: 33840, Cash: 0, AccruedInterest: 106.67m });
        Check(ordinary is { FareLimit: 240, Fare: 239, Transfer: 2000, Due: 0, NewLoan: 0, Cash: 0 });
        Check(backed is { Fare: 240, Transfer: 2000, Due: 0, NewLoan: 1, Debt: 8001, Cash: 0 });
        Check(decimal.Floor(urgent.Transfer / 10) == 199 && decimal.Floor(backed.Transfer / 10) == 200);
        Check(Payments(Case with { Mode = "auto", Interest = "", BudgetPlan = "" }) is
            { Transfer: 2000, Due: 0, NextRelief: 20000, NextWorks: 0, NewLoan: 1 });
        Check(Payments(Case with { ConfirmedCredit = .99m }) is { Transfer: 1999.99m, Due: .01m, NewLoan: .99m });
        Check(Payments(Case with { OpeningReserve = 120 }) is { Fare: 120, FareDue: 120,
            Transfer: 0, TransferDay: -1, Due: 2000, Payable: 2120 });
        foreach (string closed in new[] { "", "skip", "none", "denied" })
            Check(Payments(Case with { Travel = closed }) is { Fare: 0, FareLimit: 0, Reserve: 239, Transfer: 2000 });

        // 政策调整只改新报价。旧工程合同按签约利率计息，新确认的借款只从提款日计息。
        var maintained = Payments(Case with { Travel = "loan", Interest = "hold", BudgetPlan = "relief" });
        Check(backed is { Rate: 3.5m, YearInterest: 350, NextWorks: 20000, NextRelief: 0, BudgetApproved: true });
        Check(maintained is { Rate: 4, YearInterest: 400, NextWorks: 0, NextRelief: 20000 });
        Check(backed.Loans.Take(2).SequenceEqual(maintained.Loans.Take(2)));
        Check(backed.Loans[^1].Rate == 3.5m && maintained.Loans[^1].Rate == 4m);
        Check(backed.Loans[^1].Day == Day(12, 11));
        Check(Payments(Case with { Day = Day(10, 22) }) is { Rate: 4, NextWorks: 20000, BudgetApproved: false });
        Check(Payments(Case with { Day = Day(10, 23) }).Rate == 3.5m);
        Check(Payments(Case with { Mode = "assisted" }).Rate == 4m);
        Check(Payments(Case with { Mode = "auto" }).Rate == 4m);
        Check(Payments(Case with { BudgetApproved = false }).Cash == urgent.Cash);
        Check(Payments(Case with { BudgetPlan = "relief" }).Transfer == urgent.Transfer);

        // 将整笔支出按日期和付款人追到来源。重放、改变查询次序或修改展示数组不产生新的凭据。
        foreach (int day in new[] { Day(8), Day(9), Day(10, 23), Day(11, 18), Day(12, 11), Day(12, 12), Case.Day })
        foreach (string option in new[] { "", "post", "rush", "loan" })
        foreach (string mode in new[] { "auto", "assisted", "full" })
        foreach (decimal cash in new[] { 0, 119.99m, 239, 1999, 2239, 2240, 9000 })
        foreach (int signature in new[] { -1, Day(11, 10), Day(12, 10) })
        {
            var view = Payments(Case with { Day = day, Travel = option, Mode = mode, OpeningReserve = cash,
                FundDay = signature, Interest = mode == "full" ? "ease" : "" });
            Balance(view, day);
        }
        string saved = JsonSerializer.Serialize(urgent);
        urgent.Entries[0] = urgent.Entries[^1];
        urgent.Loans[0] = urgent.Loans[^1];
        Check(JsonSerializer.Serialize(Payments(Case)) == saved);
        Reject(Case with { OpeningReserve = -1 });
        Reject(Case with { ConfirmedCredit = .001m });
        Reject(Case with { ResearchCost = 3600.01m });
        Reject(Case with { FundDay = -2 });
    }

    private static void Balance(PaymentView view, int through)
    {
        Check(view.Entries.Select(e => e.Id).Distinct().Count() == view.Entries.Length);
        Check(view.Entries.All(e => e.Day <= through && e.Paid >= 0 && e.Borrowed >= 0 && e.Due >= 0));
        Check(view.Entries.SequenceEqual(view.Entries.OrderBy(e => e.Day)));
        var central = view.Entries.Where(e => e.Payer == "central").ToArray();
        Check(central.Sum(e => e.Paid) == view.Paid && central.Sum(e => e.Due) == view.Payable);
        Check(central.Sum(e => e.Borrowed) == view.Debt && view.Loans.Sum(e => e.Principal) == view.Debt);
        Check(view.Entries.Where(e => e.Payer == "merchant").Sum(e => e.Paid) == view.MerchantPaid);
        Check(view.Entries.Where(e => e.Payer == "city").Sum(e => e.Paid) == view.LocalWorks);
        Check(view.Opening + view.Debt == view.Paid + view.Cash && view.Cash >= 0 && view.Reserve >= 0);
        Check(view.Fare + view.FareDue <= view.FareLimit && view.Transfer + view.Due <= view.Authorized);
        Check(view.TransferDay == -1 ? view.Transfer == 0 : view.Transfer > 0);
    }

    private static void Reject(PaymentInput invalid)
    {
        try { Payments(invalid); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Invalid payment input accepted.");
    }

    private static void Check(bool pass, [CallerArgumentExpression(nameof(pass))] string? expression = null)
    {
        if (!pass) throw new InvalidOperationException($"Winter payment failed: {expression}");
    }
}
