using System.Runtime.CompilerServices;
using System.Text.Json;
using Nolan.Core.Chance;
using Nolan.Core.Timeline;

internal static class Program
{
    private static readonly ChanceId Review = new("request-A", "review");
    private static readonly ChanceId Appeal = new("request-A", "appeal");
    private static readonly ChanceId Other = new("request-B", "review");

    private static int Main()
    {
        Action[] tests =
        [
            PlayerRetryBeforeAndAfterResolution,
            ReplayAcrossCheckpoints,
            ExactThresholdAndEndpoints,
            PreviewOnlyShowsConfiguredText,
            InvalidBandsAreRejected,
            DuplicateDoesNotSettleTwice,
            InvalidRequestsLeaveNoTrace,
            SeparateInstanceAndStageIds,
            DiscardOrCommitTrial,
            TimelineStepsMatchFastForward
        ];

        int failed = 0;
        foreach (var test in tests)
        {
            try
            {
                test();
                Console.WriteLine($"PASS {test.Method.Name}");
            }
            catch (Exception error)
            {
                failed++;
                Console.Error.WriteLine($"FAIL {test.Method.Name} {error}");
            }
        }

        Console.WriteLine($"Chance tests passed {tests.Length - failed}/{tests.Length}");
        return failed == 0 ? 0 : 1;
    }

    private static void PlayerRetryBeforeAndAfterResolution()
    {
        var live = new ChanceSession(0);
        var before = live.Capture();
        Check(live.TryResolve(Review, 20m, out var first) && !first.Succeeded);
        var undelivered = live.Capture(); // 判定已完成，调度端尚未发消息。
        Check(live.TryResolve(Appeal, 50m, out var second) && !second.Succeeded);

        var early = ChanceSession.RestoreForPlayer(before, 2);
        Check(early.TryResolve(Review, 20m, out var retry) && retry.Succeeded);
        var otherRetry = ChanceSession.RestoreForPlayer(before, 3);
        Check(otherRetry.TryResolve(Review, 20m, out retry) && !retry.Succeeded); // 换种子不保证翻转成败。

        var late = ChanceSession.RestoreForPlayer(undelivered, 2);
        var replay = ChanceSession.RestoreForReplay(late.Capture());
        Check(!late.TryResolve(Review, 20m, out var saved) && saved == first);
        Check(late.TryResolve(Appeal, 50m, out var changed) && changed.Succeeded);
        Check(replay.TryResolve(Appeal, 50m, out var repeated) && repeated == changed);
        Check(replay.Capture().Results[Review] == first && replay.Capture().Seed == 2);

        var again = ChanceSession.RestoreForPlayer(late.Capture(), 0);
        Check(!again.TryResolve(Review, 20m, out saved) && saved == first);
        Check(!again.TryResolve(Appeal, 50m, out saved) && saved == changed);
        Check(before.Results.IsEmpty && undelivered.Results.Count == 1);
        Check(live.Capture().Results[Appeal] == second);
    }

    private static void ReplayAcrossCheckpoints()
    {
        var live = new ChanceSession(ulong.MaxValue);
        Check(live.TryResolve(Review, 22.2m, out var first));
        var replay = ChanceSession.RestoreForReplay(live.Capture());
        var fresh = new ChanceSession(ulong.MaxValue);
        Check(fresh.TryResolve(Review, 22.2m, out var copy) && copy == first);
        for (int i = 0; i < 100; i++)
        {
            var id = new ChanceId($"batch-{i}", "check");
            Check(live.TryResolve(id, 45.5m, out var expected));
            Check(replay.TryResolve(id, 45.5m, out var actual) && actual == expected);
            Check(fresh.TryResolve(id, 45.5m, out actual) && actual == expected);
            replay = ChanceSession.RestoreForReplay(replay.Capture());
        }
        Check(replay.Capture().Results.Count == 101);
    }

    private static void ExactThresholdAndEndpoints()
    {
        // 固定样本的百分值，比较到 decimal 的最后一位。相等时失败。
        const decimal draw = 3.1307629448085937089190356854m;
        Check(!Run(draw - 1e-28m));
        Check(!Run(draw));
        Check(Run(draw + 1e-28m));
        Check(!Run(0m) && Run(100m));
        Check(!Run(1e-28m) && Run(99.99999999999999999999999999m));

        static bool Run(decimal percent)
        {
            var session = new ChanceSession(1);
            Check(session.TryResolve(Review, percent, out var result));
            Check(result.SuccessPercent == percent);
            return result.Succeeded;
        }
    }

