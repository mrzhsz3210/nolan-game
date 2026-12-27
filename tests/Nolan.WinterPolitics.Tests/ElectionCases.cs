using System.Collections.Immutable;
using Nolan.Core.Assembly;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

internal static partial class Program
{
    private static GeneralElection Election(Chamber house) => new(Epoch.AddYears(2), Epoch.AddYears(6), house,
        Districts, CityCouncils);
    private static District Plain => Districts.Single(d => d.Id == "plain");
    private static readonly Nominee NextIndependent = new("seat-22", new("next-outside", null, "local"));
    private static readonly Nominee NextRural = new("seat-15", new("next-rural", Rural, "rural"));

    private static GeneralElection ApproveAll(GeneralElection election, District district, params Nominee[] changes)
    {
        var name = "list-" + district.Id;
        var result = election.Propose(ProposedList(election.House, district, name, changes));
        foreach (string city in district.Cities)
            result = result.Vote(city, name, [Reform, Rural, "local"]);
        Check(result.Ready(name));
        return result.Register(name, election.PollDay.AddDays(1));
    }

    private static void SplitsAndMergers()
    {
        var original = Opening.Confirm(Bill, new(Reform));
        Check(original.CountParty(Reform) == 17 && original.CountAlliance("chamber") == 24);
        var split = original.Split(Reform, "coalition-split", ["audit"]);
        Check(split.CountParty(Reform) == 12 && split.CountParty("coalition-split") == 5);
        Check(split.CountAlliance("chamber") == 19 && split.ConfirmedSeats(Bill) == 17 && split.ConfirmedSeats("other") == 0);
        var vote = split.Divide(Bill, Draft, AssemblyMatter.Ordinary, split.Deputies.Keys.Except(["member-01"]),
            Unanimous(Ballot.No));
        Check(vote.Yes == 16 && vote.Votes.All(v => v.MemberId != "member-01"));
        Throws<InvalidOperationException>(() => split.Merge(Reform, "coalition-split", "merged", false));
        var merged = split.Merge(Reform, "coalition-split", "merged", true);
        Check(merged.CountParty("merged") == 17 && merged.ConfirmedSeats(Bill) == 17);
        Check(merged.Divide(Bill, Draft, AssemblyMatter.Ordinary, merged.Deputies.Keys,
            Unanimous(Ballot.No)).Yes == 17);
        Check(vote.Votes.Any(v => v.Party == "coalition-split") && original.CountParty(Reform) == 17);
        Throws<InvalidOperationException>(() => original.ChangeConviction("member-01", "new", false));
        var moved = original.ChangeConviction("member-01", "new", true).Split(Reform, "coalition-split", ["audit"]);
        Check(moved.CountParty("coalition-split") == 4 && moved.ConfirmedSeats(Bill) == 17);
    }

    private static void Alliances()
    {
        var house = Opening.ConfirmAlliance(Bill, "chamber", ["audit"]);
        Throws<InvalidOperationException>(() => house.ChangeAlliance("local", "court"));
        var smaller = house.ChangeAlliance("local", null);
        Check(smaller.CountAlliance("chamber") == 21 && smaller.ConfirmedSeats(Bill) == 24);
        var switched = smaller.ChangeAlliance("local", "court");
        Check(switched.CountAlliance("court") == 19 && switched.ConfirmedSeats(Bill) == 24);
        var updated = switched.Reaffirm(new("court", "another-leader", ["grain"]));
        Check(updated.ConfirmAlliance("grain", "court", ["grain"]).ConfirmedSeats("grain") == 19);
        Throws<InvalidOperationException>(() => updated.ConfirmAlliance("freight", "court", ["freight"]));
        Throws<InvalidOperationException>(() => updated.Reaffirm(new("court", "emperor", ["grain"]), Crown));
    }

