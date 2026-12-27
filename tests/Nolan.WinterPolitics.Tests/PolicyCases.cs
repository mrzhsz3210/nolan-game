using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.PolicyIds;
using static Nolan.Core.Winter.Politics.PolicyProgram;

internal static partial class Program
{
    private static readonly PoliticalRates Rates = new(90m, 500m, 1m, .02m, .01m, 96, 56, 8);
    private static readonly Focus Decree = new(Mandate, "授权", 7 * Day);
    private static readonly Focus OpenWorks = new(Works, "工务", 28 * Day);
    private static readonly Focus OpenBank = new(Bank, "银行", 21 * Day);
    private static readonly Focus Relief = new("relief", "冬赈", 14 * Day, true);
    private static PolicyProgram Commissioned => new PolicyProgram(Rates).Start(Decree).AdvanceTo(7 * Day);
    private static PolicyProgram Dual => Commissioned.Start(OpenWorks).Start(OpenBank);

    private static void FirstDecree()
    {
        var before = new PolicyProgram(Rates).Start(Decree).AdvanceTo(7 * Day - 1);
        Check(!before.Mandated && before.Stress == 96 && before.Primary?.Remaining == 2);
        Throws<InvalidOperationException>(() => before.Start(OpenWorks));
        Throws<InvalidOperationException>(() => before.Delegate("relief", true));
        Throws<InvalidOperationException>(() => before.Cancel(Mandate));
        Throws<InvalidOperationException>(() => before.ChangeMandate(true, true));
        var after = before.AdvanceTo(7 * Day);
        Check(after.Mandated && after.Stress == 40 && after.Primary == null);
        Throws<InvalidOperationException>(() => after.Start(Decree));
        Throws<InvalidOperationException>(() => after.Delegate("reserve", false));
        var handoff = after.Delegate("relief", true).Delegate("relief", true);
        Check(handoff.Stress == 32 && handoff.Delegated.Count == 1 && handoff.Points == after.Points);
        Check(before.Stress == 96);
    }

    private static void BankFirst()
    {
        var works = Dual.AdvanceTo(35 * Day);
        Check(works.Completed[Works] == 35 * Day && works.Primary?.Focus.Id == Bank);
        Check(works.Primary?.CompletedDays == 14 && works.Secondary == null);
        Check(works.AdvanceTo(42 * Day).Completed[Bank] == 42 * Day);
        var bank = Commissioned.Start(OpenBank).Start(OpenWorks).AdvanceTo(28 * Day);
        Check(bank.Completed[Bank] == 28 * Day && bank.Primary?.CompletedDays == 10.5m);
        Check(!bank.AdvanceTo(45 * Day).Completed.ContainsKey(Works));
        Check(bank.AdvanceTo(46 * Day).Completed[Works] == 45 * Day + Day / 2);
        var half = Commissioned.Start(new("one", "一", 1)).Start(new("two", "二", 2)).AdvanceTo(7 * Day + 1);
        Check(half.Primary?.HalfMinutes == 1 && half.AdvanceTo(7 * Day + 3).Completed["two"] == 7 * Day + 3);
    }

    private static void InterruptedWork()
    {
        var start = Dual.AdvanceTo(17 * Day);
        Check(start.Primary?.CompletedDays == 10 && start.Secondary?.CompletedDays == 5);
        var inserted = start.Insert(Relief);
        Throws<InvalidOperationException>(() => inserted.Cancel(Works));
        Check(inserted.RunningFirst?.Focus == Relief);
        var carried = inserted.AdvanceTo(31 * Day);
        Check(carried.Forced == null && carried.Primary?.CompletedDays == 10 && carried.Secondary?.CompletedDays == 12);
        var end = carried.AdvanceTo(49 * Day);
        Check(end.Completed[Works] == 49 * Day && end.Completed[Bank] == 49 * Day);
        Check(end.Points == 90 + 49 * .98m - 42 * .01m);
        var reset = start.Cancel(Bank).Start(OpenBank);
        Check(reset.Secondary?.CompletedDays == 0 && reset.Points == start.Points);
    }

