using Nolan.Core.Assembly;
using Nolan.Core.Chance;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;
using static Nolan.Core.Winter.Politics.PolicyProgram;

internal static partial class Program
{
    private static PolicyProgram WithPowers => Commissioned.Start(new(PolicyIds.BanPowers, "整顿", Day))
        .AdvanceTo(8 * Day).Start(OpenWorks).Start(OpenBank).AdvanceTo(18 * Day);

    private static RoyalPolitics Court(ulong seed = 1, decimal prestige = 100, Chamber? chamber = null) =>
        new(WithPowers, new Legislature(chamber ?? Opening, Epoch.AddDays(18), prestige, ReturnPrices),
            new ChanceSession(seed).Capture(), CityCouncils);

    private static void FoundingChoices()
    {
        var initial = Court();
        var abstain = initial.Found(FoundingPlan.Decline);
        Check(!abstain.AutocracyPrecondition && !abstain.CanDeclareSoleParty(true, true));
        var privatePlan = initial.Found(FoundingPlan.Consider);
        Check(privatePlan.AutocracyPrecondition && !privatePlan.CrownReorganized && privatePlan.ActiveConsequences.IsEmpty);
        Check(!privatePlan.CanDeclareSoleParty(false, false) && privatePlan.CanDeclareSoleParty(true, false));
        var defeated = initial.Found(FoundingPlan.Public, BaseVotes);
        Check(!defeated.CrownReorganized && defeated.AutocracyPrecondition);
        Check(defeated.ActiveConsequences.Single().StageId == "open");
        var weaker = defeated.AdvanceTo(78 * Day);
        Check(weaker.ActiveConsequences.Single().StageId == "fading");
        Check(!weaker.AdvanceTo(108 * Day).AutocracyPrecondition);
        var forced = defeated.OverrideDefeat();
        Check(forced.CrownReorganized && forced.ActiveConsequences.Single().StageId == "override");
        Check(forced.AdvanceTo(108 * Day).AutocracyPrecondition);
        Throws<InvalidOperationException>(() => forced.OverrideDefeat());
        var accepted = initial.Found(FoundingPlan.Public, RoutineVotes);
        Check(accepted.CrownReorganized && accepted.CanGovern && !accepted.Dissolved);
        Check(accepted.Retained == forced.Retained && accepted.Parliament.House.Deputies.Count == forced.Parliament.House.Deputies.Count);
        var leadership = accepted.Parliament.House.ChangeAlliance(RoyalParty, "court")
            .Reaffirm(new("court", "emperor", ["grain"]), RoyalParty);
        Check(leadership.CountParty(RoyalParty) == accepted.Retained && leadership.Alliances["court"].Leader == "emperor");
        Throws<InvalidOperationException>(() => accepted.Found(FoundingPlan.Consider));
    }

    private static void FoundingTie()
    {
        var controversy = Court(chamber: Opening.Confirm("found-party", Swing)).Found(FoundingPlan.Public, BaseVotes);
        Check(controversy.Parliament.Bills["found-party"].Stage == ActStage.FoundingEvent);
        Check(!controversy.CrownReorganized);
        var recusant = controversy.ResolveFoundingTie(false);
        Check(!recusant.CrownReorganized && recusant.ClaimedCastingVote == false);
        var supporter = controversy.ResolveFoundingTie(true);
        Check(supporter.CrownReorganized && supporter.ClaimedCastingVote == true);
        Check(recusant.SiblingTrustChange == 0 && supporter.SiblingTrustChange == 0);
        Check(recusant.Parliament.Bills["found-party"].Stage == ActStage.Adjourned);
        Check(supporter.Parliament.Bills["found-party"].Stage == ActStage.FoundingDecision);
        Check(!recusant.Parliament.House.IsConfirmed("found-party", Swing));
        Check(!supporter.Parliament.House.IsConfirmed("found-party", Swing));
        Throws<InvalidOperationException>(() => controversy.Parliament.BreakTie("found-party", true));
        Throws<InvalidOperationException>(() => recusant.OverrideDefeat());
        Throws<InvalidOperationException>(() => recusant.ResolveFoundingTie(true));
    }

