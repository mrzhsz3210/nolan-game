using System.Text.Json;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using static Nolan.Content.Winter.Economy.NationalTrial;
using static Nolan.Core.Finance.FinanceMode;

internal static partial class Program
{
    private static void RegularYear()
    {
        var trial = Baseline();
        var run = new EconomicRun(trial, Managed);
        var state = run.Open();
        Check(state.Population == 4040000 && trial.Authorized.Total == 8000000m && state.Loans.Principal == 2000000);
        decimal[] cash = [320875, 1479125, 900000];
        decimal[] welfare = [370000, 1394000, 1660000, 1660000];
        decimal yearTax = 0, yearInterest = 0, yearOutput = 0, yearRelief = 0, refinancing = 0;
        decimal lowest = decimal.MaxValue;
        string minimum = "";
        for (int month = 1; month <= 12; month++)
        {
            state = run.Next(state);
            Check(state.Month == month);
            Check(state.Treasury.Cash == cash[(month - 1) % 3]);
            Check(state.TaxThisMonth == (month % 3 == 2 ? 1737375 : 0));
            Check(state.WelfareThisMonth == (month % 3 == 2 ? welfare[(month - 1) / 3] : 0));
            Check(state.PriceIndex == 100 && state.Real == state.Nominal && state.Stability == 100);
            Check(state.Treasury.Principal == 2000000 && state.Treasury.Payable == 0);
            var low = state.Cities.MinBy(x => x.Purse.Cash)!;
            if (low.Purse.Cash < lowest)
            {
                lowest = low.Purse.Cash;
                minimum = low.Population.District.Name;
            }
            yearTax += state.TaxThisMonth;
            yearInterest += state.Interest;
            yearOutput += state.Real;
            yearRelief += state.WelfareThisMonth;
            refinancing += state.Refinanced;
        }
        Check(lowest == 59150 && minimum == "罗滕瓦尔");
        Check(yearTax == 6949500 && yearInterest == 100000 && yearRelief == 5084000 && refinancing == 500000);
        Check(yearOutput == 404000000 && state.Cities.Sum(x => x.RevenueYear) == 37310000);
        Check(state.Cities.All(x => x.Levy.Outstanding == 0 && x.Purse.Budget == 0));
    }

    private static void PaymentDelay()
    {
        var local = new EconomicRun(SpringDelay(false), Guided);
        var period = local.AdvanceThrough(local.Open(), 2);
        Check(period.Treasury.Cash == 739125 && local.Next(period).Treasury.Cash == 900000);
        var all = new EconomicRun(SpringDelay(true), Guided);
        var feb = all.AdvanceThrough(all.Open(), 2);
        var march = all.Next(feb);
        Check(feb.Treasury is { Principal: 2258250, Cash: 0, Payable: 0 });
        Check(march.Treasury is { Principal: 2000000, Cash: 899139.17m } && march.TemporaryInterest == 860.83m);
        var end = all.AdvanceThrough(march, 12);
        Check(end.ExtraInterestYtd == 860.83m && end.ContingencyDiverted == 860.83m);
        Check(end.Treasury.Budget == 0 && end.Treasury.Cash == 900000);
    }

    private static void TenYears()
    {
        foreach (var mode in Enum.GetValues<FinanceMode>())
        {
            var run = new EconomicRun(Baseline(), mode);
            var current = run.Open();
            decimal lowest = decimal.MaxValue;
            for (int month = 1; month <= 120; month++)
            {
                current = run.Next(current);
                Check(current.Population == 4040000 && current.Cities.Length == 20 && current.Real > 0);
                Check(current.Treasury is { Payable: 0, Principal: 2000000 });
                Check(current.Cities.All(x => x.Population.Employed > 0 && x.Purse.Cash >= 0 &&
                    x.Purse.Payable == 0 && x.Nominal > 0 && x.OrderRatio == 1 && x.Days > 0));
                Check(current.Risk.Phase == EmergencyPhase.Clear && current.Shortage == 0 && current.Reserve >= 0);
                lowest = Math.Min(lowest, current.Cities.Min(c => c.Purse.Cash));
                if (month % 12 == 0)
                    Check(current.Treasury.Cash == 900000 && current.Cities.Sum(x => x.Levy.Paid) == 6949500);
            }
            Check(lowest == 59150);
            Check(JsonSerializer.Serialize(current) == JsonSerializer.Serialize(run.AdvanceThrough(run.Open(), 120)));
            Console.WriteLine($"  {mode} 120 months, cash={current.Treasury.Cash:0.00}, principal={current.Treasury.Principal:0.00}, minimum city cash={lowest:0.00}");
        }
    }

