using Nolan.Core.Chance;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

internal static partial class Program
{
    private static void InterimMeetings()
    {
        var november = new DateOnly(1028, 11, 1);
        var filed = StartLaw().Advance(november).OpenRegular().File(Budget, Draft, Motion.AnnualBudget)
            .File(Bill, Draft, Motion.Supplement).Schedule(Budget).Schedule(Bill);
        var refused = filed.Vote(Budget, Opening.Deputies.Keys, BaseVotes).Vote(Bill, Opening.Deputies.Keys, BaseVotes);
        Check(refused.Bills[Budget] is { Stage: ActStage.BudgetPending, ResubmitFrom: null });
        Check(refused.Bills[Bill].ResubmitFrom == november.AddMonths(3));
        var december = refused.Advance(november.AddMonths(1)).OpenRegular();
        Check(december.Session is { Left: 2 } && december.Session.Order.Single() == Budget);
        var stillRefused = december.Vote(Budget, Opening.Deputies.Keys.Take(23), RoutineVotes);
        Check(stillRefused.Bills[Budget].Stage == ActStage.BudgetPending);
        var january = stillRefused.Advance(november.AddMonths(2)).OpenRegular().Edit(Budget, "revised")
            .Vote(Budget, Opening.Deputies.Keys, RoutineVotes).Assent(Budget);
        Check(january.Bills[Budget].Record.Length == 3 && january.Bills[Budget].Applies(november.AddMonths(2)));
        Check(january.Advance(november.AddMonths(3)).OpenRegular().Session!.Left == 5);
        var allAbstain = filed.Vote(Budget, Opening.Deputies.Keys, Unanimous(Ballot.Abstain));
        Check(allAbstain.Advance(november.AddMonths(1)).OpenRegular().Session!.Left == 2);
    }

    private static void NewTalkAfterDefeat()
    {
        var scale = new ChanceScale([new(0, "尚无把握")]);
        var terms = new LobbyTerms(scale, 0m, 0m, 3m);
        var first = Opening.Persuade(Bill, Swing, terms, new ChanceSession(1).Capture(), Commissioned);
        var same = first.Chamber.Persuade(Bill, Swing, terms with { BasePercent = 100 }, first.Random, first.Policies);
        Check(!first.Confirmed && !same.Confirmed && same.Random.Results.Count == 1);
        var later = same.Chamber.Persuade(Bill, Swing,
            terms with { BasePercent = 100, SubmissionId = "after-wait" }, same.Random, same.Policies);
        Check(later.Confirmed && later.Random.Results.Count == 2 && later.Policies.Points == Commissioned.Points - 6);
    }

    private static void Enactments()
    {
        var act = StartLaw().File(Bill, Draft, Motion.Ordinary).OpenRegular().Schedule(Bill)
            .Vote(Bill, Opening.Deputies.Keys, RoutineVotes);
        var registry = new LawBook(["relief"]);
        Throws<InvalidOperationException>(() => registry.Publish("relief", act.Bills[Bill], [new("review", "local", Epoch)]));
        var first = act.Assent(Bill);
        registry = registry.Publish("relief", first.Bills[Bill], [new("review", "local", Epoch), new("publication", "none", Epoch)]);
        var signed = Epoch.AddMonths(1);
        var valid = Epoch.AddYears(1);
        var revision = first.Advance(signed).File("amend", "second", Motion.Ordinary).OpenRegular().Schedule("amend")
            .Vote("amend", Opening.Deputies.Keys, RoutineVotes).Assent("amend", effective: valid);
        var rule = revision.Bills["amend"];
        Throws<InvalidOperationException>(() => registry.Publish("relief", rule, [new("review", "public", signed)]));
        var updated = registry.Publish("relief", rule,
            [new("review", "public", valid), new("publication", "annual", valid.AddMonths(1))]);
        Check(updated.Promulgated("relief", signed)?.Version == "second");
        Check(updated.Applicable("relief", "review", signed) == "local" && updated.Applicable("relief", "review", valid) == "public");
        Check(updated.Applicable("relief", "publication", valid) == "none");
        var court = updated.Refer(new("dispute", "relief", valid, "申诉"));
        Check(court.Hearings.Length == 1 && court.Applicable("relief", "publication", valid.AddMonths(1)) == "annual");
        var repeal = revision.Advance(valid.AddMonths(3)).File("repeal", "third", Motion.Ordinary).OpenRegular()
            .Schedule("repeal").Vote("repeal", Opening.Deputies.Keys, RoutineVotes).Assent("repeal");
        var final = court.Publish("relief", repeal.Bills["repeal"], [new("publication", null, repeal.Today)]);
        Check(final.Applicable("relief", "publication", repeal.Today) == null && final.History.Length == 3);
        Check(final.Applicable("relief", "publication", valid.AddMonths(1)) == "annual");
        Check(final.Applicable("relief", "review", repeal.Today) == "public");
    }

    private static void PolicyChange()
    {
        var rules = new LawBook([]);
        var date = Epoch.AddDays(7);
        Throws<InvalidOperationException>(() => rules.Publish("chair", "v1", Commissioned,
            PolicyIds.Mandate, Epoch, ReformPath.OpenProcedure, [new("can-chair", "yes", date)]));
        var result = rules.Publish("chair", "v1", Commissioned, PolicyIds.Mandate, Epoch, ReformPath.DirectChange,
            [new("can-chair", "yes", date)]);
        Check(result.History.Single().Source == LegalSource.DirectPolicy && result.Applicable("chair", "can-chair", date) == "yes");
        Throws<InvalidOperationException>(() => result.Publish("chair", "v2", Commissioned,
            PolicyIds.Mandate, Epoch, ReformPath.DirectChange, [new("can-chair", null, date)]));
    }
}
