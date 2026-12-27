using Nolan.Core.Chance;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;
using static Nolan.Core.Winter.Politics.PolicyProgram;

internal static partial class Program
{
    private static void Drafting()
    {
        var plan = new DraftPlan(Bill, Draft, Motion.Supplement, 4m, 7, [PolicyIds.Mandate]);
        var docket = StartLaw().Advance(Epoch.AddDays(7));
        Throws<InvalidOperationException>(() => docket.Prepare(plan, new PolicyProgram(Rates)));
        Throws<InvalidOperationException>(() => docket.Prepare(plan with { Cost = 200m }, Commissioned));
        Check(docket.Drafts.IsEmpty && docket.Bills.IsEmpty);
        var (preparing, spent) = docket.Prepare(plan, Commissioned);
        Check(spent.Points == Commissioned.Points - 4 && preparing.Drafts[Bill].Ready == Epoch.AddDays(14));
        Throws<InvalidOperationException>(() => preparing.Prepare(plan, spent));
        Throws<InvalidOperationException>(() => preparing.Advance(Epoch.AddDays(13)).File(Bill, Draft, plan.Category));
        var ready = preparing.Advance(Epoch.AddDays(14));
        Throws<InvalidOperationException>(() => ready.File(Bill, "substitute", Motion.Ordinary));
        Check(ready.Bills.IsEmpty);
        var entered = ready.File(Bill, Draft, plan.Category);
        Check(entered.Drafts.IsEmpty && entered.Bills[Bill].Filed == Epoch.AddDays(14));
        Throws<InvalidOperationException>(() => entered.Prepare(plan, spent));
        var simple = docket.Prepare(plan with { Days = 0 }, Commissioned).Book.File(Bill, Draft, plan.Category);
        Throws<InvalidOperationException>(() => simple.OpenEmergency(false, 2));
        var meeting = simple.OpenEmergency(true, 2).Schedule(Bill);
        Check(meeting.Session is { Left: 0, Emergency: true, Regular: false });
        Check(meeting.Vote(Bill, Opening.Deputies.Keys, RoutineVotes).OpenRegular().Session is { Left: 5, Emergency: false });
    }

    private static void DelayedGuarantee()
    {
        var date = new DateOnly(1028, 11, 5);
        var docket = StartLaw().Advance(date).File(Bill, Draft, Motion.Supplement).OpenRegular().Schedule(Bill);
        var (waiting, spent) = docket.Negotiate("slow", Bill, Swing, 6, 5m, Commissioned);
        Check(waiting.House.ConfirmedSeats(Bill) == 0 && spent.Points == Commissioned.Points - 5m);
        Throws<InvalidOperationException>(() => waiting.Negotiate("also", Bill, Swing, 1, 1m, spent));
        var november = waiting.Advance(date.AddDays(5)).Vote(Bill, Opening.Deputies.Keys, BaseVotes).Advance(date.AddDays(6));
        Check(november.Bills[Bill].Stage == ActStage.Defeated && november.Offers["slow"].Outcome == OfferOutcome.TooLate);
        Check(november.House.ConfirmedSeats(Bill) == 0 && november.Bills[Bill].Record[0].Division.Yes == 22);
        var nextDay = waiting.Advance(date.AddDays(6));
        Check(nextDay.Offers["slow"].Outcome == OfferOutcome.Guaranteed && nextDay.House.ConfirmedSeats(Bill) == 1);
        Check(nextDay.Vote(Bill, Opening.Deputies.Keys, BaseVotes).Bills[Bill].Stage == ActStage.Tie);
        Throws<InvalidOperationException>(() => nextDay.Negotiate("again", Bill, Swing, 0, 0m, spent));
        var now = docket.Negotiate("fast", Bill, Swing, 0, 0m, Commissioned);
        Check(now.Book.House.ConfirmedSeats(Bill) == 1 && now.Policies.Points == Commissioned.Points);
        var replaced = ApproveAll(Election(Opening), Plain, NextIndependent).House;
        var without = waiting.WithChamber(replaced).Advance(date.AddDays(6));
        Check(without.House.ConfirmedSeats(Bill) == 0 && without.Offers["slow"].Outcome == OfferOutcome.NoRepresentative);
        var slow = docket.Negotiate("old", Bill, Swing, 130, 1m, Commissioned).Book;
        var newCase = slow.Vote(Bill, Opening.Deputies.Keys, BaseVotes).Advance(date.AddMonths(3))
            .File(Bill, "revised", Motion.Supplement).Advance(date.AddDays(130));
        Check(newCase.Offers["old"].Outcome == OfferOutcome.TooLate && newCase.House.ConfirmedSeats(Bill) == 0);
    }