    private static void QuarterlyReplay()
    {
        var run = new EconomicRun(Baseline(new Shock("coal", Hazard.Coal, 9, 2, .50m),
            new Shock("harvest", Hazard.Harvest, 4, 3, .10m)), Manual);
        var initial = run.Open();
        var current = initial;
        for (int month = 1; month <= 12; month++) current = run.Next(current);
        string expected = JsonSerializer.Serialize(current);
        foreach (int checkpoint in new[] { 0, 3, 6, 9, 12 })
        {
            var saved = run.AdvanceThrough(initial, checkpoint);
            Check(saved == run.AdvanceThrough(saved, checkpoint));
            Check(JsonSerializer.Serialize(run.AdvanceThrough(saved, 12)) == expected);
            var restored = JsonSerializer.Deserialize<EconomyPeriod>(JsonSerializer.Serialize(saved));
            Check(restored != null && JsonSerializer.Serialize(run.AdvanceThrough(restored, 12)) == expected);
        }
        Check(initial.Month == 0 && initial.Treasury.Cash == 900000);
        Throws<ArgumentOutOfRangeException>(() => run.AdvanceThrough(current, 11));
    }

    private static void MarketShocks()
    {
        var harvest = new Shock("crop", Hazard.Harvest, 4, 2, .10m);
        var late = new Shock("ship", Hazard.Coal, 9, 2, .6m);
        var order = new Shock("factory", Hazard.Orders, 9, 3, .6m, "铎林");
        var run = new Shock("run", Hazard.Banks, 9, 1, .2m);
        EconomyPeriod At(int month, FinanceMode mode, params Shock[] shocks)
        {
            var engine = new EconomicRun(Baseline(shocks), mode);
            return engine.AdvanceThrough(engine.Open(), month);
        }
        var reference = At(10, Managed);
        var shortage = At(10, Managed, harvest);
        Check(shortage.Crop.Actual == 972000 && shortage.Shortage > 0 && shortage.PriceIndex > reference.PriceIndex);
        var cold = At(9, Managed, late);
        var advance = At(9, Managed, late with { Alternative = .75m });
        Check(cold.Real < advance.Real && cold.Cities[1].WorkLoss > 0 && cold.Cities[8].WorkLoss == 0);
        var lost = At(9, Manual, order);
        Check(lost.Cities.Count(x => x.WorkLoss > 0) == 1 && lost.Cities[1].OrderRatio < 1);
        Check(At(10, Manual, order).Risk.Phase == EmergencyPhase.Coordination);
        var managed = At(9, Managed, run);
        var manual = At(9, Manual, run);
        Check(managed.BankResponse == FinanceResponse.Background && manual.BankResponse == FinanceResponse.Takeover);
        Check(managed.Real > manual.Real && At(9, Managed, late, run).Real < managed.Real);
        Check(At(9, Managed, run with { Origin = FinanceOrigin.RequiredStory }).BankResponse == FinanceResponse.Takeover);
        Check(JsonSerializer.Serialize(At(9, Managed, run, run)) == JsonSerializer.Serialize(managed));
        Throws<ArgumentException>(() => At(9, Managed, run, run with { Duration = 2 }));
    }

    private static void TaxChangeover()
    {
        var approved = new TaxAct(TaxSchedule.B, true, true, true, 1029);
        var run = new EconomicRun(Baseline() with { Reform = approved }, Manual);
        var old = run.AdvanceThrough(run.Open(), 12);
        var next = run.Next(old);
        Check(old.Cities.Sum(x => x.Levy.Due) == 6949500);
        Check(next.Cities.Sum(x => x.Levy.Due) == old.Cities.Sum(x => TaxSchedule.B.Assess(x.RevenueYear)));
        Check(old.Cities.All(x => x.Levy.Outstanding == 0) && next.Cities.All(x => x.Levy.Paid == 0));
    }

