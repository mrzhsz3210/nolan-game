using System.Runtime.CompilerServices;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Academy;
using static Nolan.Core.Winter.Economy.WinterCalibration;
using static Nolan.Core.Winter.Economy.WinterMarket;

internal static class WinterMinuteChecks
{
    private static readonly MarketInput Market = new(Day(5), "full", "audit", true, "", "", false, "", "", false);
    private static readonly PaymentInput Bill = new(Day(9), true, 3600, "", Day(11, 10), "rush", "works", "ease", "full");

    public static void Run()
    {
        Research();
        Interest();
        foreach (int invalid in new[] { -1, DayMinutes + 1 })
        {
            Reject(() => Evaluate(Market with { DayMinute = invalid }));
            Reject(() => Payments(Bill with { DayMinute = invalid }));
        }
    }

    private static void Research()
    {
        Check(Evaluate(Market).ResearchCost == 0);
        Check(Evaluate(Market with { Day = Day(4, 30), DayMinute = DayMinutes }).ResearchCost == 0);
        Check(Evaluate(Market with { DayMinute = 1 }).ResearchCost == .03m);
        Check(Evaluate(Market with { DayMinute = 720 }).ResearchCost == 19.35m);
        Check(Evaluate(Market with { Day = Day(5, 31), DayMinute = 1439 }).ResearchCost == 1199.97m);
        Check(Evaluate(Market with { Day = Day(6), DayMinute = 720 }).ResearchCost == 1220m);

        // 逆序回查，按月独立验算，避免把前一日已取整的累计数带入下一次计费。
        foreach (var study in FieldStudies)
        for (int day = Day(8) - 1; day >= Day(5); day--)
        foreach (int minute in new[] { DayMinutes, 1439, 721, 17, 1, 0 })
        {
            var date = Epoch.AddDays(day);
            int elapsed = (date.Day - 1) * DayMinutes + minute;
            int length = DateTime.DaysInMonth(Year, date.Month) * DayMinutes;
            decimal expected = (date.Month - 5) * 1200m + decimal.Round(1200m * elapsed / length, 2);
            var view = Evaluate(Market with { Day = day, DayMinute = minute, Study = study.Id });
            var balance = Payments(Bill with { Day = day, DayMinute = minute, ResearchCost = view.ResearchCost });
            Check(view.ResearchCost == expected && balance.Paid == expected && !view.AuditBoost);
            Check(balance.Entries.Sum(line => line.Paid) == expected && balance.Cash == balance.Opening - expected);
        }
        var close = Evaluate(Market with { Day = Day(7, 31), DayMinute = DayMinutes });
        var next = Evaluate(Market with { Day = Day(8) });
        Check(close is { ResearchCost: 3600, AuditBoost: false } && next is { ResearchCost: 3600, AuditBoost: true });
        Check(close.PaidTax < next.PaidTax);
        Check(Evaluate(Market with { DayMinute = 720 }).ResearchCost == 19.35m);
    }

    private static void Interest()
    {
        var opening = Payments(Bill);
        var noon = Payments(Bill with { DayMinute = 720 });
        Check(opening.AccruedInterest == 0 && opening.Debt == 8000);
        Check(Payments(Bill with { DayMinute = 12 }).AccruedInterest == 0);
        Check(Payments(Bill with { DayMinute = 13 }).AccruedInterest == .01m);
        Check(noon.Loans is [{ Accrued: .28m }, { Accrued: .17m }] && noon.AccruedInterest == .45m);
        Check(noon.Cash == opening.Cash && noon.Entries.SequenceEqual(opening.Entries));
        Check(Payments(Bill with { Day = Day(8, 31), DayMinute = DayMinutes }).Debt == 0);

        // 每张合同各带小数余量，按占用分钟核对至年末，不能整笔相加后才取整。
        for (int day = Day(9); day <= Day(12, 31); day++)
        foreach (int minute in new[] { 0, 1, 719, 720, 1439, DayMinutes })
        {
            var date = Epoch.AddDays(day);
            int elapsed = (date.Day - 1) * DayMinutes + minute;
            int length = DateTime.DaysInMonth(Year, date.Month) * DayMinutes;
            decimal months = date.Month - 9 + (decimal)elapsed / length;
            var view = Payments(Bill with { Day = day, DayMinute = minute });
            Check(view.Loans.Length == 2 && view.Loans.All(loan => loan.Rate == 4m &&
                loan.Accrued == decimal.Round(loan.Principal * .04m * months / 12m, 2)));
            if (minute == DayMinutes)
                Check(view.Loans.SequenceEqual(Payments(Bill with { Day = day + 1 }).Loans));
        }
        var credit = Bill with { Day = Day(11, 17), OpeningReserve = 0, ConfirmedCredit = 240 };
        Check(Payments(credit with { DayMinute = DayMinutes }) is { Fare: 0, NewLoan: 0 });
        var paid = Payments(credit with { Day = Day(11, 18), DayMinute = 720 });
        Check(paid.Loans[^1] is { Principal: 240, Rate: 3.5m, Accrued: .01m });
        Check(Payments(Bill with { DayMinute = 720 }).Loans.SequenceEqual(noon.Loans));
    }

    private static void Reject(Action attempt)
    {
        try { attempt(); }
        catch (ArgumentOutOfRangeException) { return; }
        throw new InvalidOperationException("日内分钟超出范围。");
    }

    private static void Check(bool pass, [CallerArgumentExpression(nameof(pass))] string? expression = null)
    {
        if (!pass) throw new InvalidOperationException($"日内科研和借款核对失败 {expression}");
    }
}
