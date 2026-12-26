using System.Runtime.CompilerServices;
using Nolan.Core.Chance;
using Nolan.Core.Decisions;
using Nolan.Core.Operations;
using Nolan.Core.Rules;
using Nolan.Core.Statuses;
using static Nolan.Content.Examples.GranaryExample;
using static Nolan.Core.Decisions.DecisionBlock;

internal static class Program
{
    // 与 Chance 独立测试使用同一组已知输入。判定用实际实例和阶段，不由调用方指定成败。
    private const ulong OrdinarySeed = 0;
    private static readonly ChanceId Roll = new(FirstRequest, Review);
    private static readonly OperationDefinition Work = Scenario.Operations.Single(x => x.Key == Project);

    private static int Main()
    {
        Action[] cases =
        [
            ShortPoints, ShortBudget, ShortCash, ShortLocal, ExactFunding, StartGrantRollback, BothEntries, FreshChecks,
            PendingAndResubmission, AnswerSettlement, BeforeReview, UndeliveredReport, OrdinaryCompletion, CompletionAndCooldown,
            NoAffordableAnswer, WaitingBlocksSpending, HiddenGrowth, FollowUpRechecksStatus,
            Checkpoints, StatusAndResourceBoundaries, LateRefusal, InvalidGrant,
            IndependentProjects
        ];
        int failed = 0;
        foreach (var test in cases)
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
        Console.WriteLine($"Operations tests passed {cases.Length - failed}/{cases.Length}");
        return failed == 0 ? 0 : 1;
    }

    private static void ShortPoints() => Shortage(Points, 24.99m);
    private static void ShortBudget() => Shortage(Budget, 19999.99m);
    private static void ShortCash() => Shortage(Cash, 19999.99m);
    private static void ShortLocal() => Shortage(Local, 9999.99m);

    private static void Shortage(string id, decimal available)
    {
        var scenario = Scenario with
        {
            Accounts = [.. Scenario.Accounts.Select(x => x.Resource.Id == id
                ? x with { Resource = x.Resource with { InitialBalance = available } } : x)]
        };
        var session = new OperationSession(scenario, DemoSeed);
        var before = session.Capture();
        Check(session.Query(Project) is { Block: Conditions } view && view.PublicReasonKey == id);
        Check(session.Start(Project, FirstRequest) == Conditions);
        Unchanged(session, before);
        Check(before.Decisions.Instances.IsEmpty && before.Statuses.Sources.IsEmpty && before.Chance.Results.IsEmpty);
    }

    private static void ExactFunding()
    {
        var costs = Work.Start.Costs.ToDictionary(c => c.AccountId, c => c.Upfront);
        var scenario = Scenario with
        {
            Accounts = [.. Scenario.Accounts.Select(x => x with
                { Resource = x.Resource with { InitialBalance = costs.GetValueOrDefault(x.Resource.Id) } })]
        };
        var session = Running(scenario);
        Check(session.Capture().Rules.Balances.Values.All(x => x == 0));
        Check(session.Query(Project)?.Block == InProgress);
    }

    private static void BothEntries()
    {
        var session = new OperationSession(Scenario, DemoSeed);
        IPlayerOperations city = session, overview = session;
        var byCity = new DecisionKey(Expansion, City);
        var byOverview = new DecisionKey(Project.DefinitionId, Project.TargetId);
        Check(city.Query(byCity) == overview.Query(byOverview));
        Check(city.Query(byCity) is { Block: None, AssessmentKey: "较低" });
        Check(city.Account(Freight)?.Growth?.Value == 100m);
        Check(city.Start(byCity, FirstRequest) == None);
        var paid = session.Capture();
        Check(overview.Query(byOverview)?.Active is { InstanceId: FirstRequest, DueAt: FinishAt });
        Check(overview.Start(byOverview, "again") == InProgress);
        Unchanged(session, paid);
        Check(city.Account(Points)?.Balance == 35m && city.Account(Budget)?.Balance == 30000m);
        Check(city.Account(Cash)?.Balance == 25000m && city.Account(Local)?.Balance == 12000m);
        Check(city.Account(Freight)?.Growth?.Value == 80m);
        Check(city.Statuses(City).Single() is { StatusId: Restricted, SourceId: Expansion });
        Check(paid.Decisions.Instances.Count == 1 && paid.Chance.Results.IsEmpty);
    }

