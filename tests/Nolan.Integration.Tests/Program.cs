using System.Runtime.CompilerServices;
using Nolan.Core.Narrative;
using Nolan.Core.Simulation;
using static Nolan.Core.Narrative.ChoiceResult;

var cases = new (string Name, Action Test)[]
{
    ("two choices at one minute across checkpoints", SameMinute),
    ("single-step restore between same-minute tasks", SingleStep),
    ("independent branches and recipient visibility", Branches),
    ("publication during a wait stays local to one branch", Publication),
    ("unavailable choices reserve nothing", Unavailable),
    ("wrong, hidden and stale submissions keep both sides waiting", InvalidSubmissions),
    ("failed effects leave the same choice available", FailedEffects),
    ("no valid outcome leaves the advance uncommitted", NoValidOutcome),
    ("relative scheduling and collisions during a wait", Scheduling),
    ("minute limits and inclusive target", MinuteLimits),
    ("segmented and repeated fast-forward agree", FastForward)
};

int failed = 0;
foreach (var (name, test) in cases)
{
    try
    {
        test();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception error)
    {
        failed++;
        Console.Error.WriteLine($"FAIL {name} {error}");
    }
}
Console.WriteLine($"Integration tests passed {cases.Length - failed}/{cases.Length}");
return failed == 0 ? 0 : 1;

static SimulationSession Start(long minute = 0) => new(
    "sample", "reader", new Dictionary<string, int> { ["level"] = 10, ["limit"] = int.MaxValue },
    [
        new("remote", false, true,
        [
            new("up", true, [new("level", 3)]), new("hidden", false, [new("level", 99)]),
            new("down", true, [new("level", -2)])
        ]),
        new("closed", true, false, [new("up", true, [])]),
        new("empty", true, true, []),
        new("invisible", true, true, [new("hidden", false, [])]),
        new("effects", true, true,
        [
            new("missing", true, [new("level", 2), new("unknown", 1)]),
            new("overflow", true, [new("level", 2), new("limit", 1)]),
            new("ok", true, [new("level", 1)])
        ])
    ],
    [new("letter", "Title", "Body"), new("notice", "Notice", "Public")], minute);

static SimulationSession FirstWait()
{
    var session = Start();
    session.Schedule("tail", 10, 4);
    Check(session.ScheduleChoice("remote", "second", 10, 3) == Accepted);
    session.Schedule("before", 10, 1);
    Check(session.ScheduleChoice("remote", "first", 10, 2) == Accepted);
    Events(session, 30, "before", "first");
    Waiting(session, "first", 10, 2);
    return session;
}

static void SameMinute()
{
    var session = SimulationSession.Restore(FirstWait().Capture());
    var first = session.Capture();
    Check(first.Timeline.PendingEvents.Select(e => e.InstanceId).SequenceEqual(["second", "tail"]));
    Events(session, 30);
    Check(session.Choose("remote", "second", "down") == StaleInstance);
    Check(session.Capture() == first);

    Check(session.Choose("remote", "first", "up") == Accepted);
    var between = session.Capture();
    Check(between.Timeline.WaitingForChoice is null && between.Narrative.Pending is null);
    Check(between.Timeline.CurrentMinute == 10 && between.Timeline.LastOrder == 2);
    Check(between.Narrative.Metrics["level"] == 13);
    session = SimulationSession.Restore(between);
    Events(session, 30, "second");
    Waiting(session, "second", 10, 3);

    var second = session.Capture();
    session = SimulationSession.Restore(second);
    Check(session.Choose("remote", "first", "down") == AlreadyResolved);
    Events(session, 30);
    Check(session.Capture() == second);
    Check(session.Choose("remote", "second", "down") == Accepted);
    var done = session.Capture();
    Check(done.Narrative.Metrics["level"] == 11 && done.Narrative.ResolvedByInstance.Count == 2);
    Check(done.Narrative.ResolvedByInstance["first"].OptionId == "up");
    Check(done.Narrative.ResolvedByInstance["second"].OptionId == "down");
    session = SimulationSession.Restore(done);
    Check(session.Choose("remote", "second", "up") == AlreadyResolved);
    Check(session.ScheduleChoice("remote", "first", 1, 0) == AlreadyResolved);
    Check(session.Capture() == done);
    Events(session, 10, "tail");
    Events(session, 30);
    Events(session, 30);
    Check(session.Capture().Timeline.CurrentMinute == 30);
    Check(session.Capture().Narrative == done.Narrative);
}

static void SingleStep()
{
    var session = Start();
    session.Schedule("a", 8, 0);
    session.Schedule("b", 8, 1);
    Check(session.ScheduleChoice("remote", "ask", 8, 2) == Accepted);
    session.Schedule("c", 8, 3);
    Check(session.AdvanceNext()?.InstanceId == "a");
    var between = session.Capture();
    Events(session, 20, "b", "ask");
    var resumed = SimulationSession.Restore(between);
    Check(resumed.AdvanceNext()?.InstanceId == "b");
    Check(resumed.AdvanceNext()?.InstanceId == "ask");
    Waiting(resumed, "ask", 8, 2);
    Check(resumed.AdvanceNext() is null);
    Events(resumed, 20);
    Check(resumed.Choose("remote", "ask", "up") == Accepted);
    Check(resumed.AdvanceNext()?.InstanceId == "c");
    Check(resumed.AdvanceNext() is null);
    Waiting(session, "ask", 8, 2);
}