    private static void SeparateSittings()
    {
        var annual = StartLaw().File(Budget, Draft, Motion.AnnualBudget).OpenRegular().Schedule(Budget);
        var (extra, cost) = annual.OpenExtra(Commissioned, SpecialCost, SpecialSize);
        var reserve = extra.File(Bill, Draft, Motion.Supplement).Schedule(Bill);
        var all = reserve.OpenEmergency(true, 1).File("notice", Draft, Motion.Ordinary).Schedule("notice");
        Check(all.Sittings.Length == 3 && all.Sittings.Select(s => s.Left).SequenceEqual([2, 1, 0]));
        Check(all.Sittings[0].Order.Single() == Budget && all.Sittings[1].Order.Single() == Bill);
        Check(cost.Points == Commissioned.Points - SpecialCost && annual.Session!.Left == 2);
        var later = all.Vote("notice", Opening.Deputies.Keys, RoutineVotes)
            .Vote(Budget, Opening.Deputies.Keys, RoutineVotes).Vote(Bill, Opening.Deputies.Keys, RoutineVotes);
        Check(later.Bills.Values.All(a => a.Stage == ActStage.Assent));
        Check(later.Advance(Epoch.AddMonths(1)).Session == null);
        Throws<InvalidOperationException>(() => later.OpenRegular());
        Throws<InvalidOperationException>(() => all.Advance(Epoch.AddMonths(1)).Vote(Bill, Opening.Deputies.Keys, RoutineVotes));
    }

    private static void ContinuousStanding()
    {
        const decimal unit = .005m;
        var initial = StartLaw();
        var casePending = initial.File(Bill, Draft, Motion.Ordinary).OpenRegular().Schedule(Bill)
            .Vote(Bill, Opening.Deputies.Keys, RoutineVotes).Assent(Bill, true);
        Check(initial.StandingEffect(80m, unit, -.05m, .08m) == .08m);
        Check(casePending.StandingEffect(80m, unit, -.05m, .08m) == .075m && casePending.Prestige == 95);
        var draft = casePending.File("other", Draft, Motion.Ordinary);
        var fee = draft.Negotiate("now", "other", Swing, 1, 10m, Commissioned).Book.Offers["now"].Paid;
        Check(fee == 10.2m);
        var later = draft.Advance(Epoch.AddDays(60));
        Check(later.Negotiate("later", "other", Swing, 1, 10m, Commissioned).Book.Offers["later"].Paid == 10m);
        Check(later.StandingEffect(80m, unit, -.05m, .08m) == .075m);
        Check(later.StandingEffect(110m, unit, -.05m, .08m) == -.05m);
        var scale = new ChanceScale([new(0, "难"), new(50, "容易")]);
        var terms = new LobbyTerms(scale, 40, 1, 1m);
        var party = new Speaker(Reform);
        Check(Opening.PreviewTalk(Bill, party, terms).Text == "难");
        var trust = Opening.AdjustTrust(Reform, 10);
        Check(trust.PreviewTalk(Bill, party, terms).Text == "容易");
        Check(trust.PreviewTalk(Bill, Swing, terms).Text == "难");
        Check(trust.Confirm(Bill, party).AdjustTrust(Reform, -20).ConfirmedSeats(Bill) == 17);
        Throws<InvalidOperationException>(() => Opening.AdjustTrust("cooperative", 1));
    }

    private static void ProlongedStress()
    {
        var shock = Commissioned.StressEvent("coal", 48);
        Check(shock.Stress == 88 && shock.TimeUnderPressure(80) == 0);
        Check(shock.StressEvent("coal", 48).Stress == 88 && shock.StressHistory.Length == 2);
        var pressure = shock.AdvanceTo(17 * Day).Delegate("granary", true).AdvanceTo(37 * Day);
        Check(pressure.Stress == 80 && pressure.TimeUnderPressure(80) == 30 * Day);
        Check(pressure.TimeUnderPressure(81) == 0);
        var relief = pressure.Delegate("food", true);
        Check(relief.TimeUnderPressure(80) == 0);
        var again = relief.StressEvent("strike", 15).AdvanceTo(40 * Day);
        Check(again.TimeUnderPressure(80) == 3 * Day && again.TimeUnderPressure(60) == 33 * Day);
        Check(again.StressEvent("recovery", -300).Stress == 0);
        var matters = new RoyalPolitics(pressure, StartLaw(), new ChanceSession(1).Capture(), CityCouncils);
        Check(!matters.CanDeclareSoleParty(true, true) && !matters.Dissolved);
        var plan = matters.Found(FoundingPlan.Consider);
        Check(plan.CanDeclareSoleParty(plan.Program.TimeUnderPressure(80) >= 30 * Day, false));
        Check(!plan.Dissolved && !plan.ChapterClosed && plan.Princess == ExecutivePower.DelegatedChair);
        Throws<InvalidOperationException>(() => plan.DeclareSoleParty(true, false, false));
    }

    private static void OpeningGuarantee()
    {
        var regular = Dual.AdvanceTo(8 * Day).EnsureCore(OpenWorks, true);
        Check(regular.Completed[PolicyIds.Works] == 8 * Day && regular.Primary?.Focus == OpenBank);
        Check(regular.Primary?.CompletedDays == .5m && regular.Secondary == null);
        var forced = Commissioned.Start(Storage).Start(Shipping).EnsureCore(OpenBank).EnsureCore(OpenBank)
            .AdvanceTo(10 * Day);
        Check(forced.Forced?.CompletedDays == 3 && forced.Secondary?.CompletedDays == 1.5m);
        var now = forced.EnsureCore(OpenBank, true);
        Check(now.Forced == null && now.Primary == forced.Primary && now.Secondary == forced.Secondary);
        Check(now.Completed[PolicyIds.Bank] == now.Minute && now.EnsureCore(OpenBank, true) == now);
        var frozen = forced.TakeOver(Relief, Urgency.RequiredStory);
        Throws<InvalidOperationException>(() => frozen.EnsureCore(OpenBank, true));
    }
}
