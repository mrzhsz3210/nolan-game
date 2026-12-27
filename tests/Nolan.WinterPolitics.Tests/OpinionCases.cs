using System.Collections.Immutable;
using Nolan.Core.Chance;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

internal static partial class Program
{
    private static readonly CityOpinion Residents = WhiteElm;
    private static readonly OpinionEvent News = WorkshopLetter;

    private static void PublicCurrents()
    {
        var changed = Residents.Observe(News);
        Check(changed.Shares[PublicCurrent.Reform] == 17 && Residents.Shares[PublicCurrent.Reform] == 12);
        Check(changed.Shares[PublicCurrent.Unaligned] == 2 && changed.Shares.Count == 10);
        Check(changed.Shares.Values.Sum() == 100);
        Throws<InvalidOperationException>(() => changed.Observe(News));
        var restricted = Residents.Restrict(PublicCurrent.Reform, true);
        Throws<InvalidOperationException>(() => restricted.Observe(News));
        var underground = restricted.Observe(News with { Source = Dissemination.UndergroundStory });
        Check(underground.Shares[PublicCurrent.Reform] == 17 && underground.Restricted.Contains(PublicCurrent.Reform));
        var month = underground.Observe(new("local", Epoch.AddDays(30), Dissemination.LifeAndPolicy,
            [new(PublicCurrent.Unaligned, PublicCurrent.Reform, 1)]));
        Check(month.Shares[PublicCurrent.Unaligned] == 1 && month.Shares[PublicCurrent.Reform] == 18);
        Throws<InvalidOperationException>(() => month.Observe(new("late", Epoch.AddDays(30), Dissemination.LifeAndPolicy, [])));
        Throws<ArgumentException>(() => month.Observe(new("error", Epoch.AddDays(31), Dissemination.Public,
            [new(PublicCurrent.Unaligned, PublicCurrent.Cooperative, 2)])));
        Check(month.Shares[PublicCurrent.Reform] == 18 && CityCouncils["白榆"].Shares[Reform] == 61);
    }

    private static void MunicipalCampaign()
    {
        var old = new Council(new Dictionary<string, decimal> { [Reform] = 70m, [Labor] = 30m });
        ImmutableArray<LocalTicket> tickets =
            [new(Reform, PublicCurrent.Parliament, 1), new(Labor, PublicCurrent.Reform, -1)];
        var stable = new LocalCampaign(50, .02m, false, false, false, false);
        var inputs = new ChanceSession(27).Capture();
        var official = MunicipalPoll.Count("1032", Residents, old, tickets, stable, inputs);
        var after = Residents.Observe(News);
        var publicDebate = MunicipalPoll.Count("1032", after, old, tickets, stable, inputs);
        var enfranchised = MunicipalPoll.Count("1032", after, old, tickets, stable with { Enfranchised = true }, inputs);
        Check(publicDebate.Council.Shares[Labor] > official.Council.Shares[Labor]);
        Check(enfranchised.Council.Shares[Labor] > publicDebate.Council.Shares[Labor]);
        Check(enfranchised.Council.Shares[Labor] != after.Shares[PublicCurrent.Reform]);
        var tight = new Council(new Dictionary<string, decimal> { [Reform] = 50m, [Labor] = 50m });
        var upset = stable with { LaborDispute = true, ExtraordinaryEvent = true, RealGrowth = -.05m };
        var irregular = MunicipalPoll.Count("1032", after, tight, tickets, upset, inputs);
        Check(irregular.Volatility > official.Volatility);
        var interference = tickets.SetItem(1, tickets[1] with { Intervention = 3 });
        Throws<InvalidOperationException>(() => MunicipalPoll.Count("1032", after, old, interference, stable, inputs));
        var supported = MunicipalPoll.Count("1032", after, old, interference, stable with { CanIntervene = true }, inputs);
        Check(supported.Council.Shares[Labor] > publicDebate.Council.Shares[Labor]);
        Check(official.Random.Results.Count == 2 && inputs.Results.IsEmpty);
        var stored = ChanceSession.RestoreForPlayer(irregular.Random, 96).Capture();
        var repeat = MunicipalPoll.Count("1032", after, tight, [.. tickets.Reverse()], upset, stored);
        Check(irregular.Council.Shares[Labor] == repeat.Council.Shares[Labor]);
    }

