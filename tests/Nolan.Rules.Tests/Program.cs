using Nolan.Core.Rules;
using static Nolan.Core.Rules.Condition;
using static Nolan.Core.Rules.Effect;
using static Nolan.Core.Rules.RuleFailure;
using static Nolan.Core.Rules.SettlementOrder;

var cases = new (string Name, Action Test)[]
{
    ("independent accounts, exact prices and dry runs", Accounts),
    ("budget and available money can fail separately", Funding),
    ("upfront and recurring charges have different clocks", Charges),
    ("catch-up matches stepping and restoring between ticks", CatchUp),
    ("caller orders simultaneous upkeep and capped growth", SameMinute),
    ("mixed schedules match a minute-by-minute reference", MixedSchedules),
    ("failed catch-up rolls back all earlier ticks and time", FailedUpkeep),
    ("effective growth and cap are separate inputs", Overrides),
    ("invalid costs and rates cannot credit an account", InvalidTerms),
    ("invalid initial data is rejected and inputs are detached", Inputs),
    ("time extremes and arithmetic overflow are atomic", Extremes),
    ("visibility and eligibility can be queried separately", Visibility),
    ("thresholds never spend and at equality still pass", Thresholds),
    ("all, any and not compose across condition types", Composition),
    ("missing data cannot be inverted into permission", MissingInputs),
    ("commit rechecks permission and current funds", Recheck),
    ("costs precede ordered effects, including repeated targets", OrderedEffects),
    ("late failure rolls back costs, flags and earlier effects", AtomicEffects),
    ("external inputs and restored branches are independent", Branches),
    ("restore a paid start between two maintenance dates", StartAndResume),
    ("successful calls are not deduplicated here", Repeat),
    ("malformed definitions are rejected", InvalidDefinitions)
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

Console.WriteLine($"Rules tests: {cases.Length - failed}/{cases.Length} passed, {failed} failed.");
return failed == 0 ? 0 : 1;

static void Accounts()
{
    var session = new RuleSession([
        new("points", 1.25m, Cap: 2m, Growth: .375m, PeriodMinutes: 10),
        new("standing", 2.55m), new("central", 50m), new("local", 3m)]);
    var bill = new RuleBatch { Costs = [new("standing", .05m), new("local", 3m)] };
    var before = session.Capture();
    Ok(session.Check(bill));
    Ok(session.Check(bill));
    Equal(before, session.Capture());
    Ok(session.Apply(bill));
    Equal(0m, session.Capture().Balances["local"]);
    Equal(50m, session.Capture().Balances["central"]);
    Ok(session.AdvanceTo(100));
    Equal(2.5m, session.Capture().Balances["standing"]);
    Equal(2m, session.Capture().Balances["points"]);
}

static void Funding()
{
    var bill = new RuleBatch { Costs = [new("points", .1m), new("budget", 5m), new("cash", 5m)] };
    foreach (string shortfall in new[] { "budget", "cash" })
    {
        var session = new RuleSession([new("points", 1m),
            new("budget", shortfall == "budget" ? 4.99m : 10m),
            new("cash", shortfall == "cash" ? 4.99m : 10m)]);
        Reject(session, bill, InsufficientBalance, shortfall);
    }
    var shared = new RuleSession([new("x", .5m)]);
    Reject(shared, new() { Costs = [new("x", .25m), new("x", .251m)] }, InsufficientBalance, "x");
}

static void Charges()
{
    var session = new RuleSession([new("a", 5m), new("b", 2m)], initialMinute: 7);
    var start = new ResourceCost("a", Upfront: 2m, Upkeep: .001m, PeriodMinutes: 10);
    var running = new ResourceCost("b", Upkeep: .25m, PeriodMinutes: 6);
    Ok(session.Apply(new() { Costs = [start, running] }));
    ActiveCost[] active = [new(start, 7), new(running, 7)];
    Ok(session.AdvanceTo(16, active, UpkeepFirst));
    Equal(3m, session.Capture().Balances["a"]);
    Equal(1.75m, session.Capture().Balances["b"]);
    Ok(session.AdvanceTo(37, active, UpkeepFirst));
    Ok(session.AdvanceTo(37, active, UpkeepFirst));
    Equal(2.997m, session.Capture().Balances["a"]);
    Equal(.75m, session.Capture().Balances["b"]);
    Ok(session.AdvanceTo(100)); // Neither job is active during this interval.
    Equal(2.997m, session.Capture().Balances["a"]);
}

static void CatchUp()
{
    var session = new RuleSession([new("a", 1m, Cap: 2m, Growth: .75m, PeriodMinutes: 5)], initialMinute: 2);
    Ok(session.AdvanceTo(4));
    ActiveCost[] fees = [new(new("a", Upkeep: .25m, PeriodMinutes: 3), 4)];
    var stepped = RuleSession.Restore(session.Capture());
    Ok(session.AdvanceTo(26, fees, GrowthFirst));
    for (long minute = 5; minute <= 13; minute++)
        Ok(stepped.AdvanceTo(minute, fees, GrowthFirst));
    var saved = stepped.Capture();
    var restored = RuleSession.Restore(saved);
    for (long minute = 14; minute <= 26; minute++)
        Ok(stepped.AdvanceTo(minute, fees, GrowthFirst));
    Ok(restored.AdvanceTo(26, fees, GrowthFirst));
    Equal(1.5m, session.Capture().Balances["a"]);
    Equal(session.Capture().Balances["a"], stepped.Capture().Balances["a"]);
    Equal(session.Capture().Balances["a"], restored.Capture().Balances["a"]);
    Equal(13L, saved.CurrentMinute);
    Ok(restored.AdvanceTo(27));
    Equal(2m, restored.Capture().Balances["a"]);
    Equal(26L, stepped.Capture().CurrentMinute);
}

static void SameMinute()
{
    var session = new RuleSession([new("x", 1m, Cap: 1m, Growth: .5m, PeriodMinutes: 3)]);
    var branch = RuleSession.Restore(session.Capture());
    ActiveCost[] fees = [new(new("x", Upkeep: .2m, PeriodMinutes: 3), 0)];
    Ok(session.AdvanceTo(9, fees, GrowthFirst));
    Ok(branch.AdvanceTo(9, fees, UpkeepFirst));
    Equal(.8m, session.Capture().Balances["x"]);
    Equal(1m, branch.Capture().Balances["x"]);
}

static void MixedSchedules()
{
    foreach (var order in new[] { GrowthFirst, UpkeepFirst })
    for (int growth = 1; growth <= 5; growth++)
    for (int fee = 1; fee <= 7; fee++)
    for (int start = 1; start <= 6; start++)
    {
        var session = new RuleSession([new("x", .5m, Cap: 1m, Growth: .3m, PeriodMinutes: growth)], 1);
        Ok(session.AdvanceTo(start));
        ActiveCost[] active = [new(new("x", 0, .15m, fee), start), new(new("x", 0, .1m, 5), start)];
        var saved = session.Capture();
        var result = session.AdvanceTo(47, active, order);
        decimal expected = Math.Min(1m, .5m + (start - 1) / growth * .3m);
        long? failure = null;
        for (int minute = start + 1; minute <= 47; minute++)
        {
            decimal income = (minute - 1) % growth == 0 ? .3m : 0m;
            if (order == GrowthFirst)
                expected = Math.Min(1m, expected + income);
            if ((minute - start) % fee == 0)
                expected -= .15m;
            if ((minute - start) % 5 == 0)
                expected -= .1m;
            if (expected < 0)
            {
                failure = minute;
                break;
            }
            if (order == UpkeepFirst)
                expected = Math.Min(1m, expected + income);
        }
        if (failure.HasValue)
        {
            Equal(new RuleResult(InsufficientBalance, "x", failure), result);
            Equal(saved, session.Capture());
        }
        else
        {
            Ok(result);
            Equal(expected, session.Capture().Balances["x"]);
        }
    }
}

static void FailedUpkeep()
{
    var session = new RuleSession([new("x", 1m), new("y", 0m, Growth: .1m, PeriodMinutes: 1)]);
    ActiveCost[] fees = [new(new("x", Upkeep: .3m, PeriodMinutes: 4), 0)];
    var before = session.Capture();
    Equal(new RuleResult(InsufficientBalance, "x", 16), session.AdvanceTo(20, fees, GrowthFirst));
    Equal(before, session.Capture());
    Ok(session.AdvanceTo(15, fees, GrowthFirst));
    Equal(.1m, session.Capture().Balances["x"]);
    Equal(1.5m, session.Capture().Balances["y"]);
}

static void Overrides()
{
    var session = new RuleSession([new("x", 1m, Cap: 2m, Growth: .25m, PeriodMinutes: 2)]);
    Ok(session.AdvanceTo(2, new(resources: [new("x", Cap: 4m)])));
    Equal(1.25m, session.Capture().Balances["x"]);
    Ok(session.AdvanceTo(4, new(resources: [new("x", Growth: 1m)])));
    Equal(2m, session.Capture().Balances["x"]);
    Ok(session.AdvanceTo(6, new(resources: [new("x", Growth: 0m, Cap: 4m)])));
    Equal(2m, session.Capture().Balances["x"]);
    Ok(session.AdvanceTo(10, new(resources: [new("x", Growth: .4m, Cap: 4m)])));
    Equal(2.8m, session.Capture().Balances["x"]);
    Ok(session.AdvanceTo(12));
    Equal(2.8m, session.Capture().Balances["x"]); // A lower cap cannot turn a credit into a debit.
    Ok(session.Apply(new() { Costs = [new("x", 1m)] }));
    Ok(session.AdvanceTo(14));
    Equal(2m, session.Capture().Balances["x"]);
}

static void InvalidTerms()
{
    var session = new RuleSession([new("x", 1m)]);
    Reject(session, new() { Costs = [new("X", 1m)] }, UnknownAccount, "X");
    foreach (var cost in new ResourceCost[] { new("x", -1m), new("x", 0m, 1m),
        new("x", 0m, -1m, 1), new("x", 0m, 1m, 0) })
        Reject(session, new() { Costs = [cost] }, InvalidCost, "x");
    var saved = session.Capture();
    Equal(new RuleResult(InvalidOverride, "x"), session.AdvanceTo(10, new(resources: [new("x", Growth: 1m)])));
    Equal(new RuleResult(InvalidOverride, "x"), session.AdvanceTo(10, new(resources: [new("x", Cap: -1m)])));
    Equal(new RuleResult(InvalidOverride, "x"), session.AdvanceTo(10, new(resources: [new("x", Growth: -1m)])));
    Equal(new RuleResult(UnknownAccount, "z"), session.AdvanceTo(10, new(resources: [new("z", Cap: 3m)])));
    Equal(new RuleResult(InvalidCost, "x"), session.AdvanceTo(10, [new(new("x", 0, 1, 1), 1)], UpkeepFirst));
    Equal(new RuleResult(UnknownAccount, "z"), session.AdvanceTo(10, [new(new("z", 0, 1, 1), 0)], GrowthFirst));
    Equal(saved, session.Capture());
}

static void Inputs()
{
    Invalid(() => new RuleSession([new(" ", 0m)]));
    Invalid(() => new RuleSession([new("x", 0m), new("x", 1m)]));
    Invalid(() => new RuleSession([new("x", 0m), new("x", 0m)]));
    Invalid(() => new RuleContext(resources: [new("a"), new("a")]));
    Invalid(() => new RuleSession([new("x", -1m)]));
    Invalid(() => new RuleSession([new("x", 2m, Cap: 1m)]));
    Invalid(() => new RuleSession([new("x", 0m, Growth: 1m)]));
    Invalid(() => new RuleSession([new("x", 0m, PeriodMinutes: 0)]));
    Invalid(() => new RuleSession([], initialMinute: -1));
    ResourceAccount[] accounts = [new("x", 1m, Growth: 1m, PeriodMinutes: 1)];
    var session = new RuleSession(accounts);
    accounts[0] = new("z", 0m);
    Ok(session.AdvanceTo(2));
    Equal(3m, session.Capture().Balances["x"]);
    Invalid(() => session.AdvanceTo(1));
    Equal(2L, session.Capture().CurrentMinute);
}

static void Extremes()
{
    var capped = new RuleSession([new("y", 0, Cap: 2m, Growth: 1m, PeriodMinutes: 1)]);
    Ok(capped.AdvanceTo(long.MaxValue));
    Equal(2m, capped.Capture().Balances["y"]);
    var session = new RuleSession([new("x", decimal.MaxValue - 1, Growth: 1m, PeriodMinutes: 2)],
        initialMinute: long.MaxValue - 4);
    var saved = session.Capture();
    Equal(new RuleResult(NumericOverflow, "x", long.MaxValue), session.AdvanceTo(long.MaxValue));
    Equal(saved, session.Capture());
    Ok(session.AdvanceTo(long.MaxValue, new(resources: [new("x", Cap: decimal.MaxValue)])));
    Equal(decimal.MaxValue, session.Capture().Balances["x"]);
    Equal(long.MaxValue, session.Capture().CurrentMinute);
    Reject(session, new() { Costs = [new("x", .001m)] }, NumericOverflow, "x");
}

static void Visibility()
{
    var session = new RuleSession([new("x", 3m)], flags: ["known"]);
    var visible = new RuleBatch { Requires = new Flag("known") };
    var action = new RuleBatch
    {
        Requires = new All([visible.Requires, new Permission("issue"), new ExternalState("open")]),
        Costs = [new("x", 1m)],
        Effects = [new SetFlag("known", false), new SetFlag("done", true)]
    };
    var before = session.Capture();
    Ok(session.Check(visible));
    Reject(session, action, PermissionDenied, "issue", new(states: new Dictionary<string, bool> { ["open"] = true }));
    var context = new RuleContext(permissions: ["issue"], states: new Dictionary<string, bool> { ["open"] = true });
    Ok(session.Check(action, context));
    Equal(before, session.Capture());
    Ok(session.Apply(action, context));
    Equal(2m, session.Capture().Balances["x"]);
    Equal("done", session.Capture().Flags.Single());
    Reject(session, visible, FlagMissing, "known");
}

static void Thresholds()
{
    var session = new RuleSession([new("limit", 2.25m), new("wallet", 2.25m)]);
    var threshold = new RuleBatch { Requires = new AtLeast("limit", 2.25m) };
    Ok(session.Check(threshold));
    Ok(session.Apply(threshold));
    Reject(session, new() { Requires = new AtLeast("limit", 2.251m) }, BelowThreshold, "limit");
    Ok(session.Apply(threshold with { Costs = [new("wallet", 2.25m)] }));
    Equal(2.25m, session.Capture().Balances["limit"]);
    Equal(0m, session.Capture().Balances["wallet"]);
}

static void Composition()
{
    var session = new RuleSession([new("x", .5m)], flags: ["a"]);
    var context = new RuleContext(states: new Dictionary<string, bool> { ["closed"] = false });
    var group = new All([new Not(new ExternalState("closed")), new Flag("a"),
        new Any([new Permission("special"), new AtLeast("x", .5m)])]);
    Ok(session.Check(new() { Requires = group }, context));
    Reject(session, new() { Requires = new Not(new Flag("a")) }, NegatedConditionMet, "a");
    Reject(session, new() { Requires = new ExternalState("closed") }, StateInactive, "closed", context);
    Reject(session, new() { Requires = new Any([new Flag("b"), new AtLeast("x", 1m)]) }, NoAlternative, null);
    Ok(session.Check(new() { Requires = new All([]) }));
    Reject(session, new() { Requires = new Any([]) }, NoAlternative, null);
}

static void MissingInputs()
{
    var session = new RuleSession([], flags: ["known"]);
    Reject(session, new() { Requires = new Not(new AtLeast("missing", 0m)) }, UnknownAccount, "missing");
    Reject(session, new() { Requires = new Not(new ExternalState("unknown")) }, UnknownState, "unknown");
    Reject(session, new() { Requires = new Any([new Flag("known"), new AtLeast("bad", 0m)]) }, UnknownAccount, "bad");
    Reject(session, new() { Requires = new Not(new All([new Flag("absent"), new ExternalState("bad")])) },
        UnknownState, "bad");
}

static void Recheck()
{
    var session = new RuleSession([new("x", 2m)]);
    var allowed = new RuleContext(permissions: ["work"]);
    var batch = new RuleBatch { Requires = new Permission("work"), Costs = [new("x", 2m)] };
    Ok(session.Check(batch, allowed));
    Reject(session, batch, PermissionDenied, "work");
    Ok(session.Apply(new() { Costs = [new("x", .25m)] }));
    Reject(session, batch, InsufficientBalance, "x", allowed);
}

static void OrderedEffects()
{
    var session = new RuleSession([new("x", 2m, Cap: 2m)]);
    var batch = new RuleBatch
    {
        Requires = new AtLeast("x", 2m),
        Costs = [new("x", 1m)],
        Effects = [new ChangeResource("x", 4m), new SetFlag("a", true),
            new ChangeResource("x", -.75m), new SetFlag("a", false)]
    };
    var before = session.Capture();
    var context = new RuleContext(resources: [new("x", Cap: 3m)]);
    Ok(session.Check(batch, context));
    Equal(before, session.Capture());
    Ok(session.Apply(batch, context));
    Equal(2.25m, session.Capture().Balances["x"]);
    Equal(0, session.Capture().Flags.Count);
    Reject(session, new() { Costs = [new("x", 3m)], Effects = [new ChangeResource("x", 1m)] },
        InsufficientBalance, "x");
}

static void AtomicEffects()
{
    var session = new RuleSession([new("cash", 3m), new("x", 0m), new("y", decimal.MaxValue)], flags: ["old"]);
    foreach (var (delta, failure) in new[]
    {
        (new ChangeResource("x", -1.01m), InsufficientBalance),
        (new ChangeResource("y", 1m), NumericOverflow),
        (new ChangeResource("missing", 1m), UnknownAccount)
    })
    {
        var batch = new RuleBatch
        {
            Costs = [new("cash", 3m)],
            Effects = [new SetFlag("old", false), new SetFlag("new", true), new ChangeResource("x", 1m),
                delta, new ChangeResource("x", 1m)]
        };
        Reject(session, batch, failure, delta.Id);
    }
}

static void Branches()
{
    string[] flags = ["before"];
    string[] permissions = ["start"];
    var states = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase) { ["ready"] = true };
    var context = new RuleContext(permissions: permissions, states: states);
    var session = new RuleSession([new("x", 2m, Growth: .25m, PeriodMinutes: 3)], flags: flags);
    flags[0] = permissions[0] = "mutated";
    states.Clear();
    Ok(session.AdvanceTo(2));
    var before = session.Capture();
    var branch = RuleSession.Restore(before);
    var batch = new RuleBatch
    {
        Requires = new All([new Flag("before"), new Permission("start"), new ExternalState("ready")]),
        Costs = [new("x", .75m)],
        Effects = [new SetFlag("before", false), new SetFlag("after", true)]
    };
    Reject(session, new() { Requires = new ExternalState("READY") }, UnknownState, "READY", context);
    Ok(session.Apply(batch, context));
    Ok(session.AdvanceTo(3));
    Equal(1.5m, session.Capture().Balances["x"]);
    Equal("after", session.Capture().Flags.Single());
    Ok(branch.Check(batch, context));
    Ok(branch.AdvanceTo(6));
    Equal(2.5m, branch.Capture().Balances["x"]);
    Equal("before", branch.Capture().Flags.Single());
    Equal(2m, before.Balances["x"]);
    Equal("before", before.Flags.Single());
    var replay = RuleSession.Restore(before);
    Ok(replay.Apply(batch, context));
    Ok(replay.AdvanceTo(3));
    Equal(session.Capture().Balances["x"], replay.Capture().Balances["x"]);
    Equal(true, session.Capture().Flags.SetEquals(replay.Capture().Flags));
}

