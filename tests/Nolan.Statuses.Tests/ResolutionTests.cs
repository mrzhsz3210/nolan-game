using Nolan.Core.Statuses;
using static Nolan.Core.Statuses.StatusChangeKind;

internal static partial class Program
{
    private static void PermanentFlagsPrehistoryAndPublicSources()
    {
        var session = new StatusSession(
        [
            new("story", "geography"),
            new("record", "flag") { IsPublic = false }
        ]);
        var story = Grant("story", source: "internal", target: "city.a") with
        {
            PublicSourceId = "origin",
            Preexisting = true
        };
        Check(session.Apply(story).IsEmpty);
        Check(session.Apply(story with { Preexisting = false }).IsEmpty);
        var flag = new StatusGrant(Key("record", target: "city.a"),
            [new("active") { Flags = ["condition"] }]);
        session.Apply(flag);
        session.Apply(Grant("story", target: "person.a"));
        Check(session.AdvanceTo(long.MaxValue).IsEmpty && session.NextChangeMinute == null);
        var view = session.Query("city.a").Single();
        Check(view.SourceId == "origin" && view.CategoryId == "geography" && view.Modifiers.IsEmpty);
        Check(session.EffectiveSources("city.a", "record").Single().Flags.Single() == "condition");
        Check(session.Query("person.a").Single().SourceId == "a" && session.Query(Target).IsEmpty);
        Check(session.Remove(story.Key).Single().Kind == Removed);
        Check(!session.Apply(story with { Preexisting = false }).Single().IsFirstAcquisition);
    }

    private static void AdditiveAndConfiguredMerge()
    {
        var sum = new StatusSession([new("fee", "trait")]);
        var weighted = new StatusSession([new("fee", "trait", StatusStacking.Weighted)
        {
            RankWeights = [1m, .5m]
        }]);
        foreach (var session in new[] { sum, weighted })
        {
            session.Apply(Bill("a", .02m) with { PublicSourceId = "public.a" });
            session.AdvanceTo(1);
            session.Apply(Bill("c", .01m));
            session.Apply(Bill("b", .04m));
        }
        Check(Cost(sum) == 107 && Cost(weighted) == 105);
        var effect = weighted.Query(Target).Single(x => x.SourceId == "public.a");
        var contribution = effect.Modifiers.Single();
        Check(contribution.Modifier.Value == .01m && contribution.SourceId == "public.a");
        Check(contribution.TargetId == Target && contribution.StatusId == "fee");
        Check(weighted.Capture().Sources.Count == 3 && weighted.EffectiveSources(Target).Length == 2);
        weighted.AdvanceTo(60 * Day);
        Check(Cost(weighted) == 104.5m);
        weighted.Remove(Key("fee", "b"));
        Check(Cost(weighted) == 101m);
    }

    private static void WeightedFactorsAndPrivateFlags()
    {
        var session = new StatusSession(
        [
            new("blend", "trait", StatusStacking.Weighted) { RankWeights = [.5m] },
            new("private", "internal") { IsPublic = false }
        ]);
        session.Apply(new StatusGrant(Key("blend", "raw"),
        [
            new("active")
            {
                Modifiers = [new("cost", ModifierKind.Flat, -20m), new("cost", ModifierKind.Factor, .8m)],
                Flags = ["private-condition"]
            }
        ], PublicSourceId: "public"));
        session.Apply(Grant("private"));
        Check(Cost(session) == 81m);
        var effect = session.Query(Target).Single();
        Check(effect.SourceId == "public" && effect.Modifiers.All(c => c.SourceId == "public"));
        var raw = session.EffectiveSources(Target, "blend").Single();
        Check(raw.Key.SourceId == "raw" && raw.Flags.Single() == "private-condition");
    }

    private static void ReplaceAllOldSourcesWithoutResurrection()
    {
        var session = new StatusSession(
        [
            new("old", "trait"),
            new("new", "trait", Priority: 2) { Replaces = ["old"] }
        ]);
        session.Apply(Grant("old", 5, "b"));
        session.Apply(Grant("old"));
        session.Apply(Grant("old", target: "city.a"));
        var changes = session.Apply(Grant("new", 3));
        Check(changes.Select(x => x.Kind).SequenceEqual([Replaced, Replaced, Acquired]));
        Check(changes[0].Key == Key("old") && changes[1].Key == Key("old", "b"));
        Check(session.AdvanceTo(10).Single().Key == Key("new"));
        Check(session.Query(Target).IsEmpty && session.Query("city.a").Single().StatusId == "old");
    }

    private static void PriorityAndSimultaneousConflicts()
    {
        StatusDefinition[] definitions =
        [
            new("a", "trait") { Replaces = ["z"] },
            new("z", "trait", Priority: 8) { Replaces = ["a"] },
            new("b", "trait"), new("c", "trait")
        ];
        StatusGrant[] grants = [Grant("a"), Grant("c", 10), Grant("z", 10), Grant("b", 10)];
        var session = new StatusSession(definitions);
        var reversed = new StatusSession(definitions.Reverse());
        var first = session.ApplyBatch(grants);
        Check(first.SequenceEqual(reversed.ApplyBatch(grants.Reverse())));
        Check(first.Select(e => e.Key.StatusId).SequenceEqual(["z", "b", "c"]));
        Check(session.Apply(Grant("a")).IsEmpty);
        var events = session.AdvanceTo(10);
        Check(events.SequenceEqual(reversed.AdvanceTo(10)));
        Check(events.Select(e => e.Key.StatusId).SequenceEqual(["z", "b", "c"]));
        Check(session.Remove(Key("z")).IsEmpty);
        Check(session.Apply(Grant("a")).Single().IsFirstAcquisition);
    }