    private static void FullElection()
    {
        var seed = new ChanceSession(5).Capture();
        ImmutableArray<LocalTicket> tickets = [new(Reform, PublicCurrent.Parliament, 1),
            new("local", PublicCurrent.Municipal, -1), new("cooperative", PublicCurrent.Cooperative, -.3m),
            new(Rural, PublicCurrent.Reform, .2m)];
        foreach (bool expanded in new[] { false, true })
        {
            var rolls = seed;
            var results = CityCouncils.ToBuilder();
            foreach (var city in CityCouncils.Keys.Order(StringComparer.Ordinal))
            {
                var view = new CityOpinion(city, Residents.Shares);
                var campaign = new LocalCampaign(55, .05m, city == "白榆", false, expanded, false);
                var tally = MunicipalPoll.Count("first", view, CityCouncils[city], tickets, campaign, rolls);
                rolls = tally.Random;
                results[city] = tally.Council;
                Check(tally.Council.Shares.Values.Sum() == 100m);
            }
            var registration = new GeneralElection(Epoch, Epoch.AddYears(4), Opening, Districts, results.ToImmutable());
            Check(rolls.Results.Count == 80 && registration.House == Opening);
            foreach (var region in Districts)
                registration = ApproveAll(registration, region);
            Check(registration.Conclude((_, _) => "local").House.Roster.IncumbentCount == 46);
        }
    }

    private static void SilentChange()
    {
        var initial = new ProsperitySpirit().Observe(0, false, true, true);
        Check(initial.Current == null);
        var golden = initial.Observe(1, true, true, false);
        var gilded = golden.Observe(2, true, true, true);
        Check(golden.Current!.StatusId == gilded.Current!.StatusId && golden.Current.StageId == "黄金年代");
        Check(gilded.Current.StageId == "镀金的时代" && gilded.Current.SourceId == PolicyIds.Prosperity);
        Check(gilded.Observe(3, true, true, false).Current!.StageId == "黄金年代");
        Check(gilded.Observe(4, true, false, true).Current == null);
        Throws<ArgumentOutOfRangeException>(() => gilded.Observe(0, true, true, false));
    }

    private static void Promises()
    {
        var day = Epoch.AddDays(30);
        var promise = new PoliticalPromises();
        foreach (var goal in Enum.GetValues<PromiseTarget>())
            promise = promise.Accept(new(goal.ToString(), "party", "按期履行", Bill, goal, day, "未履约", 7), Epoch);
        Check(promise.DueSoon(day.AddDays(-8)).Length == 0 && promise.DueSoon(day.AddDays(-7)).Length == 6);
        var book = StartLaw().File(Bill, Draft, Motion.Supplement);
        var filed = promise.Observe(book.Bills[Bill]);
        Check(filed.Items["File"].Status == PromiseStatus.Kept && filed.DueSoon(day).Length == 5);
        var scheduled = book.OpenRegular().Schedule(Bill);
        Check(filed.Observe(scheduled.Bills[Bill]).Items["Convene"].Status == PromiseStatus.Pending);
        var approved = scheduled.Vote(Bill, Opening.Deputies.Keys, RoutineVotes);
        var promised = filed.Observe(approved.Bills[Bill]);
        Check(promised.Items["Convene"].Status == PromiseStatus.Kept && promised.Items["Approve"].Status == PromiseStatus.Kept);
        Check(promised.Items["Enact"].Status == PromiseStatus.Pending);
        var signed = promised.Observe(approved.Assent(Bill).Bills[Bill]);
        Check(signed.Items["Enact"].Status == PromiseStatus.Kept && signed.DueSoon(day).Length == 2);
        var settled = signed.RecordExecution(Bill, PromiseTarget.IssueReview, day).CloseDay(day);
        Check(settled.Items["IssueReview"].Status == PromiseStatus.Kept);
        var late = settled.RecordExecution(Bill, PromiseTarget.DeliverRelief, day.AddDays(1));
        Check(late.Items["DeliverRelief"].Status == PromiseStatus.Broken && late.Items["DeliverRelief"].Decided == day);
        Throws<ArgumentException>(() => settled.RecordExecution(Bill, PromiseTarget.Enact, day));
        Throws<ArgumentException>(() => settled.Accept(settled.Items["DeliverRelief"].Terms with { Deadline = day.AddDays(30) }, day.AddDays(1)));
        Check(promise.Items.Values.All(p => p.Status == PromiseStatus.Pending));
    }
}
