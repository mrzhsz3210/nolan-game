using System.Collections.Immutable;
using Nolan.Core.Assembly;
using Nolan.Core.Chance;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

internal static partial class Program
{
    private const string Draft = "initial", Bill = "additional";
    private static Legislature StartLaw() => new(Opening, Epoch, 100m, ReturnPrices);
    private static ImmutableDictionary<Speaker, Ballot> Unanimous(Ballot choice) =>
        BaseVotes.Keys.ToImmutableDictionary(voice => voice, _ => choice);

    private static void Quorum()
    {
        var fewer = Opening.Divide(Bill, Draft, AssemblyMatter.Ordinary, Opening.Deputies.Keys.Take(23), RoutineVotes);
        Check(fewer.Result == DivisionResult.NoQuorum && fewer.Votes.Length == 0);
        var abstain = Opening.Divide(Bill, Draft, AssemblyMatter.Ordinary, Opening.Deputies.Keys.Take(24),
            Unanimous(Ballot.Abstain));
        Check(abstain.Result == DivisionResult.AllAbstained && abstain.Abstain == 24);
        Throws<InvalidOperationException>(() => abstain.DecideTie(true));
        var founding = Opening.Confirm(Bill, Swing).Divide(Bill, Draft, AssemblyMatter.Ordinary, Opening.Deputies.Keys,
            BaseVotes, founding: true);
        Check(founding.Result == DivisionResult.FoundingDispute);
        Throws<InvalidOperationException>(() => founding.DecideTie(true));
    }

    private static void RollCall()
    {
        var house = Opening.Confirm(Bill, Swing);
        var tied = house.Divide(Bill, Draft, AssemblyMatter.Ordinary, house.Deputies.Keys, BaseVotes);
        Check(tied is { Yes: 23, No: 23, Abstain: 0 });
        Check(tied.DecideTie(true).Result == DivisionResult.Accepted && tied.DecideTie(false).Result == DivisionResult.Defeated);
        Check(tied.DecideTie(true).Votes.Length == 46 && tied.CastingVote == null);
        var absent = house.Divide(Bill, Draft, AssemblyMatter.Ordinary, house.Deputies.Keys.Except([Swing.Id]), BaseVotes);
        Check(absent is { Yes: 22, No: 23, Result: DivisionResult.Defeated });
        var alliance = house.ConfirmAlliance("audit", "chamber", ["audit"]);
        Check(alliance.ConfirmedSeats("audit") == 24 && alliance.ConfirmedSeats(Bill) == 1);
        Throws<InvalidOperationException>(() => house.ConfirmAlliance(Bill, "chamber", ["audit", "freight"]));
        Throws<InvalidOperationException>(() => house.Confirm(Bill, new("cooperative")));
        Throws<InvalidOperationException>(() => house.Confirm(Bill, new("member-01", true)));
        Throws<ArgumentException>(() => house.Divide(Bill, Draft, AssemblyMatter.Ordinary, [Swing.Id, Swing.Id], BaseVotes));
    }

    private static void Negotiations()
    {
        var scale = new ChanceScale([new(0, "把握不大"), new(50, "尚可一试")]);
        var terms = new LobbyTerms(scale, 50, .1m, 5);
        Check(Opening.PreviewTalk(Bill, Swing, terms).Text == "尚可一试");
        var won = new HashSet<bool>();
        var untried = new ChanceSession(0).Capture();
        var plan = Commissioned;
        for (ulong seed = 1; seed <= 128; seed++)
        {
            var before = ChanceSession.RestoreForPlayer(untried, seed).Capture();
            var trial = Opening.Persuade(Bill, Swing, terms, before, plan);
            won.Add(trial.Confirmed);
            Check(trial.Policies.Points == plan.Points - 5);
            var after = ChanceSession.RestoreForPlayer(trial.Random, seed + 1).Capture();
            var repeat = trial.Chamber.Persuade(Bill, Swing, terms, after, trial.Policies);
            Check(repeat.Confirmed == trial.Confirmed && repeat.Policies.Points == trial.Policies.Points);
            Check(repeat.Random.Results.Count == 1 && repeat.Chamber.ConfirmedSeats(Bill) == (trial.Confirmed ? 1 : 0));
        }
        Check(won.Count == 2 && untried.Results.Count == 0);
        Throws<InvalidOperationException>(() =>
            Opening.Persuade(Bill, Swing, terms with { Cost = 1000 }, untried, plan));
        Check(untried.Results.Count == 0 && plan.Points == Commissioned.Points);
    }

    private static void Acts()
    {
        var book = StartLaw().File(Bill, Draft, Motion.Supplement).OpenRegular().Schedule(Bill)
            .Vote(Bill, Opening.Deputies.Keys, BaseVotes);
        Check(book.Bills[Bill].Stage == ActStage.Defeated && book.Prestige == 100);
        Throws<InvalidOperationException>(() => book.Edit(Bill, "inner-change"));
        Throws<InvalidOperationException>(() => book.Advance(Epoch.AddMonths(3).AddDays(-1))
            .File(Bill, "changed", Motion.Supplement));
        var retried = book.Advance(Epoch.AddMonths(3)).File(Bill, "changed", Motion.Supplement);
        Check(retried.PastAttempts.Single().Record.Single().Division.No == 24);
        var later = Epoch.AddMonths(5);
        var law = retried.OpenRegular().Schedule(Bill).Vote(Bill, Opening.Deputies.Keys, RoutineVotes)
            .Assent(Bill, effective: later);
        Check(!law.Bills[Bill].Applies(later.AddDays(-1)) && law.Bills[Bill].Applies(later));
        Throws<InvalidOperationException>(() => law.Assent(Bill));
    }