    private static void AllianceMediation()
    {
        var pledged = Opening.Confirm(WinterPoliticsData.Relief, new(Reform));
        var court = Court(chamber: pledged);
        RoyalPolitics Remaining(decimal points) => new(court.Program.Spend(court.Program.Points - points),
            court.Parliament, court.Random, court.Towns);
        var exact = Remaining(6m);
        var shortfall = Remaining(5.99m);
        var offer = exact.PreviewMediation(AuditDispute);
        Check(offer is { Available: true, Departing: 5, Price: 6m });
        Check(exact.PreviewMediation(AuditDispute) == offer && exact.Program.Points == 6 && exact.Disputes.IsEmpty);
        Check(shortfall.PreviewMediation(AuditDispute).Block == MediationBlock.InsufficientPoints);
        Throws<InvalidOperationException>(() => shortfall.SettleDispute(AuditDispute, true));
        Check(shortfall.Program.Points == 5.99m && shortfall.Disputes.IsEmpty && shortfall.Parliament.House == pledged);
        var early = new RoyalPolitics(new PolicyProgram(Rates), court.Parliament, court.Random, CityCouncils);
        Check(early.PreviewMediation(AuditDispute).Block == MediationBlock.MissingPolicy);
        Throws<InvalidOperationException>(() => early.SettleDispute(AuditDispute, true));
        var mandatory = AuditDispute with { MediationPrice = null };
        Check(court.PreviewMediation(mandatory).Block == MediationBlock.ScriptedSplit);
        Throws<InvalidOperationException>(() => court.SettleDispute(mandatory, true));
        var imposed = court.SettleDispute(mandatory, false);
        Check(imposed.Parliament.House.CountParty(Reform) == 12 && imposed.Program == court.Program);
        var united = exact.SettleDispute(AuditDispute, true);
        var split = exact.SettleDispute(AuditDispute, false);
        Check(united.Program.Points == 0 && united.Parliament == exact.Parliament);
        Check(united.Disputes[AuditDispute.Id] is { Paid: 6m, Mediated: true });
        Check(split.Program == exact.Program && split.Disputes[AuditDispute.Id] is { Paid: 0, Mediated: false });
        Check(united.Parliament.Prestige == exact.Parliament.Prestige);
        foreach (var outcome in new[] { united, split })
        {
            var house = outcome.Parliament.House;
            Check(house.ConfirmedSeats(WinterPoliticsData.Relief) == 17 && house.Roster.IncumbentCount == 46);
            Check(house.ConfirmAlliance("next", "chamber", ["audit"]).ConfirmedSeats("next") ==
                (outcome == united ? 24 : 19));
            Throws<InvalidOperationException>(() => house.ConfirmAlliance("other", "chamber", ["audit", "winter"]));
            Throws<InvalidOperationException>(() => outcome.SettleDispute(AuditDispute, true));
            Throws<InvalidOperationException>(() => outcome.SettleDispute(AuditDispute, false));
        }
        var shifted = Court(chamber: pledged.ChangeConviction("member-01", "local", true));
        Check(shifted.PreviewMediation(AuditDispute).Departing == 4);
        Check(shifted.SettleDispute(AuditDispute, false).Parliament.House.CountAlliance("chamber") == 20);
        Throws<InvalidOperationException>(() => Court(chamber: pledged.ChangeAlliance(Reform, null)).PreviewMediation(AuditDispute));
        Throws<InvalidOperationException>(() => court.Ban(Reform, true).SettleDispute(AuditDispute, true));
        Throws<ArgumentException>(() => exact.SettleDispute(AuditDispute with { MediationPrice = 0m }, true));
    }

    private static void NominationRounds()
    {
        var initial = Election(Opening);
        var proposed = initial.Propose(ProposedList(Opening, Plain, "A", NextIndependent))
            .Propose(ProposedList(Opening, Plain, "B", NextRural));
        foreach (var city in Plain.Cities)
            proposed = proposed.Vote(city, "A", [Reform, Reform]);
        Check(proposed.ApprovedBy("A") == 2 && proposed.Deadlock("plain", initial.PollDay.AddDays(60), 60));
        Check(!proposed.Deadlock("plain", initial.PollDay.AddDays(59), 60));
        Check(!proposed.Ready("A") && proposed.House == Opening);
        Throws<InvalidOperationException>(() => proposed.Register("A", initial.PollDay));
        var rival = proposed.Vote("魏登哈芬", "B", [Reform, Rural]);
        Check(!rival.Ready("A") && !rival.Ready("B"));
        var agreed = rival.Vote("魏登哈芬", "A", [Reform, Rural]);
        Check(agreed.Ready("A") && agreed.ApprovedBy("B") == 0 && agreed.House == Opening);
        Check(!agreed.Deadlock("plain", initial.PollDay.AddDays(60), 60));
        Throws<InvalidOperationException>(() => agreed.Register("A", initial.PollDay.AddDays(-1)));
        var registered = agreed.Register("A", initial.PollDay);
        Check(registered.House.Deputies.ContainsKey("next-outside") && !registered.House.Deputies.ContainsKey(Swing.Id));
        Throws<InvalidOperationException>(() => registered.Register("A", initial.PollDay));
        Throws<InvalidOperationException>(() => registered.Conclude((_, _) => "local"));
        Throws<InvalidOperationException>(() => agreed.Vote("铎林", "B", [Reform]));
        Throws<InvalidOperationException>(() => initial.Propose(new("missing", "plain", [NextRural])));
    }