static void Branches()
{
    var saved = FirstWait().Capture();
    var high = SimulationSession.Restore(saved);
    var low = SimulationSession.Restore(saved);
    IPlayerChoices player = high;
    var prompt = player.Query().Pending!;
    Check(!prompt.CharacterPresent && prompt.OptionIds.SequenceEqual(["up", "down"]));
    Check(player.Choose(prompt.DefinitionId, prompt.InstanceId, "up") == Accepted);
    Check(low.Choose("remote", "first", "down") == Accepted);
    Check(high.Capture().Narrative.Metrics["level"] == 13 && low.Capture().Narrative.Metrics["level"] == 8);
    Check(!high.Receive("another", "letter") && !high.Receive("reader", "unknown"));
    var previous = player.Query();
    Check(high.Receive("reader", "letter") && !high.Receive("reader", "letter"));
    Check(previous.Materials.Count == 0 && low.Query().Materials.Count == 0);
    var received = SimulationSession.Restore(high.Capture()).Query().Materials;
    Check(received.Count == 1 && received["letter"].Text == "Body");
    Check(saved.Narrative.Metrics["level"] == 10 && saved.Narrative.ResolvedByInstance.Count == 0);
    Waiting(SimulationSession.Restore(saved), "first", 10, 2);
}

static void Publication()
{
    var session = FirstWait();
    var before = session.Capture();
    Check(!session.Publish("unknown") && session.Capture() == before);
    Check(session.Publish("notice"));
    Check(!session.Publish("notice") && !session.Receive("reader", "notice"));
    var resumed = SimulationSession.Restore(session.Capture());
    Check(resumed.Query().Materials.Values.Single().Text == "Public");
    Waiting(resumed, "first", 10, 2);
    Check(SimulationSession.Restore(before).Query().Materials.Count == 0);
}

static void Unavailable()
{
    var session = Start();
    var initial = session.Capture();
    Check(session.ScheduleChoice("remote", " ", 0, 0) == InvalidInstance);
    Check(session.ScheduleChoice("unknown", "id", 0, 0) == UnknownDefinition);
    foreach (string id in new[] { "closed", "empty", "invisible" })
        Check(session.ScheduleChoice(id, "id", 0, 0) == NotAllowed);
    Check(session.Capture() == initial);
    Check(session.ScheduleChoice("remote", "id", 0, 0) == Accepted);
    Events(session, 0, "id");
    var waiting = session.Capture();
    Check(session.ScheduleChoice("closed", "after", 0, 1) == NotAllowed);
    Check(session.Capture() == waiting);
    Check(session.Choose("remote", "id", "up") == Accepted);
    session.Schedule("after", 0, 1);
    Events(session, 0, "after");
}

static void InvalidSubmissions()
{
    var session = Start();
    Check(session.ScheduleChoice("remote", "id", 1, 0) == Accepted);
    Check(session.Choose("remote", "id", "up") == StaleInstance);
    Events(session, 100, "id");
    var waiting = session.Capture();
    Check(session.Choose("effects", "id", "ok") == StaleInstance);
    Check(session.Choose("remote", "ID", "up") == StaleInstance);
    Check(session.Choose("remote", "", "up") == InvalidInstance);
    foreach (string option in new[] { "hidden", "other", "", "UP" })
        Check(session.Choose("remote", "id", option) == InvalidOption);
    Events(session, 100);
    Check(session.Capture() == waiting);
    Waiting(session, "id", 1, 0);
    Check(session.Choose("remote", "id", "down") == Accepted);
    Events(session, 100);
    Check(session.Capture().Timeline.CurrentMinute == 100);
}

static void FailedEffects()
{
    var session = Start();
    Check(session.ScheduleChoice("effects", "id", 3, 2) == Accepted);
    Events(session, 30, "id");
    var waiting = session.Capture();
    Check(session.Choose("effects", "id", "missing") == MissingMetric);
    Check(session.Choose("effects", "id", "overflow") == MetricOverflow);
    Events(session, 30);
    Check(session.Capture() == waiting);
    Check(session.Choose("effects", "id", "ok") == Accepted);
    Check(session.Capture().Narrative.Metrics["level"] == 11);
    Events(session, 30);
    Check(session.Capture().Timeline.CurrentMinute == 30);
}