    private static void MutualConflictsAndSuppressionChain()
    {
        var session = new StatusSession(
        [
            new("high", "effect", Priority: 4) { Suppresses = ["middle"] },
            new("middle", "effect") { Replaces = ["high"], Suppresses = ["low"] },
            new("low", "effect")
        ]);
        session.ApplyBatch([Grant("middle", 5), Grant("low"), Grant("high", 2)]);
        Check(session.Capture().Sources.Count == 3);
        Check(session.Query(Target).Select(x => x.StatusId).SequenceEqual(["high", "low"]));
        Check(session.AdvanceTo(2).Single().Key == Key("high"));
        Check(session.Query(Target).Single().StatusId == "middle");
        Check(session.AdvanceTo(5).Single().Key == Key("middle"));
        Check(session.Query(Target).Single().StatusId == "low");

        var tie = new StatusSession(
        [
            new("z", "effect") { Suppresses = ["a"] },
            new("a", "effect") { Suppresses = ["z"] }
        ]);
        tie.ApplyBatch([Grant("z", 1), Grant("a", 1)]);
        Check(tie.Query(Target).Single().StatusId == "a");
        Check(tie.AdvanceTo(1).Select(e => e.Key.StatusId).SequenceEqual(["a", "z"]));
        Check(tie.Query(Target).IsEmpty && tie.NextChangeMinute == null);
    }

    private static void ExplicitStageChangeCancelsOldPlan()
    {
        var session = new StatusSession([new("mood", "trait")]);
        var key = Key("mood");
        var old = new StatusGrant(key, [new("start", 10), new("old", 3)]);
        var branch = old with { Stages = [new("different", 2), new("final")] };
        session.Apply(old);
        session.AdvanceTo(1);
        var change = session.Apply(branch).Single();
        Check(change.Kind == StageChanged && change.StageId == "different" && !change.IsFirstAcquisition);
        session.AdvanceTo(2);
        Check(session.Apply(branch).IsEmpty && session.NextChangeMinute == 4);
        var checkpoint = session.Capture();
        var final = session.AdvanceTo(100).Single();
        Check(final.StageId == "final" && final.Minute == 4 && session.NextChangeMinute == null);
        Check(StatusSession.Restore(checkpoint).AdvanceTo(4).Single() == final);
        Check(session.Remove(key).Single().Kind == Removed);
        Check(session.AdvanceTo(long.MaxValue).IsEmpty);
    }

    private static void InvalidDefinitionsGrantsAndFailedBatchAreAtomic()
    {
        StatusDefinition good = new("good", "trait");
        Reject<ArgumentException>(() => new StatusSession([good, good]));
        Reject<ArgumentException>(() => new StatusSession([good with { Suppresses = ["missing"] }]));
        Reject<ArgumentException>(() => new StatusSession([good with { Replaces = ["good"] }]));
        Reject<ArgumentException>(() => new StatusSession([good with { Stacking = StatusStacking.Weighted }]));
        Reject<ArgumentException>(() => new StatusSession([good with { Stacking = (StatusStacking)99 }]));
        Reject<ArgumentException>(() => new StatusSession([good with { RankWeights = [1m] }]));
        Reject<ArgumentException>(() => new StatusSession([good with
            { Stacking = StatusStacking.Weighted, RankWeights = [-1m] }]));
        Reject<ArgumentException>(() => new StatusSession(
        [
            new("a", "t") { Suppresses = ["b"] },
            new("b", "t") { Suppresses = ["c"] },
            new("c", "t") { Suppresses = ["a"] }
        ]));
        Reject<ArgumentOutOfRangeException>(() => new StatusSession([good], -1));

        var session = new StatusSession([good, new("next", "trait") { Replaces = ["good"] }], 1);
        var grant = Grant("good", 5);
        session.Apply(grant);
        var before = session.Capture();
        foreach (var invalid in new[]
        {
            Grant("unknown"), Grant("good", 0), Grant("good", -1), Grant("good", source: " "),
            grant with { Stages = [] }, grant with { Stages = [new("permanent"), new("unreachable")] },
            grant with { Stages = [new("start", 1), new("later") { Modifiers = [default] }] },
            grant with { PublicSourceId = " " }
        })
        {
            Reject<ArgumentException>(() => session.ApplyBatch([Grant("next"), invalid]));
            Check(ReferenceEquals(before, session.Capture()));
        }
        Reject<ArgumentException>(() => session.ApplyBatch([grant, grant]));
        Reject<ArgumentException>(() => session.Remove(default));
        Reject<ArgumentOutOfRangeException>(() => session.AdvanceTo(0));
        Reject<OverflowException>(() => session.Apply(grant with
            { Stages = [new("first", 1), new("last", long.MaxValue)] }));
        Check(ReferenceEquals(before, session.Capture()));
        Check(session.Apply(Grant("next", long.MaxValue - 1)).Last().IsFirstAcquisition);
        Check(session.AdvanceTo(long.MaxValue).Single().Kind == Expired);
    }
}