    private static void StartGrantRollback()
    {
        var invalid = Work with { During = Work.During! with { Stages = [new("temporary", long.MaxValue)] } };
        var session = new OperationSession(Scenario with { Operations = [invalid] }, DemoSeed, initialMinute: 1);
        var before = session.Capture();
        try { session.Start(Project, FirstRequest); }
        catch (OverflowException)
        {
            Unchanged(session, before);
            Check(session.Query(Project)?.Block == None && before.Decisions.Next is null);
            Check(session.Account(Points)?.Balance == 60m && session.Statuses(City).IsEmpty);
            return;
        }
        throw new InvalidOperationException("Expected invalid starting status to roll back the paid start.");
    }

    private static void FreshChecks()
    {
        var closed = new OperationSession(Scenario with { Permissions = [] }, DemoSeed);
        Check(closed.Query(Project) is { Block: Conditions, PublicReasonKey: null });
        Check(closed.Start(Project, FirstRequest) == Conditions);
        var other = new OperationDefinition(new("other", 0, DecisionOutcome.Success, []), City)
        {
            Start = new() { Costs = [new(Points, 40m)] }
        };
        var session = new OperationSession(Scenario with { Operations = [.. Scenario.Operations, other] }, DemoSeed);
        Check(session.Query(FollowUp) is null && session.Start(FollowUp, "early") == Unavailable);
        Check(session.Query(new(Expansion, "other-city")) is null);
        Check(session.Query(Project)?.Block == None && session.Start(other.Key, "other") == None);
        var changed = session.Capture();
        Check(session.Start(Project, FirstRequest) == Conditions);
        Unchanged(session, changed);
    }

    private static void PendingAndResubmission()
    {
        var session = Running();
        Check(session.AdvanceTo(60 * Day) == None);
        At(session, ReviewAt);
        var wait = session.Capture();
        var prompt = session.Pending!;
        Check(prompt.InstanceId == FirstRequest && prompt.StageId == Report);
        Check(prompt.Options.SequenceEqual([Reroute, Stagger]) && wait.Chance.Results[Roll].Succeeded);
        Check(session.AdvanceNext() == Waiting && session.AdvanceTo(FinishAt) == Waiting);
        Check(session.Answer("other", Report, Reroute) == Stale);
        Check(session.Answer(FirstRequest, Review, Reroute) == Stale);
        Check(session.Answer(FirstRequest, Report, "unknown") == Denied);
        Unchanged(session, wait);

        var retry = OperationSession.RestoreForPlayer(wait, OrdinarySeed);
        SameQuestion(retry, session);
        Check(retry.Capture().Chance.Results[Roll] == wait.Chance.Results[Roll]);
        Check(retry.Answer(FirstRequest, Report, Stagger) == None);
        var answered = retry.Capture();
        Check(retry.Answer(FirstRequest, Report, Reroute) == Stale);
        Unchanged(retry, answered);
        Check(session.Answer(FirstRequest, Report, Reroute) == None);
        Check(session.Capture().Decisions.Instances[FirstRequest].Stages[^1].AnswerId == Reroute);
        Check(answered.Decisions.Instances[FirstRequest].Stages[^1].AnswerId == Stagger);
        Check(session.Capture().Rules.Flags.SetEquals([DetourOrder]) && answered.Rules.Flags.SetEquals([TimetableOrder]));
        Check(wait.Rules.Flags.IsEmpty);
        Check(wait.Decisions.Waiting != null && retry.Pending is null && session.Pending is null);
    }

    private static void AnswerSettlement()
    {
        var incident = Work.Incident!;
        var priced = incident with
        {
            Options =
            [
                new(Reroute, new() { Costs = [new(Points, 2m), new(Local, 12001m)] }),
                new(Stagger, new() { Costs = [new(Points, 1m)], Effects = [new Effect.SetFlag(TimetableOrder, true)] })
            ]
        };
        var session = Running(Scenario with { Operations = [Work with { Incident = priced }] });
        Check(session.AdvanceTo(FinishAt) == None);
        var wait = session.Capture();
        Check(session.Answer(FirstRequest, Report, Reroute) == Conditions);
        Unchanged(session, wait);
        Check(session.Pending != null && session.Account(Points)?.Balance == 35m);
        Check(session.Answer(FirstRequest, Report, Stagger) == None);
        var accepted = OperationSession.RestoreForReplay(session.Capture());
        Check(accepted.Answer(FirstRequest, Report, Stagger) == Stale);
        Check(accepted.AdvanceTo(FinishAt) == None && accepted.Account(Points)?.Balance == 34m);
        Check(accepted.Capture().Rules.Flags.SetEquals([TimetableOrder, Archive]));
    }