    private static void Emergency()
    {
        var interrupted = Dual.AdvanceTo(17 * Day).TakeOver(Relief, Urgency.EssentialSupply);
        var restored = interrupted.AdvanceTo(31 * Day);
        Check(restored.Primary?.CompletedDays == 10 && restored.Secondary?.CompletedDays == 5);
        var end = restored.AdvanceTo(56 * Day);
        Check(end.Completed[Works] == 49 * Day && end.Completed[Bank] == 56 * Day);
        Check(end.Points == 90 + 56 * .98m - 28 * .01m);
        var waiting = interrupted.AdvanceTo(18 * Day).TakeOver(new("banking", "停兑", Day), Urgency.Other)
            .TakeOver(new("war", "紧急任务", 3 * Day), Urgency.RequiredStory)
            .TakeOver(new("flood", "洪水", Day), Urgency.RequiredStory, 19 * Day);
        Check(waiting.RunningFirst?.Focus.Id == "war" && waiting.RunningSecond == null);
        Throws<InvalidOperationException>(() => waiting.WithdrawResolvedCrisis("war"));
        var resumed = waiting.WithdrawResolvedCrisis("banking").AdvanceTo(22 * Day);
        Check(resumed.RunningFirst?.Focus.Id == "relief" && resumed.RunningFirst.CompletedDays == 1);
        Check(resumed.AdvanceTo(60 * Day).Completed[Bank] == 60 * Day);
        Check(waiting.Crises.Length == 4 && interrupted.Crises.Length == 1);
    }

    private static void DailyCosts()
    {
        var setup = Dual;
        var result = setup.AdvanceTo(42 * Day);
        Check(result.Points - setup.Points == 35m - 35 * .02m - 28 * .01m);
        Check(result.AdvanceTo(500 * Day).Points == 500m);
        var repeated = setup;
        for (long minute = 7 * Day + 121; minute < 42 * Day; minute += 121)
            repeated = repeated.AdvanceTo(minute);
        Check(repeated.AdvanceTo(42 * Day).Points == result.Points);
        Throws<InvalidOperationException>(() => setup.Spend(setup.Points + .01m));
        Throws<ArgumentOutOfRangeException>(() => setup.Spend(-1));
        var shortfall = new PolicyProgram(Rates with { InitialPoints = 0, Growth = 0 }).Start(Decree);
        Throws<InvalidOperationException>(() => shortfall.AdvanceTo(Day));
        Check(shortfall.Minute == 0 && shortfall.Primary?.HalfMinutes == 0);
    }

    private static void ExitAndRestore()
    {
        var start = Dual.AdvanceTo(17 * Day);
        Throws<InvalidOperationException>(() => start.ChangeMandate(false, false));
        var paused = start.TakeOver(Relief, Urgency.EssentialSupply).ChangeMandate(false, true).AdvanceTo(33 * Day);
        Check(paused.RunningSecond == null && paused.Secondary?.CompletedDays == 5 && paused.Primary?.CompletedDays == 12);
        var back = paused.ChangeMandate(true, true).AdvanceTo(34 * Day);
        Check(back.Secondary?.CompletedDays == 5.5m);
        Focus end = new(Abdication, "退位", Day, true);
        Throws<InvalidOperationException>(() => back.TakeOver(end, Urgency.LockedEnding));
        var final = back.OpenAbdication(true).TakeOver(end, Urgency.LockedEnding);
        Throws<InvalidOperationException>(() => final.TakeOver(Relief, Urgency.Other));
        var retired = final.AdvanceTo(36 * Day);
        Check(retired.Abdicated && retired.Primary == back.Primary && retired.Secondary == back.Secondary);
        Check(retired.RunningFirst == null && retired.RunningSecond == null);
        Check(retired.Points == back.Points + 2m - .02m);
        Throws<InvalidOperationException>(() => retired.Start(Relief, true));
    }