    private static void FoundingAdvice()
    {
        Throws<InvalidOperationException>(() => Court().HearFoundingAdvice());
        Throws<InvalidOperationException>(() => Court().Found(FoundingPlan.Public, RoutineVotes).HearFoundingAdvice());
        var retained = new HashSet<int>();
        for (ulong seed = 0; seed < 100; seed++)
        {
            var tie = Court(seed, chamber: Opening.Confirm("found-party", Swing)).Found(FoundingPlan.Public, BaseVotes);
            var advice = tie.HearFoundingAdvice();
            Check(advice.FoundingAdviceReceived && advice.SiblingTrustChange == 0 && advice.ClaimedCastingVote == null);
            Check(advice.Parliament == tie.Parliament && advice.Random == tie.Random && !advice.CrownReorganized);
            var first = tie.Parliament.Bills["found-party"].Record.Single().Division;
            Check(first is { Yes: 23, No: 23, CastingVote: null, Result: DivisionResult.FoundingDispute });
            var back = advice.ResolveFoundingTie(false);
            Check(back.SiblingTrustChange == 2 && back.Retained == null && back.Random == tie.Random);
            Check(back.Parliament.Bills["found-party"].Record.Single().Division == first);
            Check(back.Parliament.House.Parties == tie.Parliament.House.Parties);
            var own = tie.ResolveFoundingTie(true);
            var against = advice.ResolveFoundingTie(true);
            var last = against.Parliament.Bills["found-party"].Record.Single().Division;
            Check(last is { Yes: 23, No: 23, CastingVote: true, Result: DivisionResult.Accepted });
            Check(last.Votes.SequenceEqual(first.Votes));
            Check(against.SiblingTrustChange == -2 && own.Retained == against.Retained);
            Check(against.PriceOfTalk(100) == own.PriceOfTalk(100) && against.PriceOfTalk(100) == back.PriceOfTalk(100));
            Check(against.Random.Results.SequenceEqual(own.Random.Results));
            retained.Add(against.Retained!.Value);
            Throws<InvalidOperationException>(() => advice.HearFoundingAdvice());
            Throws<InvalidOperationException>(() => back.HearFoundingAdvice());
            Throws<InvalidOperationException>(() => own.HearFoundingAdvice());
        }
        Check(retained.SetEquals([8, 9, 10]));
    }

    private static void RetentionAndVacancies()
    {
        Check(Chamber.RetentionCount(12, 70) == 9);
        for (int count = 0; count <= 46; count++)
        for (int percent = 60; percent <= 80; percent++)
            Check(Chamber.RetentionCount(count, percent) == (count * percent + 99) / 100);
        Throws<ArgumentOutOfRangeException>(() => Chamber.RetentionCount(12, 81));
        var observed = new HashSet<int>();
        for (ulong seed = 0; seed < 100; seed++)
        {
            var result = Court(seed).Found(FoundingPlan.Public, RoutineVotes);
            var house = result.Parliament.House;
            observed.Add(result.Retained!.Value);
            Check(house.CountParty(Crown) == 0 && house.CountParty(RoyalParty) == result.Retained);
            Check(!house.Roster.Seats.ContainsKey("seat-45") && house.Roster.StatutorySeatCount == 45);
            Check(house.Roster.IncumbentCount + house.Vacancies.Count == 45);
            Check(house.Vacancies.Values.All(v => v.Reason == VacancyReason.CrownReform));
            var vacancy = house.Vacancies.Keys.First();
            var nominee = new Nominee(vacancy, new("outsider", null, "local"));
            Throws<InvalidOperationException>(() => house.ReplaceVacancy(nominee, Epoch.AddYears(1), true));
            var district = Districts.Single(d => d.Seats.Contains(vacancy));
            var replacements = district.Seats.Where(house.Vacancies.ContainsKey)
                .Select(s => new Nominee(s, new("outside-" + s, null, "local"))).ToArray();
            var next = ApproveAll(Election(house), district, replacements);
            Check(next.House.Roster.Seats[vacancy].MemberId != null && !next.House.Vacancies.ContainsKey(vacancy));
        }
        Check(observed.SetEquals([8, 9, 10]));
    }

