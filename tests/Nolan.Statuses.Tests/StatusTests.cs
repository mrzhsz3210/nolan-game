using Nolan.Core.Statuses;
using static Nolan.Core.Statuses.StatusChangeKind;

internal static partial class Program
{
    private const long Day = 24 * 60;
    private const string Target = "nation.a";

    private static StatusKey Key(string status, string source = "a", string target = Target) =>
        new(target, status, source);

    private static StatusGrant Grant(string status, long? duration = null, string source = "a",
        string target = Target) => new(Key(status, source, target), [new("active", duration)]);

    private static decimal Cost(StatusSession session) => ModifierCalculator.Calculate("cost", 100m,
        session.Query(Target).SelectMany(effect => effect.Modifiers)).Value;

    private static long? Remaining(StatusSession session, StatusKey key) =>
        session.Capture().Sources[key].StageEndsAt - session.CurrentMinute;

    // 第 09、16 章的候选强度和期限。第 50 日是表中的“今日”，累计次数由调用方持有。
    private static StatusGrant Bill(string source, decimal rate) =>
        new(Key("fee", source), [new("active", 60 * Day, rate)
        {
            Modifiers = [new("cost", ModifierKind.Rate, rate)]
        }]);

    private static void SeparateBillsFallBackAndExpire()
    {
        var session = new StatusSession([new("fee", "spirit", StatusStacking.Strongest)]);
        var a = Key("fee");
        var b = Key("fee", "b");
        session.Apply(Bill("a", .08m));
        session.AdvanceTo(50 * Day);
        session.Apply(Bill("b", .02m));
        Check(Cost(session) == 108m && session.EffectiveSources(Target).Single().Key == a);
        Check(Remaining(session, a) == 10 * Day && Remaining(session, b) == 60 * Day);

        Check(session.AdvanceTo(60 * Day).Single().Key == a);
        Check(Cost(session) == 102m && Remaining(session, b) == 50 * Day);
        session.AdvanceTo(70 * Day);
        Check(!session.Apply(Bill("a", .16m)).Single().IsFirstAcquisition);
        Check(Cost(session) == 116m && Remaining(session, b) == 40 * Day);
        Check(Remaining(session, a) == 60 * Day);
        Check(session.AdvanceTo(110 * Day).Single().Key == b);
        Check(Cost(session) == 116m && Remaining(session, a) == 20 * Day);
        Check(session.AdvanceTo(130 * Day).Single().Key == a);
        Check(Cost(session) == 100m && session.Capture().Sources.IsEmpty);
    }

    private static void RefreshUpdatesOnlyThisSource()
    {
        var session = new StatusSession([new("fee", "spirit", StatusStacking.Strongest)]);
        var first = session.Apply(Bill("a", .02m)).Single();
        Check(first.Kind == Acquired && first.IsFirstAcquisition);
        session.Apply(Bill("b", .02m));
        Check(session.Query(Target).Single().SourceId == "a");
        session.AdvanceTo(7 * Day);
        Check(session.Apply(Bill("a", .04m)).IsEmpty);
        Check(Cost(session) == 104m && Remaining(session, Key("fee")) == 60 * Day);
        Check(session.Capture().Sources.Count == 2 && Remaining(session, Key("fee", "b")) == 53 * Day);
        Check(session.AdvanceTo(60 * Day).Single().Key.SourceId == "b");
        Check(Cost(session) == 104m);
        Check(session.AdvanceTo(67 * Day).Single().Kind == Expired);
    }

    private static StatusSession WithSuppression() => new(
    [
        new("timed", "trait"),
        new("pause", "effect", Priority: 1) { Suppresses = ["timed"] }
    ]);

    private static void SuppressionDoesNotStopTime()
    {
        var session = WithSuppression();
        session.Apply(Grant("timed", 180 * Day));
        session.AdvanceTo(60 * Day);
        session.Apply(Grant("pause", 90 * Day));
        Check(session.EffectiveSources(Target, "timed").IsEmpty);
        Check(Remaining(session, Key("timed")) == 120 * Day);
        var resumed = session.AdvanceTo(150 * Day).Single();
        Check(resumed.Kind == Expired && resumed.Key == Key("pause"));
        Check(session.Query(Target).Single().StatusId == "timed");
        Check(Remaining(session, Key("timed")) == 30 * Day);
        Check(session.AdvanceTo(180 * Day).Single().Kind == Expired);
        Check(session.Query(Target).IsEmpty);
    }