static void NoValidOutcome()
{
    var session = new SimulationSession("sample", "reader", new Dictionary<string, int> { ["level"] = int.MaxValue },
        [
            new("raise", true, true,
                [new("hidden", false, []), new("bad", true, [new("missing", 1)]), new("up", true, [new("level", 1)])]),
            new("lower", true, true, [new("down", true, [new("level", -1)])])
        ], []);
    session.Schedule("task", 2, 0);
    Check(session.ScheduleChoice("raise", "second", 2, 2) == Accepted);
    var initial = session.Capture();
    Throws<InvalidOperationException>(() => session.AdvanceTo(3));
    Check(session.Capture() == initial && session.Query().Pending is null);
    Check(session.AdvanceNext()?.InstanceId == "task");
    var between = session.Capture();
    Throws<InvalidOperationException>(() => session.AdvanceNext());
    Check(session.Capture() == between);

    // Earlier choices can change the available range before the queued event is due.
    Check(session.ScheduleChoice("lower", "first", 0, 1) == Accepted);
    Events(session, 3, "first");
    Check(session.Choose("lower", "first", "down") == Accepted);
    Events(session, 3, "second");
    Check(session.Capture().Narrative.Metrics["level"] == int.MaxValue - 1);
    Check(session.Choose("raise", "second", "up") == Accepted);
    Check(session.Capture().Narrative.Metrics["level"] == int.MaxValue);
}

static void Scheduling()
{
    var session = Start(40);
    Events(session, 45);
    session.Schedule("task", 3, 0);
    Throws<ArgumentException>(() => session.ScheduleChoice("remote", "id", 3, 0));
    Throws<ArgumentException>(() => session.ScheduleChoice("remote", "task", 3, 1));
    Check(session.ScheduleChoice("remote", "id", 3, 1) == Accepted);
    Events(session, 47);
    Events(session, 60, "task", "id");
    var waiting = session.Capture();
    Throws<ArgumentException>(() => session.ScheduleChoice("effects", "later", 0, 1));
    Throws<ArgumentException>(() => session.Schedule("id", 1, 0));
    Throws<ArgumentOutOfRangeException>(() => session.AdvanceTo(47));
    Check(session.Capture() == waiting);
    Check(session.ScheduleChoice("effects", "later", 0, 2) == Accepted);
    Waiting(session, "id", 48, 1);
    Check(session.Choose("remote", "id", "up") == Accepted);
    Events(session, 60, "later");
    Waiting(session, "later", 48, 2);
    Check(session.Choose("effects", "later", "ok") == Accepted);
    Check(session.Capture().Narrative.Metrics["level"] == 14);
}

static void MinuteLimits()
{
    var session = Start(long.MaxValue - 1);
    var before = session.Capture();
    Throws<ArgumentOutOfRangeException>(() => session.Schedule("task", -1, 0));
    Throws<OverflowException>(() => session.ScheduleChoice("remote", "final", 2, 1));
    Check(session.Capture() == before);
    Check(session.ScheduleChoice("remote", "final", 1, int.MaxValue) == Accepted);
    Events(session, long.MaxValue - 1);
    Events(session, long.MaxValue, "final");
    Waiting(session, "final", long.MaxValue, int.MaxValue);
    Check(session.Choose("remote", "final", "down") == Accepted);
    Events(session, long.MaxValue);
}

static void FastForward()
{
    var session = Start();
    session.Schedule("early", 1, 0);
    Check(session.ScheduleChoice("remote", "a", 5, 0) == Accepted);
    session.Schedule("middle", 6, 0);
    Check(session.ScheduleChoice("effects", "b", 12, 0) == Accepted);
    session.Schedule("last", 21, 0);
    var fast = SimulationSession.Restore(session.Capture());
    Events(session, 4, "early");
    Events(session, 5, "a");
    Events(fast, 25, "early", "a");
    foreach (var run in new[] { session, fast })
    {
        Events(run, 25);
        Check(run.Choose("remote", "a", "up") == Accepted);
    }
    Events(session, 11, "middle");
    Events(session, 12, "b");
    Events(fast, 25, "middle", "b");
    foreach (var run in new[] { session, fast })
    {
        Events(run, 25);
        Check(run.Choose("effects", "b", "ok") == Accepted);
        Events(run, 25, "last");
        Events(run, 25);
        var end = run.Capture();
        Check(end.Timeline.CurrentMinute == 25 && end.Timeline.PendingEvents.Count == 0);
        Check(end.Narrative.Metrics["level"] == 14 && end.Narrative.ResolvedByInstance.Count == 2);
    }
}

static void Waiting(SimulationSession session, string id, long minute, int order)
{
    var state = session.Capture();
    Check(state.Timeline.CurrentMinute == minute && state.Timeline.LastOrder == order);
    Check(state.Timeline.WaitingForChoice?.InstanceId == id);
    Check(state.Narrative.Pending?.InstanceId == id && session.Query().Pending?.InstanceId == id);
}

static void Events(SimulationSession session, long target, params string[] expected)
{
    var ids = session.AdvanceTo(target).Select(e => e.InstanceId).ToArray();
    if (!ids.SequenceEqual(expected))
        throw new InvalidOperationException($"AdvanceTo({target}) expected [{string.Join(", ", expected)}], got [{string.Join(", ", ids)}].");
}

static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}");
}

static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
{
    if (!condition)
        throw new InvalidOperationException(expression);
}