static void StartAndResume()
{
    var session = new RuleSession([
        new("points", 1m, Cap: 1m, Growth: .1m, PeriodMinutes: 4),
        new("limit", 2m), new("cash", 2m)], initialMinute: 3);
    Ok(session.AdvanceTo(5));
    var context = new RuleContext(resources: [new("points", Growth: .25m)], permissions: ["run"]);
    var job = new RuleBatch
    {
        Requires = new All([new Permission("run"), new AtLeast("limit", 2m), new Not(new Flag("busy"))]),
        Costs = [new("points", Upfront: .5m, Upkeep: .5m, PeriodMinutes: 3), new("cash", 2m)],
        Effects = [new SetFlag("busy", true)]
    };
    Ok(session.Check(job, context));
    Ok(session.Apply(job, context));

    // The instance owner retains the fee and its original start alongside the rules checkpoint.
    ActiveCost[] active = [new(job.Costs[0], session.Capture().CurrentMinute)];
    Ok(session.AdvanceTo(10, active, GrowthFirst, context));
    var saved = session.Capture();
    Equal(.25m, saved.Balances["points"]);
    Equal(0m, saved.Balances["cash"]);
    Equal(2m, saved.Balances["limit"]);
    var resumed = RuleSession.Restore(saved);
    Equal(new RuleResult(InsufficientBalance, "points", 14), resumed.AdvanceTo(15, active, GrowthFirst, context));
    Equal(saved, resumed.Capture());
    Ok(resumed.AdvanceTo(11, active, GrowthFirst, context));
    Equal(0m, resumed.Capture().Balances["points"]);
    Equal(true, resumed.Capture().Flags.Contains("busy"));

    Ok(session.Apply(new() { Effects = [new SetFlag("busy", false)] }));
    Ok(session.AdvanceTo(15, context));
    Equal(.75m, session.Capture().Balances["points"]);
    Equal(true, resumed.Capture().Flags.Contains("busy"));
}