    private static void IndependentOrParty()
    {
        var house = Opening.Confirm(Bill, Swing).Confirm(Bill, new(Rural));
        var old = house.Divide(Bill, Draft, AssemblyMatter.Ordinary, house.Deputies.Keys, Unanimous(Ballot.No));
        var result = ApproveAll(Election(house), Plain, NextIndependent, NextRural).House;
        Check(old.Yes == 2 && result.ConfirmedSeats(Bill) == 1);
        Check(result.IsConfirmed(Bill, new(Rural)) && !result.IsConfirmed(Bill, Swing));
        Check(old.Attendance.Roster.Seats["seat-22"].MemberId == Swing.Id);
        Check(result.Roster.Seats["seat-22"].MemberId != Swing.Id);
        var newVotes = Unanimous(Ballot.No).Add(new("next-outside", true), Ballot.No);
        var division = result.Divide(Bill, Draft, AssemblyMatter.Ordinary, result.Deputies.Keys, newVotes);
        Check(division.Yes == 1 && division.Votes.Single(v => v.Choice == Ballot.Yes).MemberId == "next-rural");
        var later = ApproveAll(Election(result), Plain, new Nominee("seat-22", Opening.Deputies[Swing.Id]));
        Check(!later.House.IsConfirmed(Bill, Swing));
    }

    private static void LostLastSeat()
    {
        var old = Election(Opening);
        var changed = ApproveAll(old, Plain, new Nominee("seat-15", new("other", null, "local")));
        Check(changed.House.CountParty(Rural) == 0 && changed.House.Parties[Rural].History == PartyHistory.Represented);
        foreach (var district in Districts.Where(d => d.Id != "plain"))
            changed = ApproveAll(changed, district);
        var final = changed.Conclude((_, _) => "local");
        Check(final.House.Parties[Rural].History == PartyHistory.Eliminated);
        Check(final.House.Parties["cooperative"].History == PartyHistory.LocalOnly);
        Check(final.Councils.Values.All(c => !c.Shares.ContainsKey(Rural) && c.Shares["cooperative"] == 3m));
        Check(final.Councils["白榆"].Shares["local"] == CityCouncils["白榆"].Shares["local"] + 1);
        Throws<InvalidOperationException>(() => final.Conclude((_, _) => "local"));
        Throws<InvalidOperationException>(() => ApproveAll(Election(final.House), Plain, NextRural));
        var newParty = ApproveAll(Election(final.House), Plain,
            new Nominee("seat-22", new("cooperative-01", "cooperative", "local"))).House;
        Check(newParty.Parties["cooperative"].History == PartyHistory.Represented);
        Check(newParty.Confirm(Bill, new("cooperative")).ConfirmedSeats(Bill) == 1);
    }

    private static void ElectionDateAndCensus()
    {
        Throws<ArgumentException>(() => new GeneralElection(Epoch, Epoch.AddYears(5), Opening, Districts, CityCouncils));
        var figures = new[] { 495000, 350000, 390000, 225000, 695000, 660000, 620000, 605000 };
        var residents = Districts.Select((d, i) => (d.Id, Population: figures[i])).ToDictionary(x => x.Id, x => x.Population);
        var allocation = Reapportionment.Count(1021, 1031, residents);
        Check(allocation.EffectiveYear == 1032 && allocation.Shares.Values.Sum() == 40);
        Check(Districts.Select(d => allocation.Shares[d.Id]).SequenceEqual([5, 3, 4, 2, 7, 7, 6, 6]));
        Throws<ArgumentException>(() => Reapportionment.Count(1021, 1029, residents));
        var voter = new Voter(false, true, false);
        var law = StartLaw().File(Bill, Draft, Motion.Franchise).OpenRegular().Schedule(Bill)
            .Vote(Bill, Opening.Deputies.Keys, RoutineVotes).Assent(Bill, effective: Epoch.AddYears(1)).Bills[Bill];
        Check(voter.CanServeInDistrict && voter.CanVoteOnRecall && !voter.CanStandForCouncil);
        Check(!voter.CanElectCouncil(law, Epoch) && voter.CanElectCouncil(law, Epoch.AddYears(1)));
        Check(new Voter(true, false, false).CanElectCouncil(null, Epoch));
    }

    private static void StrictMajorityGrid()
    {
        int passed = 0;
        foreach (decimal a in new[] { 49.99m, 50m, 50.01m })
        foreach (decimal b in new[] { 49.99m, 50m, 50.01m })
        foreach (decimal c in new[] { 49.99m, 50m, 50.01m })
        foreach (decimal d in new[] { 49.99m, 50m, 50.01m })
        {
            var amounts = new[] { a, b, c, d };
            var councils = CityCouncils;
            for (int i = 0; i < amounts.Length; i++)
                councils = councils.SetItem(Plain.Cities[i], new(new Dictionary<string, decimal>
                    { [Reform] = amounts[i], ["local"] = 100 - amounts[i] }));
            var vote = new GeneralElection(Epoch, Epoch, Opening, Districts, councils)
                .Propose(ProposedList(Opening, Plain, "test"));
            foreach (var city in Plain.Cities)
                vote = vote.Vote(city, "test", [Reform]);
            if (vote.Ready("test"))
                passed++;
            Check(vote.Ready("test") == (amounts.Count(amount => amount > 50m) >= 3));
        }
        Check(passed == 9);
    }
}