    private static void ClosedSecondSlot()
    {
        var store = new Focus("storage", "仓储", 70 * Day);
        var road = new Focus("road", "冬运", 40 * Day);
        var from = 42 * Day;
        var initial = Commissioned.Start(store).Start(road).AdvanceTo(from)
            .ChangeWorkByEvent(road.Id, 5 * Day / 2);
        Check(initial.Primary?.CompletedDays == 35 && initial.Secondary?.CompletedDays == 20);
        var withdrawn = initial.ChangeMandate(false, true);
        Check(withdrawn.RunningSecond == null && withdrawn.Secondary == initial.Secondary);
        Throws<InvalidOperationException>(() => withdrawn.Start(OpenBank));
        var waiting = withdrawn.AdvanceTo(from + 35 * Day - 1);
        Check(waiting.RunningFirst?.Focus == store && waiting.Secondary == initial.Secondary);
        var raised = waiting.AdvanceTo(from + 35 * Day);
        Check(raised.RunningFirst?.Focus == road && raised.Primary?.CompletedDays == 20);
        Check(!raised.Mandated && raised.Secondary == null && raised.Points == initial.Points + 35 * .98m);
        var done = raised.AdvanceTo(from + 55 * Day);
        Check(done.Completed[road.Id] == from + 55 * Day && done.Points == initial.Points + 55 * .98m);
        var restored = withdrawn.AdvanceTo(from + 10 * Day).ChangeMandate(true, true);
        Check(restored.RunningSecond == initial.Secondary && restored.Stress == initial.Stress);
        Check(restored.Points == initial.Points + 10 * .98m);
        var earlier = restored.AdvanceTo(from + 35 * Day);
        Check(earlier.RunningFirst?.CompletedDays == 32.5m && earlier.Secondary == null);
        Check(earlier.Points == initial.Points + 35 * .98m - 25 * .01m);
        Check(earlier.AdvanceTo(from + 43 * Day).Completed[road.Id] == from + 85 * Day / 2);
        var afterRaise = raised.ChangeMandate(true, true);
        Check(afterRaise.Primary == raised.Primary && afterRaise.Secondary == null);
        Throws<InvalidOperationException>(() => afterRaise.Start(road));
        var delayed = withdrawn.Insert(Relief).AdvanceTo(from + 14 * Day);
        Check(delayed.Primary == withdrawn.Primary && delayed.Secondary == withdrawn.Secondary);
        Check(delayed.AdvanceTo(from + 69 * Day).Completed[road.Id] == from + 69 * Day);
        var frozen = withdrawn.TakeOver(Relief, Urgency.EssentialSupply).AdvanceTo(from + 14 * Day);
        Check(frozen.Primary == withdrawn.Primary && frozen.Secondary == withdrawn.Secondary);
        var fixedOrder = frozen.AdvanceTo(from + 69 * Day);
        Check(fixedOrder.Completed[road.Id] == from + 69 * Day);
        Check(fixedOrder.Points == initial.Points + 69 * .98m);
    }

    private static void PolicyGates()
    {
        var initial = Commissioned;
        Throws<InvalidOperationException>(() => initial.Start(new(Prosperity, "繁荣", Day)));
        Throws<InvalidOperationException>(() => initial.Start(Relief));
        Throws<InvalidOperationException>(() => initial.Miss(Relief).Start(Relief, true));
        Throws<InvalidOperationException>(() => initial.OpenReform());
        Throws<InvalidOperationException>(() => initial.Insert(new(Horizon, "远景", Day)));
        var reminded = initial.EnsureCore(OpenBank);
        Check(reminded.Reminders.SetEquals([Bank]) && reminded.Forced == null);
        var forced = reminded.EnsureCore(OpenBank);
        Check(forced.Forced?.Focus == OpenBank && forced.Reminders.Count == 1);
        var opened = forced.AdvanceTo(28 * Day).EnsureCore(OpenWorks, true);
        Check(opened.Completed[Bank] == 28 * Day && opened.Completed[Works] == 28 * Day);
        Check(opened.EnsureCore(OpenBank, true) == opened);
        var golden = opened.Start(new(Prosperity, "繁荣", Day)).AdvanceTo(29 * Day);
        Focus vote = new(Suffrage, "改革", Day);
        Throws<InvalidOperationException>(() => golden.Start(vote));
        Check(golden.OpenReform().Start(vote).RunningFirst?.Focus == vote);
        var choose = golden.Start(new("one", "其一", Day) { Excludes = ["two"] });
        Throws<InvalidOperationException>(() => choose.Start(new("two", "其二", Day)));
        Throws<InvalidOperationException>(() => choose.AdvanceTo(30 * Day).Start(new("two", "其二", Day)));
    }
}
