using Nolan.Core.Winter;
using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Office.WinterOffice;

internal static partial class Program
{
    private static ElmRivalInput Dispute(int day = 2, bool closing = true, RivalStep[]? original = null)
        => new(day, closing, new(), Original: original, SealDelivered: true);
    private static readonly RivalStep Envoy = new(0, "白榆:envoy"), Deferral = new(1, "白榆:local"),
        SignedTerms = new(2, "terms"), Assent = new(2, "accept"), Counter = new(2, "counter"),
        Reject = new(2, "refuse"), Unchanged = new(2, "keep"), Split = new(2, "branch");
    private static ElmTown ElmTownOf(ElmRivalView x) => x.Board.Cities.Single(c => c.Name == "白榆");
    private static string RivalBytes(ElmRivalView x) => System.Text.Json.JsonSerializer.Serialize(x);

    private static void RivalChangesCity()
    {
        var prior = new[] { Envoy, SignedTerms };
        var first = Rival(Dispute(), prior);
        Check(first is { Closed: true, Signed: true, Viewer: Role.Oswin, SignedDay: 2, Paid: 1, OswinSpent: 5, IlenaSpent: 4 });
        Check(first.Board is { Active: false, Points: 15, Role: "Oswin", Oswin: 11, Ilena: 6, Neutral: 3 });
        Check(ElmTownOf(first).Pie == new ElmPie(46, 35, 19));
        var second = Dispute(original: prior) with { Personal = true };
        var dayZero = Rival(second with { Day = 0, Closing = false });
        Check(dayZero.Board is { Active: true, Role: "Ilena", Points: 20 });
        Check(dayZero.Papers.Length == 1 && dayZero.Papers[0].Contains("封存令"));
        Check(dayZero.Board.Receipts.Length == 0 && dayZero.OswinSpent == 4 && dayZero.IlenaSpent == 0);
        var answer = Rival(second, Deferral);
        Check(answer is { Stage: "reply", Closed: false, Signed: false, Viewer: Role.Ilena });
        var crossed = Rival(second, Deferral, Assent);
        Check(crossed is { Closed: true, Signed: true, Forked: false, NeedsReview: false, Compatible: true,
            Paid: 1, OswinSpent: 5, IlenaSpent: 6 });
        Check(crossed.Board is { Oswin: 10, Ilena: 7, Neutral: 3, Points: 14 });
        Check(ElmTownOf(crossed).Pie == new ElmPie(41, 47, 12));
        Check(crossed.Board.Receipts.Single() is { Role: "Ilena", City: "白榆", Cost: 6 });
        Check(first.Papers[^1] == crossed.Papers[^1] && first.SignedDay == crossed.SignedDay);
        Check(first.History.Any(x => x.Contains("铎林")) && !crossed.History.Any(x => x.Contains("铎林")));
        Check(RivalBytes(first) == RivalBytes(Rival(Dispute(), prior)));
    }

    private static void RivalMajorChoice()
    {
        var replay = Dispute(original: [Envoy, SignedTerms]) with { Personal = true };
        var waiting = Rival(replay, Deferral, Reject);
        Check(waiting.NeedsReview && !waiting.Forked && !waiting.Closed && waiting.Paid == 0);
        Check(waiting.Choices.Select(c => c.Id).SequenceEqual(["keep", "branch"]));
        Check(waiting.Review.Any(x => x.Contains("奥斯温")) && waiting.Review.Any(x => x.Contains("卡拉")));
        var same = Rival(replay, Deferral, Reject, Unchanged);
        Check(same is { Signed: true, Forked: false, Compatible: true, Paid: 1, OswinSpent: 5 });
        var revised = Rival(replay, Deferral, Counter, Split);
        Check(revised is { Closed: true, ForkDay: 2, Viewer: Role.Ilena, Compatible: true, MustReplay: false,
            Agreement: "counter", Paid: 1, IlenaSpent: 6, OswinSpent: 5 });
        var different = Rival(replay, Deferral, Reject, Split);
        Check(different is { Closed: true, ForkDay: 2, Viewer: Role.Ilena, Signed: false, Paid: 0,
            OswinSpent: 4, IlenaSpent: 6, Compatible: false, MustReplay: true });
        Check(different.Papers.Any(x => x.Contains("封存令")) && !different.Papers.Any(x => x.Contains("双方签署")));
        Check(!Rival(replay with { Personal = false }, Reject, Split).MustReplay);
        var pending = Dispute(original: [Envoy, new(2, "ask")]);
        Check(Rival(pending, Deferral, Counter) is { Agreement: "counter", Closed: true, Forked: false });
        var denied = Rival(pending, Counter);
        Check(denied is { Stage: "reply", Signed: false } && !denied.Choices.Any(x => x.Id == "counter"));
        Check(Rival(pending, Counter, Reject) is { Closed: true, Signed: false, Forked: false, Paid: 0 });
        Check(Rival(pending, Assent) is { Closed: true, Signed: true, Forked: false });
        Throws<ArgumentException>(() => Rival(replay, Deferral, Reject, Assent));
        Throws<ArgumentException>(() => Rival(replay, Deferral, Assent, Split));
        Throws<ArgumentException>(() => Rival(pending, Counter, Counter));
    }