    private static void BeforeReview()
    {
        var session = Running();
        Check(session.AdvanceTo(ReviewAt - 1) == None);
        var saved = session.Capture();
        Check(saved.Chance.Results.IsEmpty && saved.Decisions.Next?.StageId == Review);
        var replay = OperationSession.RestoreForReplay(saved);
        var retry = OperationSession.RestoreForPlayer(saved, OrdinarySeed);
        foreach (var branch in new[] { session, replay, retry })
            Check(branch.AdvanceTo(FinishAt) == None);
        SameQuestion(session, replay);
        Check(replay.Capture().Chance.Seed == DemoSeed && replay.Capture().Chance.Results[Roll].Succeeded);
        Check(retry.Pending == null && !retry.Capture().Chance.Results[Roll].Succeeded);
        At(retry, FinishAt);
        Check(saved.Chance.Results.IsEmpty && saved.Rules.CurrentMinute == ReviewAt - 1);
    }

    private static OperationDefinition PricedAnswers(decimal points)
    {
        var incident = Work.Incident!;
        var options = incident.Options.Select(option => option with
        {
            Result = option.Result with { Costs = [new(Points, points)] }
        });
        return Work with { Incident = incident with { Options = [.. options] } };
    }

    private static void NoAffordableAnswer()
    {
        var scenario = Scenario with { Operations = [PricedAnswers(1000m)] };
        var session = Running(scenario);
        var paid = session.Capture();
        RejectDelivery(session);
        Unchanged(session, paid);
        Check(paid.Chance.Results.IsEmpty && session.Account(Freight)?.Balance == 0m);

        Check(session.AdvanceNext() == None);
        var buffer = session.Capture();
        RejectDelivery(session);
        Unchanged(session, buffer);
        Check(buffer.Chance.Results[Roll].Succeeded && buffer.Decisions.Next?.StageId == Report);
        var retry = OperationSession.RestoreForPlayer(buffer, OrdinarySeed);
        RejectDelivery(retry);
        Check(retry.Capture().Chance.Results[Roll].Succeeded);
        var ordinary = Running(scenario, OrdinarySeed);
        Check(ordinary.AdvanceTo(FinishAt) == None && ordinary.Pending is null);

        static void RejectDelivery(OperationSession branch)
        {
            try { branch.AdvanceTo(FinishAt); }
            catch (InvalidOperationException error) when (error.Message.Contains(FirstRequest) && error.Message.Contains(Report))
            {
                Check(branch.Pending == null);
                return;
            }
            throw new InvalidOperationException("Expected a diagnostic for an unanswerable choice.");
        }
    }

    private static void WaitingBlocksSpending()
    {
        var spending = new OperationDefinition(new("spend", 0, DecisionOutcome.Success, []), City)
        {
            Start = new() { Costs = [new(Points, 35m)] }
        };
        var session = Running(Scenario with { Operations = [PricedAnswers(1m), Scenario.Operations.Last(), spending] });
        Check(session.Query(spending.Key)?.Block == None && session.AdvanceTo(FinishAt) == None);
        var waiting = session.Capture();
        Check(session.Query(spending.Key)?.Block == Waiting && session.Start(spending.Key, "extra") == Waiting);
        Check(session.Query(FollowUp) == null && session.Start(FollowUp, "hidden") == Unavailable);
        Check(session.Query(Project) is { Block: InProgress, Active.WaitingStageId: Report });
        Check(session.Start(Project, "again") == InProgress);
        Unchanged(session, waiting);
        Check(session.Answer(FirstRequest, Report, Stagger) == None && session.Account(Points)?.Balance == 34m);
        Check(session.Query(spending.Key)?.Block == Conditions);
    }