    private static void RepeatedAndOverlappingSuppression()
    {
        var session = WithSuppression();
        session.Apply(Grant("timed", 30));
        session.Apply(Grant("pause", 10));
        session.AdvanceTo(5);
        Check(session.Apply(Grant("pause", 10)).IsEmpty);
        session.Apply(Grant("pause", 20, "b"));
        Check(session.AdvanceTo(10).IsEmpty);
        Check(session.AdvanceTo(15).Single().Key == Key("pause"));
        Check(session.EffectiveSources(Target, "timed").IsEmpty);
        Check(session.Remove(Key("pause", "b")).Single().Kind == Removed);
        Check(session.Remove(Key("pause", "b")).IsEmpty);
        Check(session.Query(Target).Single().StageEndsAt == 30);
        session.Apply(Grant("pause", 20));
        Check(session.AdvanceTo(30).Single().Key == Key("timed"));
        Check(session.AdvanceTo(35).Single().Key == Key("pause"));
        Check(session.Query(Target).IsEmpty && session.Capture().Sources.IsEmpty);
    }

    private static void StageJumpAndIndependentBranches()
    {
        var session = WithSuppression();
        var key = Key("timed");
        session.Apply(new StatusGrant(key, [new("strong", 3), new("weak", 7)]));
        session.Apply(Grant("pause", 5));
        var snapshot = session.Capture();
        var fast = session.AdvanceTo(80);
        Check(fast.Select(e => e.Kind).SequenceEqual([StageChanged, Expired, Expired]));
        Check(fast.Select(e => e.Minute).SequenceEqual([3L, 5L, 10L]));
        Check(fast[0].PreviousStageId == "strong" && fast[0].StageId == "weak");
        Check(session.AdvanceTo(80).IsEmpty && session.Remove(key).IsEmpty);

        var slow = StatusSession.Restore(snapshot);
        Check(slow.NextChangeMinute == 3 && slow.AdvanceTo(3).Single() == fast[0]);
        var atStage = slow.Capture();
        Check(slow.EffectiveSources(Target, "timed").IsEmpty);
        Check(slow.AdvanceTo(5).Single() == fast[1]);
        Check(slow.Query(Target).Single().StageId == "weak" && Remaining(slow, key) == 5);
        Check(slow.AdvanceTo(10).Single() == fast[2]);

        var other = StatusSession.Restore(atStage);
        Check(other.AdvanceTo(3).IsEmpty);
        Check(other.Remove(key).Single().Kind == Removed);
        Check(other.AdvanceTo(80).Single() == fast[1]);
        Check(snapshot.CurrentMinute == 0 && snapshot.Sources[key].Stage.Id == "strong");
        Check(atStage.CurrentMinute == 3 && atStage.Sources[key].Stage.Id == "weak");
        Check(session.CurrentMinute == 80 && slow.CurrentMinute == 10);
    }

    private static void ManySourcesMatchMinuteReplayAcrossRestores()
    {
        var fast = new StatusSession(
        [
            new("m", "trait", StatusStacking.Strongest),
            new("pause", "effect") { Suppresses = ["m"] }
        ]);
        var slow = StatusSession.Restore(fast.Capture());
        var grants = Enumerable.Range(0, 120).Select(i => new StatusGrant(
            Key("m", $"source.{i:D3}", $"city.{i % 4}"),
            [new("strong", 1 + i % 17, i), new("weak", 1 + i % 13, -i)])).ToList();
        grants.Add(Grant("pause", 9, target: "city.0"));
        Check(fast.ApplyBatch(grants).SequenceEqual(slow.ApplyBatch(grants.AsEnumerable().Reverse())));
        var start = fast.Capture();
        var jumped = fast.AdvanceTo(31);
        Check(jumped.Length == 241 && fast.Capture().Sources.IsEmpty);
        var replay = new List<StatusChange>();
        for (int minute = 1; minute <= 31; minute++)
        {
            slow = StatusSession.Restore(slow.Capture());
            replay.AddRange(slow.AdvanceTo(minute));
            var copy = StatusSession.Restore(start);
            copy.AdvanceTo(minute);
            Check(copy.NextChangeMinute == slow.NextChangeMinute);
            Check(copy.Capture().Sources.Count == slow.Capture().Sources.Count);
            foreach (var (key, source) in copy.Capture().Sources)
                Check(slow.Capture().Sources[key] == source);
            for (int city = 0; city < 4; city++)
            {
                string target = $"city.{city}";
                var effective = slow.EffectiveSources(target, "m");
                var expected = slow.Capture().Sources
                    .Where(p => p.Key.TargetId == target && p.Key.StatusId == "m")
                    .OrderByDescending(p => p.Value.Stage.Strength).Select(p => p.Key);
                if (city == 0 && minute < 9)
                    Check(effective.IsEmpty);
                else
                    Check(effective.Select(x => x.Key).SequenceEqual(expected.Take(1)));
            }
        }
        Check(replay.SequenceEqual(jumped) && slow.Capture().Sources.IsEmpty);
    }
}