static void Repeat()
{
    var session = new RuleSession([new("x", 1m)]);
    var job = new RuleBatch { Costs = [new("x", .5m)], Effects = [new SetFlag("running", true)] };
    Ok(session.Apply(job));
    Ok(session.Apply(job));
    Equal(0m, session.Capture().Balances["x"]);
    Equal("running", session.Capture().Flags.Single());
}

static void InvalidDefinitions()
{
    var session = new RuleSession([new("x", 1m)]);
    Invalid(() => new RuleSession([], flags: [" "]));
    Invalid(() => new RuleContext(permissions: [""]));
    Invalid(() => new RuleContext(states: new Dictionary<string, bool> { [" "] = true }));
    Invalid(() => session.Check(new() { Effects = default }));
    Invalid(() => session.Apply(new() { Costs = default }));
    Reject(session, new() { Requires = new Not(new Flag(" ")) }, InvalidCondition, " ");
    Reject(session, new() { Requires = new All(default) }, InvalidCondition, null);
    Reject(session, new() { Requires = new Not(null!) }, InvalidCondition, null);
    Reject(session, new() { Requires = new AtLeast("x", -.1m) }, InvalidCondition, "x");
    Reject(session, new() { Costs = [new("x", 1m)], Effects = [new SetFlag("", true)] }, InvalidEffect, "");
    Reject(session, new() { Effects = [null!] }, InvalidEffect, null);
}

static void Reject(RuleSession session, RuleBatch batch, RuleFailure failure, string? id, RuleContext? context = null)
{
    var before = session.Capture();
    var expected = new RuleResult(failure, id);
    Equal(expected, session.Check(batch, context));
    Equal(expected, session.Apply(batch, context));
    Equal(before, session.Capture());
}

static void Ok(RuleResult result) => Equal(RuleFailure.None, result.Failure);

static void Invalid(Action action)
{
    try { action(); }
    catch (ArgumentException) { return; }
    throw new InvalidOperationException("Accepted invalid input.");
}

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"Expected {expected}, got {actual}.");
}