    private static void CreditAndDebt()
    {
        Check(CreditReview.Assess(0, 0, false) == CreditStanding.Normal);
        Check(CreditReview.Assess(100, 100, false) == CreditStanding.Strained);
        Check(CreditReview.Assess(99, 100, false) == CreditStanding.HighRisk);
        Check(CreditReview.Assess(500, 100, true) == CreditStanding.Defaulted);
        var review = new CreditReview(CreditStanding.HighRisk);
        var next = review.Update(CreditStanding.Normal, true);
        Check(next.Grade == CreditStanding.HighRisk && next.Update(CreditStanding.Normal, true).Grade == CreditStanding.Strained);
        Check(new CreditReview().Rate(Borrower.Municipal, Maturity.Long) == .06m);
        Check(new CreditReview(CreditStanding.Defaulted).Rate(Borrower.Business, Maturity.Short) == null);
        var series = Baseline().Loans.Series[0];
        Check(series.Cost(1.1m) == 550000 && series.Interest(15, 30).Posted == 1041.67m);
        var settled = series.Rollover(12, 100000, 300000, .07m, 24);
        Check(settled.New is { DueMonth: 36, Principal: 300000, AnnualRate: .07m });
        Check(settled.Unpaid is { Principal: 100000, AnnualRate: .05m });
        Check(settled.CashPaid == 100000 && series.Principal == 500000);
        var amended = series with { GraceMonths = 2 };
        Check(!amended.Defaulted(13, 100) && amended.Defaulted(14, 100) && amended.Defaulted(10, 100, true));
        var deal = series.Restructure(24, .20m, .035m, true, true);
        Check(deal.Revised.Principal == 400000 && deal.Losses.Sum() == 100000);
        Check(deal.Losses[(int)Holder.Banks] == 40000);
        Check(series.Restructure(24, .20m, .035m, true, false).Revised == series);
        Throws<InvalidOperationException>(() => Baseline().Loans.Close(2));
    }

    private static void CrisisPriority()
    {
        RiskHistory phase = default;
        var serious = new RiskObservation(.5m, .15m);
        var first = phase.Review(serious);
        var second = first.Review(serious);
        Check(first.Phase == EmergencyPhase.Local && second.Phase == EmergencyPhase.National);
        var calm = new RiskObservation(0, 0);
        Check(second.Review(calm).Phase == EmergencyPhase.National);
        Check(second.Review(calm).Review(calm).Phase == EmergencyPhase.Recovering);
        Check(phase.Review(new(0, 0, CityDefault: true)).Phase == EmergencyPhase.Coordination);
        Check(phase.Review(new(0, 0, SovereignDefault: true)).Phase == EmergencyPhase.National);
        var prices = new PriceCrisis().Close(.2m, false, false, false).Close(.25m, false, false, false);
        Check(!prices.Close(.21m, false, false, false).Active && prices.Close(.20m, true, false, false).Active);
        var bank = new NationalEmergency("bank", Hazard.Banks, FinanceOrigin.Market, 3, IsFinancial: true);
        var fuel = new NationalEmergency("coal", Hazard.Coal, FinanceOrigin.Market, 4);
        var story = new NationalEmergency("story", Hazard.Banks, FinanceOrigin.RequiredStory, 5, IsFinancial: true);
        var manual = FinanceParticipation.Unopened.Select(Manual);
        var managed = manual.Select(Managed);
        var queue = new EmergencyQueue(new(10, 5)).Select([bank], manual).Advance(11, true);
        Check(queue.Active == "bank" && queue.Progress["bank"] == 11);
        var interrupted = queue.Select([bank, fuel], manual).Advance(13, true).Select([story, bank, fuel], managed);
        Check(interrupted.Active == "story" && interrupted.Regular == new FocusTime(10, 5));
        var returned = interrupted.Select([fuel, bank], managed);
        Check(returned.Active == "coal" && returned.Progress["coal"] == 13);
        var regular = returned.Select([bank], managed).Advance(2, true);
        Check(regular.Active == null && regular.Regular == new FocusTime(12, 6));
        Check(interrupted.Select([story], manual, true).Active == null);
        Check(regular.Progress["bank"] == 11);
    }
}