    private static void RivalStyles()
    {
        var source = Dispute(60, false);
        var starts = Enumerable.Range(0, 3).Select(i => Rival(source with { Day = 0, Style = i }, Envoy)).ToArray();
        Check(starts.Select(RivalBytes).Distinct().Count() == 1);
        var styles = Enumerable.Range(0, 3).Select(i => Rival(source with { Style = i }, Envoy)).ToArray();
        Check(styles.All(x => x.Round > 0 && x.IlenaSpent is > 0 and <= 20 && x.OswinSpent == 4));
        Check(styles[0].IlenaSpent < styles[1].IlenaSpent && styles[1].IlenaSpent < styles[2].IlenaSpent);
        var first = Rival(source with { Day = 1, Style = 2 }, Envoy);
        Check(ElmTownOf(first).Lead == "Ilena" && first.IlenaSpent == 6);
        var loss = Rival(source with { Day = 1, Style = 2, Events = [new(1, "System", "洛维恩", "stripped")] }, Envoy);
        Check(!loss.Board.IlenaHasOffice && loss.IlenaSpent == 4 && !loss.History.Any(s => s.Contains("缓征")));
        var poor = Rival(source with { Start = new(IlenaPoints: 3), Style = 2 }, Envoy);
        Check(poor.IlenaSpent == 0 && poor.Round == 0);
        var poorCrown = Dispute() with { Start = new(OswinPoints: 4) };
        Check(Rival(poorCrown, Envoy).Choices.Single().Id == "ask");
        Throws<ArgumentException>(() => Rival(poorCrown, Envoy, SignedTerms));
        Check(!Rival(source with { Day = 0 }, Envoy).Choices.Any(c => c.Id == "白榆:draw"));
        Throws<ArgumentException>(() => Rival(source, Envoy, new RivalStep(6, "白榆:draw")));
    }

    private static void RivalSubstitution()
    {
        var local = new RivalStep(7, "白榆:local");
        var crown = Dispute(14);
        var first = Rival(crown, Envoy, local, new(14, "terms"));
        Check(first.OswinSpent == 10 + first.Paid && first.Substitutions.Length == 0);
        var history = Dispute(14, original: [Envoy, local, new(14, "terms")]);
        var returnVisit = Rival(history, Deferral, new(14, "accept"));
        Check(returnVisit.Substitutions.Single().Contains("改派代表"));
        Check(returnVisit.OswinSpent == 8 + first.Paid && returnVisit.Compatible && !returnVisit.Forked);
        var again = history with { Original = [Envoy, local, new(8, "白榆:envoy"), new(14, "terms")] };
        var preserve = Rival(again, Deferral, new(14, "accept"));
        Check(!preserve.Substitutions.Single().Contains("改派代表"));
        Check(preserve.History.Any(x => x.Contains("第 8 日") && x.Contains("御前代表抵达")));
        Check(preserve.OswinSpent == 8 + preserve.Paid);

        // 改选后中立者恰好用尽。代表依旧抵达、付费，不能再转出支持。
        var noSource = Dispute(2, original: [new(0, "白榆:local"), new(1, "白榆:envoy"), SignedTerms]) with
            { Events = [new(1, "System", "白榆", "oswin")] };
        var empty = Rival(noSource, new(0, "白榆:local"), Envoy, Assent);
        Check(ElmTownOf(empty).Pie == new ElmPie(50, 50, 0) && ElmTownOf(empty).Lead == "Neutral");
        Check(empty.OswinSpent == 10 + empty.Paid && empty.Substitutions.Length == 0);
        Check(ElmTownOf(empty).Description.Contains("御前代表已到访"));
    }

    private static void RivalOutcomes()
    {
        var source = Dispute(original: [Envoy, SignedTerms]) with { Personal = true };
        var original = Rival(Dispute(), Envoy, SignedTerms);
        var newer = Rival(source, Deferral, Counter, Split);
        var resign = WinterTransfer.Read(WinterTransfer.Original, WinterTransfer.Time(21));
        var oldResult = original.Assess(resign, false);
        var result = newer.Assess(resign, true);
        Check(oldResult is { Both: true, KeepOswinRecord: true, KeepIlenaRecord: false, Ruptured: true });
        Check(result is { Both: true, KeepOswinRecord: true, KeepIlenaRecord: true, Ruptured: true });
        Check(result.Effective == oldResult.Effective && result.Effective == WinterTransfer.Time(21));
        Check(!newer.Assess(WinterTransfer.Read(WinterTransfer.Original, WinterTransfer.Time(20, 50)), true).Both);
        var refused = Rival(source, Reject, Split).Assess(resign, true);
        Check(refused is { KeepOswinRecord: false, KeepIlenaRecord: true, Both: false, IlenaGoal: true });
        var late = WinterTransfer.Read(WinterTransfer.Original with { Late = true }, WinterTransfer.Time(21, 10));
        Check(newer.Assess(late, true).Effective == WinterTransfer.Time(21, 10));
        var powerless = Rival(source with { Start = new(IlenaHasOffice: false) }, Assent);
        Check(powerless.Assess(resign, true) is { IlenaGoal: false, KeepIlenaRecord: false, Both: false });
        var majority = Rival(source with { Start = new(IlenaHasOffice: false) },
            new(1, "施泰因布吕克:envoy"), new(1, "叙德代希:envoy"), new(1, "基弗瑙:envoy"),
            new(1, "艾森格拉特:envoy"), new(1, "萨尔茨里特:envoy"), Assent);
        Check(majority.Board.Ilena > majority.Board.Oswin && majority.IlenaSpent == 20);
        Check(majority.Assess(resign, true) is { IlenaGoal: false, KeepIlenaRecord: false, Both: false });
        var proxy = Rival(source with { Personal = false }, Assent);
        Check(!proxy.Assess(resign, true).KeepOswinRecord);
        Throws<InvalidOperationException>(() => Rival(source).Assess(resign, true));
    }
}
