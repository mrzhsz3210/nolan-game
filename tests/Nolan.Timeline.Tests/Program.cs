using System.Runtime.CompilerServices;
using Nolan.Core.Timeline;

internal static class Program
{
    private static readonly TimelineEvent A = new("A", 10, 1);
    private static readonly TimelineEvent B = new("B", 10, 2, RequiresChoice: true);
    private static readonly TimelineEvent C = new("C", 10, 3);
    private static readonly TimelineEvent D = new("D", 20, 0);

    private static int Main()
    {
        Action[] tests =
        [
            ExplicitOrderAtInclusiveTarget,
            SegmentsMatchFastForward,
            StopAndWaitWithoutResending,
            ConfirmOnlyTheWaitingInstance,
            RestoreBetweenSameMinuteEvents,
            RestoreBeforeAndAfterConfirmation,
            SnapshotsAreIndependentAndReadOnly,
            PendingLookupDistinguishesInstancesAtTheSamePosition,
            RejectRewindEvenWhileWaiting,
            RejectInvalidSchedulesWithoutReservingAnything,
            RetainCursorAndUsedIdsAfterRestore,
            EmptyQueueAndMinuteLimits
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

        Console.WriteLine($"Timeline tests passed {tests.Length - failed}/{tests.Length}");
        return failed == 0 ? 0 : 1;
    }

    private static void ExplicitOrderAtInclusiveTarget()
    {
        var first = new TimelineEvent("Z", 10, 0);
        var timeline = new EventTimeline(initialMinute: 10);
        foreach (var item in new[] { C, D, A, first })
            timeline.Schedule(item);

        Events(timeline.AdvanceTo(10), first, A, C);
        State(timeline.Snapshot, 10, 3, null, D);
        Events(timeline.AdvanceTo(10));
        Check(timeline.AdvanceNext() == D);
        State(timeline.Snapshot, 20, 0, null);
    }

    private static void SegmentsMatchFastForward()
    {
        var early = new TimelineEvent("early", 4, 0);
        var later = new TimelineEvent("later", 40, 0);
        var fast = Create(C, B, later, D, A, early);
        var slow = Create(A, early, D, later, C, B);

        var first = fast.AdvanceTo(30);
        Events(first, early, A, B);
        var steps = new List<TimelineEvent>();
        foreach (var minute in new[] { 0, 3, 4, 9, 10, 11 })
            steps.AddRange(slow.AdvanceTo(minute));
        Check(steps.SequenceEqual(first));
        State(slow.Snapshot, 10, 2, B, C, D, later);

        Check(fast.TryConfirmChoice(B.InstanceId));
        Check(slow.TryConfirmChoice(B.InstanceId));
        steps.Clear();
        foreach (var minute in new[] { 10, 15, 20, 20, 30 })
            steps.AddRange(slow.AdvanceTo(minute));
        Check(steps.SequenceEqual(fast.AdvanceTo(30)));
        Events(steps, C, D);
        State(fast.Snapshot, 30, null, null, later);
        State(slow.Snapshot, 30, null, null, later);
    }

    private static void StopAndWaitWithoutResending()
    {
        var timeline = Create(D, C, B, A);
        Events(timeline.AdvanceTo(20), A, B);
        State(timeline.Snapshot, 10, 2, B, C, D);
        Events(timeline.AdvanceTo(10));
        Events(timeline.AdvanceTo(20));
        Check(timeline.AdvanceNext() is null);
        State(timeline.Snapshot, 10, 2, B, C, D);

        Check(timeline.TryConfirmChoice(B.InstanceId));
        State(timeline.Snapshot, 10, 2, null, C, D);
        Events(timeline.AdvanceTo(20), C, D);
        Events(timeline.AdvanceTo(20));
    }

    private static void ConfirmOnlyTheWaitingInstance()
    {
        var second = new TimelineEvent("b", 10, 3, RequiresChoice: true);
        var timeline = Create(second, B);
        Check(!timeline.TryConfirmChoice("B"));
        Check(timeline.AdvanceNext() == B);
        foreach (var wrong in new[] { null, "", "b", "other" })
            Check(!timeline.TryConfirmChoice(wrong));
        State(timeline.Snapshot, 10, 2, B, second);

        Check(timeline.TryConfirmChoice("B"));
        Check(!timeline.TryConfirmChoice("B"));
        Events(timeline.AdvanceTo(99), second);
        Check(!timeline.TryConfirmChoice("B"));
        State(timeline.Snapshot, 10, 3, second);
        Check(timeline.TryConfirmChoice("b"));
        Check(!timeline.TryConfirmChoice("b"));
    }

    private static void RestoreBetweenSameMinuteEvents()
    {
        var timeline = Create(D, C, A);
        Check(timeline.AdvanceNext() == A);
        var between = timeline.Snapshot;
        Check(timeline.AdvanceNext() == C);
        var after = timeline.Snapshot;
        Check(timeline.AdvanceNext() == D);

        State(between, 10, 1, null, C, D);
        Events(new EventTimeline(between).AdvanceTo(20), C, D);
        State(after, 10, 3, null, D);
        Events(new EventTimeline(after).AdvanceTo(20), D);
    }

    private static void RestoreBeforeAndAfterConfirmation()
    {
        var timeline = Create(D, B, C, A);
        Events(timeline.AdvanceTo(20), A, B);
        var waiting = timeline.Snapshot;
        Check(timeline.TryConfirmChoice("B"));
        var confirmed = timeline.Snapshot;
        Events(timeline.AdvanceTo(20), C, D);

        var resumed = new EventTimeline(waiting);
        Events(resumed.AdvanceTo(20));
        Check(resumed.AdvanceNext() is null);
        State(resumed.Snapshot, 10, 2, B, C, D);
        Check(resumed.TryConfirmChoice(resumed.Snapshot.WaitingForChoice!.InstanceId));
        Events(resumed.AdvanceTo(20), C, D);

        var ready = new EventTimeline(confirmed);
        Check(!ready.TryConfirmChoice("B"));
        Check(ready.AdvanceNext() == C);
        State(waiting, 10, 2, B, C, D);
    }

    private static void SnapshotsAreIndependentAndReadOnly()
    {
        var original = Create(A, C);
        var saved = original.Snapshot;
        var fork = new EventTimeline(saved);
        original.Schedule(B);
        var emitted = original.AdvanceTo(20);
        fork.Schedule(D);
        Events(fork.AdvanceTo(20), A, C, D);
        Check(original.TryConfirmChoice("B"));
        Events(original.AdvanceTo(20), C);

        if (saved.PendingEvents is IList<TimelineEvent> queue)
            Throws<NotSupportedException>(() => queue.Clear());
        if (emitted is IList<TimelineEvent> batch)
            Throws<NotSupportedException>(() => batch[0] = D);
        State(saved, 0, null, null, A, C);
        Events(emitted, A, B);
    }

    private static void PendingLookupDistinguishesInstancesAtTheSamePosition()
    {
        var pending = Create(A).Snapshot.PendingEvents;
        Check(pending.Contains(A));
        Check(!pending.Contains(A with { InstanceId = "other" }));
    }

    private static void RejectRewindEvenWhileWaiting()
    {
        var timeline = Create(B, A);
        Events(timeline.AdvanceTo(5));
        Reject(timeline, () => timeline.AdvanceTo(-1));
        Reject(timeline, () => timeline.AdvanceTo(4));
        Events(timeline.AdvanceTo(20), A, B);
        Reject(timeline, () => timeline.AdvanceTo(9));
        State(timeline.Snapshot, 10, 2, B);
    }

    private static void RejectInvalidSchedulesWithoutReservingAnything()
    {
        Throws<ArgumentOutOfRangeException>(() => new EventTimeline(-1));
        var timeline = Create(A);
        Reject(timeline, () => timeline.Schedule(null!));
        Reject(timeline, () => timeline.Schedule(new(null!, 10, 2)));
        Reject(timeline, () => timeline.Schedule(new("  ", 10, 2)));
        Reject(timeline, () => timeline.Schedule(new("B", -1, 2)));
        Reject(timeline, () => timeline.Schedule(new("B", 10, -1)));
        Reject(timeline, () => timeline.Schedule(new("A", 10, 2)));
        Reject(timeline, () => timeline.Schedule(new("B", 10, 1)));
        State(timeline.Snapshot, 0, null, null, A);
        timeline.Schedule(B);
        Events(timeline.AdvanceTo(10), A, B);
    }

    private static void RetainCursorAndUsedIdsAfterRestore()
    {
        var live = Create(A, B, D);
        Events(live.AdvanceTo(20), A, B);
        var timeline = new EventTimeline(live.Snapshot);
        Reject(timeline, () => timeline.Schedule(new("A", 11, 0)));
        Reject(timeline, () => timeline.Schedule(new("B", 11, 0)));
        Reject(timeline, () => timeline.Schedule(new("C", 9, 9)));
        Reject(timeline, () => timeline.Schedule(new("C", 10, 0)));
        Reject(timeline, () => timeline.Schedule(new("C", 10, 2)));
        timeline.Schedule(C);
        State(timeline.Snapshot, 10, 2, B, C, D);
        Check(timeline.TryConfirmChoice("B"));
        Reject(timeline, () => timeline.Schedule(new("B", 11, 0)));
        Events(timeline.AdvanceTo(11), C);
        State(timeline.Snapshot, 11, null, null, D);
        var next = new TimelineEvent("next", 11, 0);
        timeline.Schedule(next);
        Check(timeline.AdvanceNext() == next);
    }

    private static void EmptyQueueAndMinuteLimits()
    {
        var timeline = new EventTimeline();
        Check(timeline.AdvanceNext() is null);
        State(timeline.Snapshot, 0, null, null);
        var first = new TimelineEvent("zero", 0, 0);
        var last = new TimelineEvent("last", long.MaxValue, int.MaxValue);
        timeline.Schedule(last);
        timeline.Schedule(first);
        Events(timeline.AdvanceTo(0), first);
        Events(timeline.AdvanceTo(long.MaxValue - 1));
        Check(timeline.AdvanceNext() == last);
        Check(timeline.AdvanceNext() is null);
        State(timeline.Snapshot, long.MaxValue, int.MaxValue, null);
    }

    private static EventTimeline Create(params TimelineEvent[] items)
    {
        var timeline = new EventTimeline();
        foreach (var item in items)
            timeline.Schedule(item);
        return timeline;
    }

    private static void State(TimelineSnapshot state, long minute, int? order, TimelineEvent? waiting,
        params TimelineEvent[] pending)
    {
        Check(state.CurrentMinute == minute);
        Check(state.LastOrder == order);
        Check(state.WaitingForChoice == waiting);
        Events(state.PendingEvents, pending);
    }

    private static void Events(IEnumerable<TimelineEvent> actual, params TimelineEvent[] expected) =>
        Check(actual.SequenceEqual(expected));

    private static void Reject(EventTimeline timeline, Action operation)
    {
        var before = timeline.Snapshot;
        Throws<ArgumentException>(operation);
        Check(ReferenceEquals(timeline.Snapshot, before));
    }

    private static void Throws<T>(Action operation) where T : Exception
    {
        try { operation(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
            throw new InvalidOperationException(expression);
    }
}