    private static void HiddenGrowth()
    {
        var scenario = Scenario with
        {
            Accounts = [.. Scenario.Accounts, new(new("other", 0m, Growth: 5m, PeriodMinutes: Day), true, City)],
            Statuses = [.. Scenario.Statuses.Select(x => x.Id == Restricted ? x with { IsPublic = false } : x)]
        };
        var session = Running(scenario, OrdinarySeed);
        Check(session.Statuses(City).IsEmpty && session.Account(Freight) is { Balance: 0m, Growth: null });
        Check(session.Account("other")?.Growth?.Value == 5m);
        Check(session.AdvanceTo(Day) == None && session.Account(Freight) is { Balance: 80m, Growth: null });
        Check(session.AdvanceTo(FinishAt) == None && session.Account(Freight)?.Growth?.Value == 110m);
    }

    private static void UndeliveredReport()
    {
        var major = Running();
        var ordinary = OperationSession.RestoreForPlayer(major.Capture(), OrdinarySeed);
        foreach (var branch in new[] { major, ordinary })
        {
            Check(branch.AdvanceNext() == None);
            At(branch, ReviewAt);
            Check(branch.Pending is null && branch.Capture().Decisions.Next?.StageId == Report);
            Check(branch.Account(Freight)?.Balance == 1600m);
        }
        var buffer = major.Capture();
        Check(buffer.Chance.Results[Roll].Succeeded && !ordinary.Capture().Chance.Results[Roll].Succeeded);
        Check(major.Query(Project) == ordinary.Query(Project) && major.Query(Project)?.Active?.WaitingStageId == null);
        var player = OperationSession.RestoreForPlayer(buffer, OrdinarySeed);
        Check(player.Pending is null && player.AdvanceNext() == None);
        Check(player.Pending?.StageId == Report && player.Capture().Chance.Results.Single().Value == buffer.Chance.Results[Roll]);
        var other = OperationSession.RestoreForPlayer(ordinary.Capture(), DemoSeed);
        Check(other.AdvanceTo(FinishAt) == None && other.Pending == null);
        Check(!other.Capture().Chance.Results.Single().Value.Succeeded);
        Unchanged(major, buffer);
    }

    private static void OrdinaryCompletion()
    {
        var session = Running(seed: OrdinarySeed);
        Check(session.AdvanceTo(ReviewAt) == None && session.Pending is null);
        var progress = session.Capture().Decisions.Instances[FirstRequest];
        Check(progress.Stages.Length == 2 && progress.Stages[^1] is { RequiresChoice: false, AnswerId: null });
        Check(session.Answer(FirstRequest, Report, Reroute) == Stale);
        Check(session.AdvanceTo(FinishAt) == None);
        Check(session.Capture().Decisions.Instances[FirstRequest].Outcome == DecisionOutcome.Success);
        Check(session.Capture().Chance.Results.Count == 1);
    }

    private static void CompletionAndCooldown()
    {
        var counted = Work with
        {
            Finish = Work.Finish with { Effects = [.. Work.Finish.Effects, new Effect.ChangeResource("counter", 1m)] }
        };
        var session = Running(Scenario with
        {
            Accounts = [.. Scenario.Accounts, new(new("counter", 0m), IsPublic: false)],
            Operations = [counted, .. Scenario.Operations.Where(x => x != Work)]
        });
        Check(session.AdvanceTo(FinishAt) == None && session.Answer(FirstRequest, Report, Reroute) == None);
        Check(session.AdvanceTo(FinishAt - 1) == None && session.Query(FollowUp) is null);
        Check(session.AdvanceTo(FinishAt) == None);
        At(session, FinishAt);
        Check(session.Statuses(City).Single().StatusId == Expanded);
        Check(session.Account(Freight) is { Balance: 3600m, Growth.Value: 110m });
        Check(session.Account("counter") is null && session.Capture().Rules.Balances["counter"] == 1m);
        Check(session.Query(FollowUp)?.Block == None && session.Capture().Rules.Flags.Contains(Archive));
        Check(session.Query(Project) is { Block: CoolingDown, CooldownUntil: 47 * Day });
        var finished = session.Capture();
        Check(session.Start(Project, "second") == CoolingDown);
        Unchanged(session, finished);

        var replay = OperationSession.RestoreForReplay(finished);
        Check(replay.AdvanceTo(FinishAt) == None && replay.AdvanceTo(47 * Day - 1) == None);
        Check(replay.Account(Freight)?.Balance == 3710m && replay.Start(Project, "second") == CoolingDown);
        Check(replay.AdvanceTo(47 * Day) == None && replay.Query(Project)?.Block == None);
        Check(replay.Capture().Rules.Balances["counter"] == 1m && replay.Capture().Decisions.Instances.Count == 1);
        Check(replay.Start(Project, FirstRequest) == InvalidInstance && replay.Start(Project, "second") == None);
        Check(replay.AdvanceTo(47 * Day + ReviewAt) == None);
        Check(replay.Capture().Chance.Results.ContainsKey(new("second", Review)));
        Check(replay.Capture().Chance.Results.Count == 2 && replay.Account(Points)?.Balance == 10m);
        Unchanged(session, finished);
    }