    private static void Amendments()
    {
        var book = StartLaw().WithChamber(Opening.Confirm(Bill, Swing)).File(Bill, Draft, Motion.Tax)
            .OpenRegular().Schedule(Bill).Edit(Bill, "revised");
        var rejected = book.Vote(Bill, Opening.Deputies.Keys, BaseVotes, "first-amendment");
        Check(rejected.Bills[Bill].TextVersion == "revised");
        var changed = rejected.Vote(Bill, Opening.Deputies.Keys, RoutineVotes, "second-amendment")
            .Vote(Bill, Opening.Deputies.Keys, BaseVotes).BreakTie(Bill, true);
        Check(changed.Bills[Bill].TextVersion == "second-amendment");
        Check(changed.Bills[Bill].Record.Length == 3 && changed.Bills[Bill].Record[^1].Division.Yes == 23);
        var oversight = changed.File("oversight", Draft, Motion.Oversight).Schedule("oversight");
        Throws<InvalidOperationException>(() => oversight.Vote("oversight", Opening.Deputies.Keys, RoutineVotes, "extra"));
        Check(oversight.Session?.Left == 0 && oversight.Bills[Bill].Stage == ActStage.Assent);
    }

    private static void Consent()
    {
        string[] cities = [.. Enumerable.Range(1, 20).Select(n => $"city-{n}")];
        var book = new Legislature(Opening, Epoch, 100m, ReturnPrices, cities).File(Bill, Draft, Motion.Constitution)
            .OpenRegular().Schedule(Bill).Vote(Bill, Opening.Deputies.Keys, RoutineVotes);
        foreach (var city in cities.Take(13))
            book = book.ReceiveConsent(Bill, city, true);
        var waiting = book.ReceiveConsent(Bill, cities[13], false);
        Check(waiting.Bills[Bill].Stage == ActStage.LocalConsent);
        Throws<InvalidOperationException>(() => waiting.Assent(Bill));
        Throws<ArgumentException>(() => waiting.ReceiveConsent(Bill, cities[0], true));
        Throws<ArgumentException>(() => waiting.ReceiveConsent(Bill, "outsider", true));
        var law = waiting.ReceiveConsent(Bill, cities[14], true).Assent(Bill, effective: Epoch.AddYears(1));
        Check(!law.Bills[Bill].Applies(Epoch) && law.Bills[Bill].Applies(Epoch.AddYears(1)));
    }

    private static void VetoCosts()
    {
        var book = StartLaw().WithChamber(Opening.Confirm(Bill, Swing)).File(Bill, Draft, Motion.Ordinary)
            .OpenRegular().Schedule(Bill);
        decimal[] remaining = [95, 85, 65, 25, 25];
        for (int index = 0; index < remaining.Length; index++)
        {
            if (index > 0)
                book = book.Advance(Epoch.AddMonths(index)).OpenRegular().Edit(Bill, $"edition-{index}");
            Check(book.Session?.Left == 4 && book.NextReturnCost(Bill) == 5 * (1 << index));
            book = book.Vote(Bill, Opening.Deputies.Keys, BaseVotes).BreakTie(Bill, true).Assent(Bill, true);
            Check(book.Prestige == remaining[index]);
            Check(book.Bills[Bill].Returns.Length == Math.Min(4, index + 1));
            Check(book.House.ConfirmedSeats(Bill) == (index < 4 ? 1 : 0));
        }
        Check(book.Bills[Bill].Stage == ActStage.Enacted && book.PriceOfTalk(100) == 116m);
        var later = book.Advance(Epoch.AddYears(1));
        Check(later.Prestige == 25m && later.PriceOfTalk(100) == 100m);
    }

    private static void Priority()
    {
        var start = StartLaw().File(Bill, Draft, Motion.Institutional).OpenRegular().Schedule(Bill)
            .Vote(Bill, Opening.Deputies.Keys, RoutineVotes).Assent(Bill, true);
        Throws<InvalidOperationException>(() => start.OpenRegular());
        var later = start.Advance(Epoch.AddMonths(1)).File("budget", Draft, Motion.AnnualBudget)
            .File("add", Draft, Motion.Supplement).OpenRegular().Schedule("budget");
        Check(later.Session?.Order.SequenceEqual([Bill, "budget"]) == true && later.Session.Left == 1);
        Throws<InvalidOperationException>(() => later.Schedule("add"));
        var (extra, balance) = later.OpenExtra(Commissioned, 12, 3);
        Check(extra.Schedule("add").Session?.Left == 1 && balance.Points == Commissioned.Points - 12m);
        Throws<InvalidOperationException>(() => later.OpenExtra(Commissioned, 500, 3));
    }

    private static void ReturnOverlap()
    {
        var book = StartLaw().File("a", Draft, Motion.Ordinary).OpenRegular().Schedule("a")
            .Vote("a", Opening.Deputies.Keys, RoutineVotes).Assent("a", true);
        var day = Epoch.AddMonths(1);
        book = book.Advance(day).OpenRegular().Vote("a", Opening.Deputies.Keys, RoutineVotes).Assent("a", true)
            .Advance(day.AddDays(10)).File("b", Draft, Motion.Ordinary).Schedule("b")
            .Vote("b", Opening.Deputies.Keys, RoutineVotes).Assent("b", true);
        Check(book.PriceOfTalk(100) == 104m && book.ActivePenalties.Single().SourceId == "a");
        var fallback = book.Advance(day.AddDays(60));
        Check(fallback.PriceOfTalk(100) == 102m && fallback.ActivePenalties.Single().SourceId == "b");
        Check(fallback.Advance(day.AddDays(70)).PriceOfTalk(100) == 100m);
        Check(fallback.NextReturnCost("a") == 20m && fallback.NextReturnCost("b") == 10m);
    }
}
