using System.Runtime.CompilerServices;
using Nolan.Core.Decisions;
using static Nolan.Core.Decisions.DecisionBlock;
using static Nolan.Core.Decisions.DecisionChangeKind;
using static Nolan.Core.Decisions.DecisionOutcome;
using static Nolan.Core.Decisions.DecisionStart;

const long day = 24 * 60;
var cases = new (string Name, Action Test)[]
{
    ("two entries, fresh checks and player visibility", Entries),
    ("one receipt, handoff and result across day 20 and day 45", Warehouse),
    ("conditional event only resolves at its node", Branches),
    ("same-minute choices stop and resume in order", SameMinute),
    ("explicit order, collisions and insertion after the cursor", Ordering),
    ("discarded external settlement and fresh checks on restore", ExternalSettlement),
    ("immediate settlement, retry and hidden result", Immediate),
    ("manual deadline, early result and expiry", Deadline),
    ("automatic routine rechecks conditions, limits and cooldown", AutomaticRoutine),
    ("scoped exclusion, shared capacity and no global slots", Capacity),
    ("cooldown scope, origin and failure", Cooldowns),
    ("unresolved outcome at the last minute", LateResult),
    ("failed advance, invalid input and overflow are atomic", Atomicity),
    ("invalid definitions fail at load", Definitions)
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
Console.WriteLine($"Decisions tests passed {cases.Length - failed}/{cases.Length}");
return failed == 0 ? 0 : 1;

static DecisionCheck Open(DecisionKey key, long minute) => new("owner", true, true);
static DecisionDefinition Work(string id = "work") => new(id, 10, Success, []);
static DecisionSession Resume(DecisionSnapshot snapshot) => DecisionSession.Restore(snapshot, Open);

static void Entries()
{
    var check = new DecisionCheck("reader", false, false, "private", "unseen");
    var session = new DecisionSession([Work()], (key, now) => check);
    IPlayerDecisions player = session;
    var city = new DecisionKey("work", "city");
    var overview = new DecisionKey("work", "city");
    var initial = session.Capture();
    Check(player.Query(city) is null && player.Query(new("unknown", "city")) is null);
    Reject(session.Start(city, "attempt", Manual), Unavailable);
    check = new("reader", true, true, AssessmentKey: "uncertain");
    Check(player.Query(city) is { Block: None, AssessmentKey: "uncertain", DurationMinutes: 10 });
    check = new("reader", true, false, "permission");
    Reject(session.Start(overview, "attempt", Manual), Conditions);
    Check(player.Query(city) is { Block: Conditions, PublicReasonKey: "permission" });
    Check(session.Capture() == initial);

    check = new("reader", true, true);
    Reject(session.Start(city, " ", Manual), InvalidInstance);
    Reject(session.Start(new("work", " "), "attempt", Manual), Unavailable);
    Accept(session.Start(overview, "attempt", Manual), Started);
    Check(player.Query(city) == player.Query(overview));
    Check(player.Query(city) is { Block: InProgress, Active: { InstanceId: "attempt", HandlerId: "reader" } });
    var running = session.Capture();
    Reject(session.Start(city, "again", Manual), InProgress);
    Reject(session.HandOff("attempt", "reader", "other", true), Denied);
    Check(session.Capture() == running);
    check = check with { Visible = false };
    Check(player.Query(city) is null);
    Check(session.AdvanceTo(10).Single().Kind == Finished);
    Check(player.Query(city) is null);
}

static DecisionSession Project()
{
    var project = new DecisionDefinition("project", 45 * day, Success,
        [new("inspection", 5 * day), new("incident", 20 * day, RequiresChoice: null)],
        AllowHandoff: true, Cooldown: new(2 * day));
    var session = new DecisionSession([project], Open);
    Accept(session.Start(new("project", "east"), "first", Manual), Started);
    return session;
}

static void Warehouse()
{
    var session = Project();
    var key = new DecisionKey("project", "east");
    var phase = session.AdvanceNext()!;
    Check(phase.Kind == Stage && phase.StageId == "inspection" && phase.Minute == 5 * day);
    var before = session.Capture();
    Reject(session.HandOff("first", "owner", "deputy", false), Denied);
    Reject(session.HandOff("first", "owner", "owner", true), Denied);
    Check(session.Capture() == before);
    var first = session.HandOff("first", "owner", "deputy", true);
    Accept(first, HandedOff);
    Check(first.Changes.Single().FirstHandoff);
    Reject(session.HandOff("first", "owner", "deputy", true), Stale);
    session = Resume(session.Capture());
    Check(!session.HandOff("first", "deputy", "next", true).Changes.Single().FirstHandoff);
    Check(session.Capture().Timeline == before.Timeline);
    Check(session.Query(key)?.Active is { StartedAt: 0, HandlerId: "next", DueAt: 45 * day, ElapsedMinutes: 5 * day });
    var stage = session.AdvanceTo(60 * day, needsChoice: _ => true).Single();
    Check(stage.Kind == Stage && stage.StageId == "incident" && stage.Progress.Stages.Length == 2);
    var wait = session.Capture();
    Check(wait.Timeline.CurrentMinute == 20 * day && wait.Waiting?.InstanceId == "first");
    Check(session.Query(key)?.Active?.WaitingStageId == "incident");
    session = Resume(wait);
    Check(session.AdvanceNext() is null && session.AdvanceTo(70 * day).IsEmpty);
    Reject(session.Answer("first", "inspection", "ok", true), Stale);
    Reject(session.Answer("first", "incident", "private", false), Denied);
    Reject(session.FinishEarly("first", Success), Waiting);
    Check(session.Capture() == wait);

    Accept(session.Answer("first", "incident", "proceed", true), Answered);
    session = Resume(session.Capture());
    Reject(session.Answer("first", "incident", "proceed", true), Stale);
    var end = session.AdvanceTo(45 * day).Single();
    Check(end is { Kind: Finished, Minute: 45 * day, Progress.Outcome: Success });
    Check(end.Progress.Stages[^1].AnswerId == "proceed");
    Check(Resume(session.Capture()).AdvanceTo(46 * day).IsEmpty);
    Reject(session.Start(key, "second", Manual), CoolingDown);
    Check(session.Query(key)?.CooldownUntil == 47 * day);
    session.AdvanceTo(47 * day);
    Reject(session.Start(key, "first", Manual), InvalidInstance);
    Accept(session.Start(key, "second", Manual), Started);
    Check(session.Capture().Instances.Count == 2);
}

static void Branches()
{
    var session = Project();
    session.AdvanceTo(19 * day);
    var before = session.Capture();
    Check(before.Next is { InstanceId: "first", StageId: "incident", Minute: 20 * day });
    int checks = 0;
    var major = Resume(before);
    major.AdvanceTo(50 * day, needsChoice: node => { checks++; return node == before.Next; });
    var waiting = major.Capture();
    Check(waiting.Waiting == before.Next && waiting.Next is null);
    Check(Resume(waiting).AdvanceTo(50 * day, needsChoice: _ => { checks++; return false; }).IsEmpty);
    var ordinary = Resume(before);
    var events = ordinary.AdvanceTo(50 * day, needsChoice: _ => { checks++; return false; });
    Check(checks == 2 && events.Select(e => e.Kind).SequenceEqual([Stage, Finished]));
    Check(ordinary.Capture().Instances["first"].Stages[^1].RequiresChoice == false);
    Check(major.Capture() == waiting && session.Capture() == before);
    var draft = Resume(waiting);
    Accept(draft.Answer("first", "incident", "decline", true), Answered);
    Check(draft.AdvanceNext()!.Kind == Finished);
    Check(major.Capture() == waiting); // 丢弃其他模块未能结算的副本。
}

static void SameMinute()
{
    var session = new DecisionSession([new("job", 5, Success,
        [new("a", 5, true), new("b", 5, true)])], Open, initialMinute: 3);
    Accept(session.Start(new("job", "A"), "a:b", Manual), Started);
    Accept(session.Start(new("job", "B"), "b", Manual), Started);
    Check(session.AdvanceTo(7).IsEmpty);
    Check(session.AdvanceTo(20).Single().StageId == "a");
    Accept(session.Answer("a:b", "a", "x", true), Answered);
    var between = session.Capture();
    Check(between.Timeline.CurrentMinute == 8 && between.Timeline.WaitingForChoice is null);
    session = Resume(between);
    Check(session.AdvanceNext()?.StageId == "b");
    Reject(session.Answer("a:b", "a", "x", true), Stale);
    Reject(session.Answer("b", "b", "x", true), Stale);
    Accept(session.Answer("a:b", "b", "x", true), Answered);
    Check(session.AdvanceNext()?.Kind == Finished);
    Check(Resume(session.Capture()).AdvanceTo(8).Single().Progress.InstanceId == "b");
    Check(between.Timeline.PendingEvents.Count == 5);
}

static void Ordering()
{
    var session = new DecisionSession([Work() with { Stages = [new("a", 0), new("b", 0)] }], Open);
    var first = new DecisionKey("work", "first");
    Accept(session.Start(new("work", "last"), "last", Manual, order: n => n.StageId == "a" ? 8 : 9), Started);
    var initial = session.Capture();
    Throws<ArgumentException>(() => session.Start(first, "f", Manual, order: n => n.StageId == "a" ? 2 : 1));
    Throws<ArgumentException>(() => session.Start(first, "f", Manual, order: n => n.StageId == "a" ? 1 : 9));
    Check(session.Capture() == initial);
    Accept(session.Start(first, "f", Manual, order: n => n.StageId == "a" ? 1 : 2), Started);
    Check(session.AdvanceNext() is { StageId: "a", Progress.InstanceId: "f" });
    var between = session.Capture();
    session = Resume(between);
    var third = new DecisionKey("work", "third");
    Throws<ArgumentException>(() => session.Start(third, "t", Manual, order: _ => 0));
    Check(session.Capture() == between);
    Accept(session.Start(third, "t", Manual, order: n => n.StageId == "a" ? 3 : 4), Started);
    Accept(session.FinishEarly("f", Partial), Finished);
    Check(session.Capture().Timeline.LastOrder == 1);
    var remaining = session.AdvanceTo(10).Select(x => x.Progress.InstanceId);
    Check(remaining.SequenceEqual(["t", "t", "last", "last", "t", "last"]));
    Check(Resume(between).AdvanceNext()?.StageId == "b");
}

static void ExternalSettlement()
{
    var key = new DecisionKey("work", "A");
    var original = new DecisionSession([Work() with { Stages = [new("pay", 4)] }], Open).Capture();
    var draft = Resume(original);
    Accept(draft.Start(key, "x", Manual), Started);
    Check(original.Instances.IsEmpty && original.Next is null);
    var committed = draft.Capture();
    Check(committed.Next is { InstanceId: "x", StageId: "pay", Minute: 4 });
    var discarded = Resume(committed);
    Check(discarded.AdvanceNext()?.StageId == "pay");
    Check(committed.Instances["x"].Stages.IsEmpty && committed.Timeline.CurrentMinute == 0);

    var retry = DecisionSession.Restore(committed, (k, now) => new("reader", k == key, false));
    Check(retry.Query(key)?.Active is { HandlerId: "owner", ElapsedMinutes: 0 });
    Check(retry.Query(new("work", "B")) is null);
    Check(retry.AdvanceNext()?.StageId == "pay");
    Check(Resume(retry.Capture()).AdvanceNext()?.Kind == Finished);
    var other = DecisionSession.Restore(original, (k, now) => new("reader", true, false, "funds"));
    Reject(other.Start(key, "x", Manual), Conditions);
    Check(other.Capture() == original);
}

static void Immediate()
{
    var key = new DecisionKey("order", "A");
    var session = new DecisionSession([new("order", 0, Partial, [])], Open, 15);
    var command = session.Start(key, "x", Manual);
    Accept(command, Started, Finished);
    Check(command.Changes[^1].Progress is { Outcome: Partial, CompletedAt: 15 });
    session = Resume(session.Capture());
    Check(session.Capture().Timeline.PendingEvents.Count == 0);
    Check(session.Query(key) is { Block: AlreadyFinished, Active: null });
    Reject(session.Start(key, "y", Manual), AlreadyFinished);
    Reject(session.FinishEarly("x", Failure), Stale);
    Check(session.AdvanceTo(100).IsEmpty);
    Accept(session.Start(new("order", "B"), "y", Manual), Started, Finished);
}

static void Deadline()
{
    var key = new DecisionKey("task", "A");
    var session = new DecisionSession(
        [new("task", 8, Failure, [new("report", 6, true)], Kind: DecisionKind.Deadline), Work()], Open);
    Check(session.Query(key) is { Kind: DecisionKind.Deadline, DurationMinutes: 8 });
    Reject(session.Start(key, "t", Manual), InvalidStart);
    Reject(session.Start(key, "t", Automatic), InvalidStart);
    Check(session.AdvanceTo(25).IsEmpty && session.Capture().Instances.IsEmpty);
    Accept(session.Start(key, "t", AcceptTask), Started);
    Accept(session.Start(new("work", "A"), "job", Manual), Started);
    session.AdvanceTo(30);
    var before = session.Capture();
    Check(before.Instances["t"].DueAt == 33);
    var early = session.FinishEarly("t", Success);
    Accept(early, Finished);
    Check(early.Changes.Single().Progress is { Outcome: Success, CompletedAt: 30, DueAt: 33 });
    Check(session.Capture().Timeline.PendingEvents.Count == 1);
    Reject(session.FinishEarly("t", Success), Stale);
    Check(Resume(session.Capture()).AdvanceTo(40).Single().Progress.InstanceId == "job");

    var late = Resume(before);
    Check(late.AdvanceTo(100).Single().Kind == Stage);
    Accept(late.Answer("t", "report", "continue", true), Answered);
    var expiry = late.AdvanceTo(33).Single();
    Check(expiry.Progress is { Outcome: Failure, CompletedAt: 33 });
    Reject(late.FinishEarly("t", Partial), Stale);
}

static void AutomaticRoutine()
{
    bool paid = true;
    var key = new DecisionKey("routine", "A");
    var routine = Work("routine") with
    {
        Kind = DecisionKind.Routine, AllowAutomatic = true, Cooldown = new(2), Limit = new("office", 1)
    };
    var session = new DecisionSession([routine, Work() with { Cooldown = new(2) },
        Work("manual") with { Kind = DecisionKind.Routine, Cooldown = new(2) }],
        (item, now) => new("owner", true, paid && now >= 2));
    Reject(session.Start(key, "r", Automatic), Conditions);
    session.AdvanceTo(2);
    Reject(session.Start(new("work", "A"), "r", Automatic), InvalidStart);
    Reject(session.Start(new("manual", "A"), "r", Automatic), InvalidStart);
    Accept(session.Start(key, "r", Automatic), Started);
    Reject(session.Start(new("routine", "B"), "s", Automatic), AtCapacity);
    session.AdvanceTo(12);
    Reject(session.Start(key, "s", Automatic), CoolingDown);
    session.AdvanceTo(14);
    paid = false;
    Reject(session.Start(key, "s", Automatic), Conditions);
    paid = true;
    Accept(session.Start(key, "s", Automatic), Started);
}

static void Capacity()
{
    var limit = new DecisionLimit("office", 1, PerTarget: true);
    var session = new DecisionSession([Work("X") with { Limit = limit }, Work("Y") with { Limit = limit },
        Work("Z") with { Limit = new("other", 2) }, Work()], Open);
    Accept(session.Start(new("X", "A"), "a", Manual), Started);
    Reject(session.Start(new("Y", "A"), "b", Manual), AtCapacity);
    Accept(session.Start(new("Y", "B"), "b", Manual), Started);
    for (int i = 0; i < 8; i++)
        Accept(session.Start(new("work", i.ToString()), $"unlimited-{i}", Manual), Started);
    Accept(session.Start(new("Z", "a"), "z-1", Manual), Started);
    Accept(session.Start(new("Z", "b"), "z-2", Manual), Started);
    Reject(session.Start(new("Z", "c"), "z-3", Manual), AtCapacity);
    Check(session.AdvanceTo(10).Length == 12);
    Accept(session.Start(new("Z", "c"), "z-3", Manual), Started);
    Accept(session.Start(new("Y", "A"), "new", Manual), Started);
}

static void Cooldowns()
{
    var session = new DecisionSession(
        [Work("solo") with { Cooldown = new(4, FailureMinutes: 7), Outcome = Failure },
         Work("joint") with { Cooldown = new(12, SharedAcrossTargets: true, FromStart: true) }], Open);
    Accept(session.Start(new("solo", "A"), "a", Manual), Started);
    Accept(session.Start(new("joint", "A"), "b", Manual), Started);
    Reject(session.Start(new("joint", "B"), "c", Manual), CoolingDown);
    session.AdvanceTo(10);
    session = Resume(session.Capture());
    Check(session.Query(new("solo", "A"))?.CooldownUntil == 17);
    Check(session.Query(new("solo", "B"))?.Block == None);
    Check(session.Query(new("joint", "B"))?.CooldownUntil == 12);
    session.AdvanceTo(12);
    Accept(session.Start(new("joint", "B"), "c", Manual), Started);
    Reject(session.Start(new("joint", "A"), "d", Manual), CoolingDown);
    session.AdvanceTo(17);
    Accept(session.Start(new("solo", "A"), "d", Manual), Started);
}

static void LateResult()
{
    var session = new DecisionSession([Work() with { Outcome = null }], Open);
    Accept(session.Start(new("work", "A"), "x", Manual), Started);
    session.AdvanceTo(9);
    var saved = session.Capture();
    Check(saved.Next is { Minute: 10, StageId: null });
    int calls = 0;
    var first = Resume(saved);
    Check(first.AdvanceNext(settle: node => { calls++; return node == saved.Next ? Success : Failure; })!
        .Progress.Outcome == Success);
    var second = Resume(saved);
    Check(second.AdvanceTo(20, settle: _ => { calls++; return Partial; }).Single().Progress.Outcome == Partial);
    var restored = Resume(first.Capture());
    Check(restored.AdvanceTo(30, settle: _ => { calls++; return Failure; }).IsEmpty);
    Check(restored.Capture().Instances["x"].Outcome == Success && calls == 2);
    Check(restored.Query(new("work", "A")) == second.Query(new("work", "A")));
    Check(session.Capture() == saved);
}

static void Atomicity()
{
    var session = Project();
    var initial = session.Capture();
    Throws<InvalidOperationException>(() => session.AdvanceTo(45 * day));
    Throws<InvalidOperationException>(() => session.AdvanceTo(45 * day, needsChoice: _ => throw new InvalidOperationException()));
    Check(session.Capture() == initial);

    var instant = new DecisionSession([new("test", 0, null, [])], Open);
    var start = instant.Capture();
    Throws<InvalidOperationException>(() => instant.Start(new("test", "A"), "q", Manual));
    Check(instant.Capture() == start);
    Accept(instant.Start(new("test", "A"), "q", Manual, settle: _ => Success), Started, Finished);

    var limit = new DecisionSession([Work(), new("last", 1, Success, [], Cooldown: new(1))], Open, long.MaxValue - 1);
    var empty = limit.Capture();
    Throws<OverflowException>(() => limit.Start(new("work", "A"), "q", Manual));
    Throws<ArgumentOutOfRangeException>(() => limit.AdvanceTo(0));
    Check(limit.Capture() == empty);
    Accept(limit.Start(new("last", "A"), "q", Manual), Started);
    var almost = limit.Capture();
    Throws<OverflowException>(() => limit.AdvanceNext());
    Check(limit.Capture() == almost);
}

static void Definitions()
{
    var d = Work();
    foreach (var invalid in new DecisionDefinition[]
    {
        d with { Id = " " }, d with { DurationMinutes = -1 }, d with { Cooldown = new(0) },
        d with { Cooldown = new(2, FailureMinutes: -1) }, d with { Limit = new("limit", 0) },
        d with { AllowAutomatic = true, Cooldown = new(1) },
        d with { AllowAutomatic = true, Kind = DecisionKind.Routine },
        d with { DurationMinutes = 0, Kind = DecisionKind.Deadline }, d with { Stages = default },
        d with { Stages = [new("a", 3), new("a", 4)] }, d with { Stages = [new("late", 11)] },
        d with { Stages = [new("a", 5), new("b", 1)] }, d with { Outcome = (DecisionOutcome)99 }
    })
        Throws<ArgumentException>(() => new DecisionSession([invalid], Open));
    Throws<ArgumentException>(() => new DecisionSession([d, d], Open));
    Throws<ArgumentException>(() => new DecisionSession(
        [d with { Limit = new("g", 1) }, Work("other") with { Limit = new("g", 2) }], Open));
}

static void Accept(DecisionResult result, params DecisionChangeKind[] kinds)
{
    Check(result.Block == None);
    Check(result.Changes.Select(change => change.Kind).SequenceEqual(kinds));
}

static void Reject(DecisionResult result, DecisionBlock expected) =>
    Check(result.Block == expected && result.Changes.IsEmpty);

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