    private static void FollowUpRechecksStatus()
    {
        var shortLived = Work with { Completed = Work.Completed! with { Stages = [new("open", 3)] } };
        var session = Running(Scenario with { Operations = [shortLived, Scenario.Operations.Last()] }, OrdinarySeed);
        Check(session.AdvanceTo(FinishAt) == None && session.Query(FollowUp)?.Block == None);
        var allowed = OperationSession.RestoreForReplay(session.Capture());
        Check(allowed.Start(FollowUp, "survey") == None && allowed.Query(FollowUp)?.Block == AlreadyFinished);
        Check(session.AdvanceNext() == None);
        At(session, FinishAt + 3);
        Check(session.Statuses(City).IsEmpty && session.Start(FollowUp, "survey") == Conditions);
        Check(session.Query(FollowUp) is { Block: Conditions, PublicReasonKey: null });
    }

    private static void Checkpoints()
    {
        const long manual = 7 * Day + 43, syntheticMonthStart = 30 * Day;
        var fast = Running(seed: OrdinarySeed);
        var stepped = OperationSession.RestoreForReplay(fast.Capture());
        Check(fast.AdvanceTo(FinishAt + Day) == None);
        Check(stepped.AdvanceTo(manual) == None);
        var save = stepped.Capture();
        var resumed = OperationSession.RestoreForReplay(save);
        Check(resumed.AdvanceNext() == None && resumed.AdvanceNext() == None);
        Check(resumed.AdvanceTo(syntheticMonthStart) == None);
        var month = resumed.Capture();
        Check(stepped.AdvanceTo(syntheticMonthStart) == None);
        SameProgress(stepped, resumed);
        Check(month.Rules.Balances[Freight] == 2400m && month.Decisions.Next?.Minute == FinishAt);
        var restored = OperationSession.RestoreForReplay(month);
        Check(restored.AdvanceNext() == None && restored.AdvanceTo(FinishAt + Day) == None);
        SameProgress(fast, restored);
        Check(save.Rules.CurrentMinute == manual && save.Chance.Results.IsEmpty);
        Check(month.Rules.CurrentMinute == syntheticMonthStart && !month.Rules.Flags.Contains(Archive));
    }

    private static void StatusAndResourceBoundaries()
    {
        var staged = Work with
        {
            Start = Work.Start with { Costs = [.. Work.Start.Costs, new(Points, Upkeep: .1m, PeriodMinutes: Day)] },
            During = Work.During! with { Stages = [Work.During.Stages[0] with { DurationMinutes = 10 * Day }, new("clear")] }
        };
        var fast = Running(Scenario with { Operations = [staged] }, OrdinarySeed);
        var steps = OperationSession.RestoreForReplay(fast.Capture());
        Check(steps.AdvanceNext() == None && steps.Account(Freight) is { Balance: 800m, Growth.Value: 100m });
        At(steps, 10 * Day);
        Check(fast.AdvanceTo(FinishAt + Day) == None && steps.AdvanceTo(FinishAt + Day) == None);
        SameProgress(fast, steps);
        Check(fast.Account(Freight)?.Balance == 4410m && fast.Account(Points)?.Balance == 30.5m);
    }