    private static void PreviewOnlyShowsConfiguredText()
    {
        ChanceBand[] bands = [new(0m, "难"), new(34.25m, "有望"), new(100m, "稳妥")];
        var scale = new ChanceScale(bands);
        bands[1] = new(50m, "已改");
        Check(scale.Preview(0m).Text == "难");
        Check(scale.Preview(34.24999999999999999999999999m).Text == "难");
        Check(scale.Preview(34.25m).Text == "有望");
        Check(scale.Preview(100m).Text == "稳妥");
        var view = scale.Preview(67.123m);
        Check(view == scale.Preview(34.25m));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(view));
        var only = json.RootElement.EnumerateObject().Single();
        Check(only.Name == "Text" && only.Value.GetString() == "有望");
        Check(new ChanceScale([new(0m, "未知")]).Preview(67.123m).Text == "未知");
    }

    private static void InvalidBandsAreRejected()
    {
        Reject(() => new ChanceScale(null!));
        Reject(() => new ChanceScale([]));
        Reject(() => new ChanceScale([new(5m, "a")]));
        Reject(() => new ChanceScale([new(0m, "a"), new(0m, "b")]));
        Reject(() => new ChanceScale([new(0m, "a"), new(15m, "b"), new(5m, "c")]));
        Reject(() => new ChanceScale([new(0m, "a"), new(101m, "b")]));
        Reject(() => new ChanceScale([new(0m, " ")]));
        Reject(() => new ChanceScale([default]));
    }

    private static void DuplicateDoesNotSettleTwice()
    {
        var live = new ChanceSession(0);
        Check(live.TryResolve(Review, 35m, out var original) && original.Succeeded);
        var once = live.Capture();
        for (int i = 0; i < 10; i++)
        {
            Check(!live.TryResolve(Review, 35m, out var result) && result == original);
            Check(!live.TryResolve(Review, 0m, out result) && result == original);
            Check(ReferenceEquals(live.Capture(), once));
        }
        Check(live.TryResolve(Other, 35m, out var next) && !next.Succeeded);
    }

    private static void InvalidRequestsLeaveNoTrace()
    {
        var session = new ChanceSession(0);
        var scale = new ChanceScale([new(0m, "难")]);
        Check(session.TryResolve(Review, 0m, out _));
        var before = session.Capture();
        foreach (decimal percent in new[] { decimal.MinValue, -1e-28m, 100.01m, decimal.MaxValue })
        {
            Reject(() => session.TryResolve(Appeal, percent, out _));
            Reject(() => scale.Preview(percent));
        }
        Reject(() => session.TryResolve(default, 50m, out _));
        Reject(() => session.TryResolve(new(" ", "review"), 20m, out _));
        Reject(() => session.TryResolve(new("request-A", ""), 20m, out _));
        Reject(() => ChanceSession.RestoreForPlayer(null!, 1));
        Reject(() => ChanceSession.RestoreForReplay(null!));
        Check(ReferenceEquals(session.Capture(), before));
        Check(session.TryResolve(Appeal, 50m, out var valid) && !valid.Succeeded);
    }

    private static void SeparateInstanceAndStageIds()
    {
        var session = new ChanceSession(0);
        Check(session.TryResolve(new("a/b", "c"), 52m, out var a) && !a.Succeeded);
        Check(session.TryResolve(new("a", "b/c"), 52m, out var b) && b.Succeeded);
        // 两组标识直接拼接都得到 a/bc，必须能独立取样。
        var other = new ChanceSession(0);
        Check(other.TryResolve(new("a/b", "c"), 60m, out a) && a.Succeeded);
        Check(other.TryResolve(new("a", "/bc"), 60m, out b) && !b.Succeeded);
        Check(session.TryResolve(new("A", "b/c"), 52m, out _));
        Check(session.TryResolve(new("a", "B/c"), 52m, out _));
        Check(session.TryResolve(new("申请-甲", "review"), 82m, out var c) && !c.Succeeded);
        Check(session.Capture().Results.Count == 5);
    }

    private static void DiscardOrCommitTrial()
    {
        var live = new ChanceSession(1);
        var before = live.Capture();
        var trial = ChanceSession.RestoreForReplay(before);
        Check(trial.TryResolve(Review, 0m, out var failed) && !failed.Succeeded);
        Reject(() => trial.TryResolve(Other, -1m, out _));
        Check(ReferenceEquals(live.Capture(), before));
        var accepted = ChanceSession.RestoreForReplay(before);
        Check(accepted.TryResolve(Review, 100m, out var ok) && ok.Succeeded);
        live = accepted;
        Check(live.Capture().Results[Review] == ok && trial.Capture().Results[Review] == failed);
        Check(before.Results.IsEmpty);
    }

    private static void TimelineStepsMatchFastForward()
    {
        var timeline = new EventTimeline();
        timeline.Schedule(new("tail", 20, 0));
        timeline.Schedule(new("second", 10, 2));
        timeline.Schedule(new("first", 10, 1));
        var fast = new EventTimeline(timeline.Snapshot);
        var steps = new ChanceSession(0);
        var batch = new ChanceSession(0);
        var scale = new ChanceScale([new(0m, "难"), new(40m, "有望")]);
        while (timeline.AdvanceNext() is { } item)
        {
            var id = new ChanceId(item.InstanceId, "check");
            for (int i = 0; i < 5; i++)
                Check(scale.Preview(50m).Text == "有望");
            Check(steps.TryResolve(id, 50m, out _));
            Check(!steps.TryResolve(id, 50m, out _));
            steps = ChanceSession.RestoreForReplay(steps.Capture());
        }
        Check(batch.TryResolve(Other, 25m, out _));
        foreach (var item in fast.AdvanceTo(20))
        {
            var id = new ChanceId(item.InstanceId, "check");
            Check(batch.TryResolve(id, 50m, out var result));
            Check(result == steps.Capture().Results[id]);
            Check(result.Succeeded == (item.InstanceId != "second"));
        }
        Check(steps.Capture().Results.Count == 3 && batch.Capture().Results.Count == 4);
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Expected an argument error.");
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
            throw new InvalidOperationException(expression);
    }
}