    private static void Prohibitions()
    {
        var blocked = new RoyalPolitics(Dual, StartLaw(), new ChanceSession(0).Capture(), CityCouncils);
        Check(!blocked.PreviewBan(Reform).Available);
        Throws<InvalidOperationException>(() => blocked.Ban(Reform, true));
        var initial = Court();
        var big = initial.PreviewBan(Reform);
        Check(big.Available && big.Cost > initial.PreviewBan(Rural).Cost && big.Irreversible && big.Warning.Length > 0);
        Check(!Court(prestige: big.Cost - 1).PreviewBan(Reform).Available);
        Throws<InvalidOperationException>(() => initial.Ban(Reform, false));
        var small = initial.Ban(Rural, true);
        Check(small.CanGovern && small.Ending == PoliticalEnding.None);
        Check(!small.Towns.Values.Any(c => c.Shares.ContainsKey(Rural)));
        var vacant = small.Parliament.House;
        Check(vacant.Roster.StatutorySeatCount == 46 && vacant.Roster.IncumbentCount == 45);
        var replacement = new Nominee("seat-15", new("stand-in", "local", "local"));
        var due = small.Parliament.Today.AddMonths(2);
        Throws<InvalidOperationException>(() => vacant.ReplaceVacancy(replacement, due.AddDays(-1), true));
        Throws<InvalidOperationException>(() => vacant.ReplaceVacancy(replacement, due, false));
        Check(vacant.ReplaceVacancy(replacement, due, true).Roster.IncumbentCount == 46);
        var banned = initial.Ban(Reform, true);
        var roster = banned.Parliament.House.Roster;
        Check(roster is { StatutorySeatCount: 45, IncumbentCount: 29 } && !roster.Seats.ContainsKey("seat-46"));
        Check(banned.Parliament.House.Vacancies.Count == 16);
        var present = banned.Parliament.House.Deputies.Keys.Order(StringComparer.Ordinal);
        var twentyTwo = roster.CheckAttendance(present.Take(22));
        Check(twentyTwo.HasQuorum(AssemblyMatter.Ordinary) && !twentyTwo.HasQuorum(AssemblyMatter.ConstitutionalAmendment));
        Check(roster.CheckAttendance(present.Take(23)).HasQuorum(AssemblyMatter.ConstitutionalAmendment));
        Check(initial.Parliament.House.Roster.StatutorySeatCount == 46 && initial.Parliament.Prestige == 100);
    }

    private static void ForcedClosure()
    {
        var before = Court();
        var ban = before.Ban(Reform, true);
        Check(!ban.ChapterClosed && ban.Ending == PoliticalEnding.BanOpening);
        var decision = ban.AdvanceTo(500 * Day);
        Check(decision.Ending == PoliticalEnding.ChooseDirection && decision.Program.Minute == 32 * Day);
        Check(decision.AdvanceTo(600 * Day) == decision);
        Check(BanRoutes.SelectMany(b => b.Sequence).Select(f => f.Id).Distinct().Count() + 1 == 14);
        foreach (var route in BanRoutes)
        foreach (var disposition in Enum.GetValues<LeaderDisposition>())
        {
            var locked = decision.ChooseDirection(route.Id, disposition);
            Throws<InvalidOperationException>(() => locked.ChooseDirection(route.Id, disposition));
            Throws<InvalidOperationException>(() => locked.Program.Cancel(OpenBank.Id));
            Throws<InvalidOperationException>(() => locked.Ban(Rural, true));
            var near = locked.AdvanceTo((18 + 175) * Day - 1);
            Check(!near.ChapterClosed && near.Program.RunningFirst?.Focus.Id == "ban-ending");
            var ended = near.AdvanceTo(500 * Day);
            Check(ended.ChapterClosed && ended.Ending == PoliticalEnding.BanEnded && !ended.AbdicationDone);
            Check(ended.Program.Minute == 193 * Day && ended.Program.Completed.Count == before.Program.Completed.Count + 6);
            Check(ended.Program.Primary == before.Program.Primary && ended.Program.Secondary == before.Program.Secondary);
            Check(ended.Direction == route.Id && ended.Disposition == disposition && !ended.CanGovern);
            Check(ended.AdvanceTo(700 * Day) == ended);
        }
    }

