using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.PolicyIds;
using static Nolan.Core.Winter.Politics.PolicyProgram;

internal static partial class Program
{
    private static void PolicyEvents()
    {
        var work = Dual.AdvanceTo(10 * Day);
        var paused = work.PauseByEvent(Bank, true).AdvanceTo(15 * Day);
        Check(paused.RunningSecond == null && paused.Secondary?.CompletedDays == 1.5m);
        Check(paused.Primary?.CompletedDays == 8 && paused.Points == work.Points + 5 * .98m);
        var again = paused.PauseByEvent(Bank, false).ChangeWorkByEvent(Bank, Day).AdvanceTo(16 * Day);
        Check(again.Secondary?.CompletedDays == 3m);
        var delayed = again.ChangeWorkByEvent(Bank, -600 * Day);
        Check(delayed.Secondary?.CompletedDays == 0);
        var early = again.PauseByEvent(Works, true).CompleteByEvent(OpenWorks);
        Check(early.Completed[Works] == 16 * Day && early.RunningFirst?.Focus == OpenBank);
        Check(early.Primary?.CompletedDays == 3 && early.Secondary == null && early.Suspended.IsEmpty);
        Check(early.CompleteByEvent(OpenWorks) == early && early.AdvanceTo(34 * Day).Completed[Bank] == 34 * Day);
        var frozen = work.TakeOver(Relief, Urgency.RequiredStory);
        Throws<InvalidOperationException>(() => frozen.CompleteByEvent(OpenWorks));
        Throws<InvalidOperationException>(() => frozen.ChangeWorkByEvent(Bank, Day));
        Throws<InvalidOperationException>(() => early.CompleteByEvent(new(PolicyIds.Horizon, "表面终点", Day)));
        var empty = new PolicyProgram(Rates);
        var historical = empty.CompleteByEvent(Decree);
        Check(historical.Mandated && historical.Stress == 40 && historical.CompleteByEvent(Decree).Stress == 40);
        var replaced = work.PauseByEvent(Works, true).Cancel(Works).Start(OpenWorks);
        Check(!replaced.Suspended.Contains(Works) && replaced.RunningSecond?.CompletedDays == 0);
        var emergency = work.Insert(Relief);
        var keepBoth = emergency.TakeOver(new("payment", "紧急支付", Day), Urgency.EssentialSupply)
            .AdvanceTo(11 * Day);
        Check(keepBoth.Forced?.CompletedDays == 0 && keepBoth.Primary == work.Primary && keepBoth.Secondary == work.Secondary);
        Check(keepBoth.AdvanceTo(12 * Day).Forced?.CompletedDays == 1);
    }

    private static void HorizonBounds()
    {
        Focus early = new("early", "前置", 100 * Day);
        Focus parallel = new("parallel", "并行", 30 * Day);
        Focus end = new(PolicyIds.Horizon, "远景", 100 * Day) { Requires = ["early", "parallel"] };
        Focus distraction = new("distraction", "可选支线", 9000 * Day);
        FastestFocus[] branch = [new(early, 2), new(parallel, 1), new(end, 1.25m, 10 * Day), new(distraction, 1)];
        var proof = PolicyHorizon.Verify(branch, end.Id, 120 * Day);
        Check(proof.ProvenUnreachable && proof.CriticalPath == 122 * Day);
        Check(!PolicyHorizon.Verify(branch, end.Id, 122 * Day).ProvenUnreachable);
        var instant = branch[0] with { MayCompleteInstantly = true };
        Check(!PolicyHorizon.Verify([instant, branch[1], branch[2]], end.Id, 120 * Day).ProvenUnreachable);
        Throws<ArgumentException>(() => PolicyHorizon.Verify([branch[2]], end.Id, 120 * Day));
        var cycle = branch[0] with { Node = early with { Requires = [end.Id] } };
        Throws<ArgumentException>(() => PolicyHorizon.Verify([cycle, branch[1], branch[2]], end.Id, 120 * Day));
        var excluded = branch[0] with { Node = early with { Excludes = [parallel.Id] } };
        Throws<ArgumentException>(() => PolicyHorizon.Verify([excluded, branch[1], branch[2]], end.Id, 120 * Day));
        var two = end with { WorkMinutes = Day };
        var workload = PolicyHorizon.Verify([new(early, 1), new(parallel with { WorkMinutes = 100 * Day }, 1), new(two, 1)],
            end.Id, 120 * Day);
        Check(workload.CriticalPath == 101 * Day && workload.BothSlots == 134 * Day && workload.ProvenUnreachable);
    }

    private static void PoliticalRatesAndPrestige()
    {
        var before = new PolicyProgram(Rates);
        var capped = before.AdjustGrowth(3, 91);
        Check(capped.Points == before.Points && capped.AdvanceTo(3 * Day).Points == 91);
        Check(before.AdjustGrowth(3, 95).AdvanceTo(Day).Points == 93);
        Check(before.AdjustGrowth(5, 50).AdvanceTo(Day).Points == 90);
        var session = StartLaw();
        Check(session.HasStanding(100) && !session.HasStanding(101));
        var honored = session.Recognize("same-bridge", 15, 110);
        Check(honored.Prestige == 110 && honored.Recognize("same-bridge", 15, 130).Prestige == 110);
        Check(honored.Advance(WinterPoliticsData.Epoch.AddYears(2)).Prestige == 110);
        var publicParty = Court().Found(FoundingPlan.Public, WinterPoliticsData.BaseVotes);
        var overrideParty = publicParty.OverrideDefeat();
        Check(publicParty.PriceOfTalk(100m) == 108m && overrideParty.PriceOfTalk(100m) == 116m);
        Check(publicParty.AdvanceTo(78 * Day).PriceOfTalk(100m) == 104m);
        Check(publicParty.AdvanceTo(108 * Day).PriceOfTalk(100m) == 100m);
    }
}