    private static void LateRefusal()
    {
        var failing = Work with
        {
            Finish = new() { Effects = [new Effect.SetFlag(Archive, true), new Effect.ChangeResource(Local, -12001m)] }
        };
        var session = Running(Scenario with { Operations = [failing] }, OrdinarySeed);
        var paid = session.Capture();
        Check(session.AdvanceTo(FinishAt) == Conditions);
        Unchanged(session, paid);
        Check(session.Pending is null && paid.Chance.Results.IsEmpty && session.Statuses(City).Single().StatusId == Restricted);
        Check(session.AdvanceNext() == None);
        var buffer = session.Capture();
        Check(session.AdvanceTo(FinishAt) == Conditions);
        Unchanged(session, buffer);
        Check(buffer.Decisions.Next?.StageId == Report && buffer.Chance.Results.Count == 1);
    }

    private static void InvalidGrant()
    {
        var overflow = Work with { Completed = Work.Completed! with { Stages = [new("open", long.MaxValue)] } };
        var session = Running(Scenario with { Operations = [overflow] }, OrdinarySeed);
        var before = session.Capture();
        try { session.AdvanceTo(FinishAt); }
        catch (OverflowException)
        {
            Unchanged(session, before);
            Check(before.Statuses.Sources.Count == 1 && before.Chance.Results.IsEmpty && !before.Rules.Flags.Contains(Archive));
            return;
        }
        throw new InvalidOperationException("Expected grant expiry overflow.");
    }

    private static void IndependentProjects()
    {
        var alternate = new OperationDefinition(new("check", 3, DecisionOutcome.Success, []), "another-target")
        {
            Start = new() { Costs = [new(Points, 1m)] },
            Finish = new() { Effects = [new Effect.SetFlag("other-record", true)] }
        };
        var session = new OperationSession(Scenario with { Operations = [Work, alternate] }, DemoSeed, initialMinute: 9);
        Check(session.Start(Project, FirstRequest) == None && session.Start(alternate.Key, "parallel") == None);
        Check(session.AdvanceTo(FinishAt + 9) == None);
        At(session, ReviewAt + 9);
        Check(session.Capture().Rules.Flags.SetEquals(["other-record"]) && session.Account(Points)?.Balance == 34m);
        Check(session.Capture().Decisions.Instances["parallel"].CompletedAt == 12);
        Check(session.Pending?.InstanceId == FirstRequest && session.Account(Freight)?.Balance == 1600m);
    }

    private static OperationSession Running(OperationScenario? scenario = null, ulong seed = DemoSeed)
    {
        var session = new OperationSession(scenario ?? Scenario, seed);
        Check(session.Start(Project, FirstRequest) == None);
        return session;
    }

    private static void At(OperationSession session, long minute)
    {
        var save = session.Capture();
        Check(session.CurrentMinute == minute && save.Decisions.Timeline.CurrentMinute == minute);
        Check(save.Rules.CurrentMinute == minute && save.Statuses.CurrentMinute == minute);
    }

    private static void SameProgress(OperationSession left, OperationSession right)
    {
        var a = left.Capture();
        var b = right.Capture();
        At(right, left.CurrentMinute);
        Check(a.Rules.Balances.Count == b.Rules.Balances.Count && !a.Rules.Balances.Except(b.Rules.Balances).Any());
        Check(a.Rules.Flags.SetEquals(b.Rules.Flags) && a.Chance.Results.Single().Equals(b.Chance.Results.Single()));
        Check(a.Decisions.Timeline.PendingEvents.SequenceEqual(b.Decisions.Timeline.PendingEvents));
        Check(a.Decisions.Instances[FirstRequest].Stages.SequenceEqual(b.Decisions.Instances[FirstRequest].Stages));
        Check(left.Query(Project) == right.Query(Project) && left.Pending == right.Pending);
        Check(a.Statuses.Sources.SequenceEqual(b.Statuses.Sources));
    }

    private static void SameQuestion(OperationSession left, OperationSession right)
    {
        var a = left.Pending!;
        var b = right.Pending!;
        Check(a.InstanceId == b.InstanceId && a.StageId == b.StageId && a.Options.SequenceEqual(b.Options));
    }

    private static void Unchanged(OperationSession session, OperationSnapshot before) =>
        Check(ReferenceEquals(session.Capture(), before));

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
            throw new InvalidOperationException(expression);
    }
}