    private static void PowerTransfer()
    {
        var initial = Court();
        Check(initial.Princess == ExecutivePower.DelegatedChair);
        Throws<InvalidOperationException>(() => initial.DeclareSoleParty(true, true, true));
        var privatePlan = initial.Found(FoundingPlan.Consider);
        Throws<InvalidOperationException>(() => privatePlan.DeclareSoleParty(false, false, true));
        Throws<InvalidOperationException>(() => privatePlan.DeclareSoleParty(true, false, false));
        var ending = privatePlan.DeclareSoleParty(true, false, true);
        Check(ending.Dissolved && ending.Form == GovernmentForm.AuthoritarianMonarchy && ending.CrownReorganized);
        Check(ending.ChapterClosed && !ending.AbdicationDone && !ending.CanGovern);
        Throws<InvalidOperationException>(() => ending.Abdicate(true, true));
        Throws<InvalidOperationException>(() => initial.Abdicate(false, false));
        var effective = Epoch.AddMonths(1);
        var spring = new Legislature(Opening, Epoch, 100m, ReturnPrices, CityCouncils.Keys);
        Throws<ArgumentException>(() => spring.File("executive", Draft, Motion.Institutional, establishesExecutive: true));
        Throws<ArgumentException>(() => StartLaw().File("executive", Draft, Motion.Constitution, establishesExecutive: true));
        var central = spring.File("executive", Draft, Motion.Constitution, establishesExecutive: true)
            .OpenRegular().Schedule("executive")
            .Vote("executive", Opening.Deputies.Keys, RoutineVotes);
        Check(central.Bills["executive"].Stage == ActStage.LocalConsent);
        Throws<InvalidOperationException>(() => central.Assent("executive"));
        var towns = Districts.SelectMany(d => d.Cities).Where(c => c != "白榆").ToArray();
        for (int i = 0; i < towns.Length; i++)
            central = central.ReceiveConsent("executive", towns[i], i < 13);
        Check(central.Bills["executive"] is { Cities.Count: 19, ApprovedCities: 13 });
        Throws<InvalidOperationException>(() => central.Assent("executive"));
        Throws<ArgumentException>(() => central.ReceiveConsent("executive", towns[^1], true));
        var approved = central.ReceiveConsent("executive", "白榆", CityCouncils["白榆"].Supporting([Reform]) > 50m);
        Check(approved.Bills["executive"] is { Stage: ActStage.Assent, Cities.Count: 20, ApprovedCities: 14 });
        var notSigned = new RoyalPolitics(Dual, approved, new ChanceSession(7).Capture(), CityCouncils);
        Throws<InvalidOperationException>(() => notSigned.AppointExecutive("executive"));
        var law = approved.Assent("executive", effective: effective);
        var old = new RoyalPolitics(Dual, law, new ChanceSession(7).Capture(), CityCouncils);
        Throws<InvalidOperationException>(() => old.AppointExecutive("executive"));
        var modern = old.AdvanceTo(old.Program.Minute + 31 * Day).AppointExecutive("executive");
        Check(modern.Princess == ExecutivePower.LegalHead && !modern.ChapterClosed);
        Check(modern.Form == GovernmentForm.ExecutiveReform);
        Throws<InvalidOperationException>(() => modern.Abdicate(true, false));
        Throws<InvalidOperationException>(() => initial.Abdicate(true, false));
        Throws<InvalidOperationException>(() => modern.Abdicate(false, true));
        Check(modern.CanGovern && !modern.AbdicationDone && modern.Princess == ExecutivePower.LegalHead);
        foreach (var before in new[] { initial, modern })
        {
            var inheritance = before.Abdicate(true, true);
            Check(inheritance.AbdicationDone && inheritance.Princess == ExecutivePower.Sovereign);
            Check(inheritance.ChapterClosed && !inheritance.CanGovern);
            Check(inheritance.Program.Minute == before.Program.Minute + Day);
            Check(inheritance.AdvanceTo(inheritance.Program.Minute + Day) == inheritance);
            Throws<InvalidOperationException>(() => inheritance.Abdicate(true, true));
        }
        Check(ending.PartyLegal(RoyalParty) && !ending.PartyLegal(Reform));
        Check(initial.PartyLegal(Reform) && !initial.PartyLegal(RoyalParty));
        var ordinary = StartLaw().File("executive", Draft, Motion.Institutional).OpenRegular().Schedule("executive")
            .Vote("executive", Opening.Deputies.Keys, RoutineVotes).Assent("executive");
        var sameName = new RoyalPolitics(Dual, ordinary, new ChanceSession(0).Capture(), CityCouncils);
        Throws<InvalidOperationException>(() => sameName.AppointExecutive("executive"));
        var pending = new RoyalPolitics(new PolicyProgram(Rates).Start(Decree), StartLaw(),
            new ChanceSession(0).Capture(), CityCouncils);
        Check(pending.Princess == ExecutivePower.None && pending.AdvanceTo(7 * Day).Princess == ExecutivePower.DelegatedChair);
    }
}
