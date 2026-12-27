using System.Text.Json;
using Nolan.Core.Assembly;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.ElmHearing;

internal static partial class Program
{
    private static readonly string[] HearingChapters = ["Oswin", "Ilena", "Karla", "Celestin", "Mathilde"];

    private static void HearingAgenda()
    {
        string[] stages = ["prepare", "first", "second", "private", "proposals", "sign", "sealed",
            "count", "invoke", "object", "ruling", "read", "announce", "received"];
        foreach (string viewer in HearingChapters.Append("Hall"))
        for (int i = 0; i < stages.Length; i++)
        {
            var v = ElmHearing.Read(viewer, i, i > 5 ? "court" : "");
            Check(v.Phase == i && v.Stage == stages[i] && v.When == ElmHearing.At(i));
            Check(v.When.Year == 1035 && v.When.Month == 11 && v.When.Day == Math.Min(i + 2, 6));
            if (i > 0) Check(v.When > ElmHearing.At(i - 1));
            Check(v.Sitting == (i is 1 or 2 ? i : i is >= 4 and <= 12 ? 3 : 0));
            Check(v.InSession == (v.Sitting != 0) && v.Chair == "克拉拉·福格尔");
            Check(v.Locked == (i is >= 1 and <= 12));
            Check(v.Daily == (v.Locked && viewer is "Celestin" or "Mathilde"));
            Check(v.KnowsPrivate == (i >= 3 && viewer is "Oswin" or "Ilena"));
            Check(v.Pending == (i == 5) && v.Signed == (i >= 6) && v.Received == (i == 13));
            Check(v.CanSubmit == (i == 5 && viewer != "Hall") && !v.CanReconsider);
            if (i <= 5)
                Check(!new[] { "平票", "旧例", "关键一票", "危机" }.Any(v.Notice.Contains));
        }
        var recess = ElmHearing.Read("Ilena", 3);
        Check(!recess.InSession && recess.Locked && recess.KnowsPrivate);
        Check(!ElmHearing.Read("Celestin", 3).KnowsPrivate);
        Check(ElmHearing.At(13) == new DateTime(1035, 11, 6, 17, 0, 0));
        Throws<ArgumentOutOfRangeException>(() => ElmHearing.At(-1));
        Throws<ArgumentOutOfRangeException>(() => ElmHearing.Read("Ilena", 14));
        Throws<ArgumentException>(() => ElmHearing.Read("unknown", 2));
        Throws<ArgumentException>(() => ElmHearing.Read("Hall", 3, "other"));
        Throws<ArgumentException>(() => ElmHearing.Read("Hall", 2, roster: "other"));
        Throws<ArgumentException>(() => ElmHearing.Read("Oswin", 5, "court", submittedIn: "Hall"));
    }

    private static void HearingMandates()
    {
        var limited = new ElmMandate(Attend: false, Named: false);
        Check(limited.Allows(ElmUse.Investigate) && limited.Allows(ElmUse.FileAtCity));
        Check(!limited.Allows(ElmUse.Attend) && !limited.Allows(ElmUse.SubmitOpinion));
        Check(!limited.Allows(ElmUse.PublishExtract) && !limited.Allows(ElmUse.PoliticalEndorsement));
        var publicOnly = limited with { Investigate = false, File = false, Publish = true, Attend = true };
        Check(!publicOnly.Allows(ElmUse.Investigate) && !publicOnly.Allows(ElmUse.FileAtCity));
        Check(publicOnly.Allows(ElmUse.PublishExtract) && !publicOnly.Allows(ElmUse.PublishHouseholdDetails));
        foreach (var item in new[] { limited, publicOnly, limited with { Named = true } })
        {
            var stop = ElmHearing.Read("Celestin", 5, mandate: item);
            Check(stop.Pending && !stop.CanSubmit);
            Throws<InvalidOperationException>(() => ElmHearing.Submit("Oswin", "court", mandate: item));
            Throws<InvalidOperationException>(() => ElmHearing.Read("Hall", 6, "court", mandate: item));
        }
        var initial = ElmHearing.Prepare(limited, new(Explained: true, Publish: true), 0);
        Check(initial.Allows(ElmUse.SubmitOpinion) && !initial.Allows(ElmUse.PoliticalEndorsement));
        for (int phase = 1; phase <= 12; phase++)
            Throws<InvalidOperationException>(() => ElmHearing.Prepare(initial, limited, phase));
        Throws<InvalidOperationException>(() => ElmHearing.Prepare(initial, limited, 13));
        Throws<InvalidOperationException>(() => ElmHearing.Prepare(initial, initial with { FollowUp = true }, 0));
        var after = ElmHearing.Prepare(initial, initial with { FollowUp = true }, 13);
        var same = ElmHearing.Read("Celestin", 13, "house");
        var followed = ElmHearing.Read("Celestin", 13, "house", mandate: after);
        Check(followed.FollowUp && followed.Explained && followed.CanPublish);
        Check(!same.FollowUp && !same.Explained && !same.CanPublish);
        Check(followed.CourtWin == same.CourtWin && followed.Seats.SequenceEqual(same.Seats));
        Check(!ElmHearing.Read("Celestin", 12, "house", mandate: after).FollowUp);
        Check(!ElmHearing.Read("Oswin", 13, "house", mandate: after).Explained);
    }

    private static void HearingSignatures()
    {
        foreach (string viewer in HearingChapters)
        {
            var sign = ElmHearing.Read(viewer, 5);
            Check(sign.Pending && !sign.Signed && sign.Opinion == "" && sign.SignedAt == null);
            Throws<InvalidOperationException>(() => ElmHearing.Submit(viewer, "court", byPlayer: false));
            Throws<InvalidOperationException>(() => ElmHearing.Submit(viewer, ""));
            Throws<InvalidOperationException>(() => ElmHearing.Submit(viewer, "court", phase: 4));
            Throws<InvalidOperationException>(() => ElmHearing.Submit(viewer, "court", phase: 6));
            foreach (int later in new[] { 6, 7, 11, 12, 13 })
                Throws<InvalidOperationException>(() => ElmHearing.Read(viewer, later));
            var first = ElmHearing.Submit(viewer, "house");
            Check(first == new ElmSubmission("house", false, false, false));
            Check(ElmHearing.Submit(viewer, "house", first.Opinion) == new ElmSubmission("house", false, false, true));
            var prior = ElmHearing.Read(viewer, 5, "house", submittedIn: "Oswin");
            Check(!prior.Pending && !prior.CanSubmit && prior.CanReconsider == (viewer == "Celestin"));
            if (viewer != "Celestin")
            {
                Check(prior.Opinion == "");
                Check(ElmHearing.Submit(viewer, "court", "house", confirm: true).Opinion == "house");
            }
            else Check(prior.Opinion == "house");
        }
        Throws<ArgumentException>(() => ElmHearing.Submit("Hall", "court"));
        Throws<ArgumentException>(() => ElmHearing.Submit("Celestin", "either"));
        var pending = ElmHearing.Submit("Celestin", "court", "house");
        Check(pending.RequiresConfirmation && !pending.Fork && pending.Opinion == "house");
        var cancel = ElmHearing.Submit("Celestin", "", pending.Opinion);
        Check(cancel.Reused && !cancel.Fork && !cancel.RequiresConfirmation && cancel.Opinion == "house");
        var split = ElmHearing.Submit("Celestin", "court", pending.Opinion, confirm: true);
        Check(split.Fork && !split.Reused && split.Opinion == "court");
        Check(ElmHearing.Read("Oswin", 13, split.Opinion).CourtWin == true);
        Check(ElmHearing.Read("Oswin", 13, pending.Opinion).CourtWin == false);
    }

    private static void HearingVoting()
    {
        foreach (var (name, legal, members, present, abstain, changed) in new[]
        {
            ("full", 46, 46, 46, 0, 6), ("absent", 46, 46, 45, 1, 6), ("away", 46, 46, 45, 1, 8),
            ("vacant", 46, 45, 45, 1, 8), ("retired", 45, 45, 45, 1, 6), ("mixed", 45, 44, 44, 0, 8)
        })
        foreach (string choice in new[] { "court", "house" })
        {
            var before = ElmHearing.Read("Hall", 6, choice, name);
            var votes = ElmHearing.Read("Hall", 7, choice, name);
            var result = ElmHearing.Read("Hall", 12, choice, name);
            var rows = votes.Seats;
            Check(before.Seats.All(s => s.Vote == "" && !s.Changed));
            Check(votes.Quorum && votes.Statutory == legal && votes.Incumbent == members);
            Check(votes.Present == present && votes.Needed == members / 2 + 1 && votes.Abstain == abstain);
            Check(rows.Length == 46 && rows.Select(s => s.Number).SequenceEqual(Enumerable.Range(1, 46)));
            Check(rows.Count(s => s.Status == "注销") == 46 - legal && rows.Count(s => s.Status == "空缺") == legal - members);
            Check(rows.Count(s => s.Status == "在席") == present && rows.Count(s => s.Status == "缺席") == members - present);
            Check(rows.Where(s => s.Status != "在席").All(s => s.Vote == "" && !s.Changed));
            Check(rows.Where(s => s.Status == "在席").Select(s => s.MemberId).Distinct().Count() == present);
            Check(rows.Single(s => s.Changed).Number == changed);
            Check(rows[changed - 1] is { Vote: "法院", Status: "在席", District: "铎林单列区" });
            Check(rows.Count(s => s.Vote == "法院") == votes.Court && rows.Count(s => s.Vote == "议会") == votes.House);
            Check(rows.Count(s => s.Vote == "弃权") == abstain && rows[0].Vote == "议会" && rows[^1].Vote == "议会");
            int tied = (present - abstain) / 2;
            Check(votes.Court == tied && votes.House == tied && !votes.Invoked && votes.CourtWin == null);
            Check(!rows.Any(s => s.Name.Contains("塞莉斯汀") || s.Name.Contains("奥斯温")));
            Check(result.Seats.SequenceEqual(rows) && result.Incumbent == members);
            Check(result.FinalCourt == tied + (choice == "court" ? 1 : 0));
            Check(result.FinalHouse == tied + (choice == "house" ? 1 : 0));
            Check(result.FinalCourt + result.FinalHouse + abstain == present + 1);
            rows[changed - 1] = rows[0];
            Check(ElmHearing.Read("Hall", 12, choice, name).Seats.SequenceEqual(result.Seats));
        }
        Check(ElmHearing.Read("Hall", 7, "court").Seats[5] is { Name: "格蕾特·朗格", Changed: true });
        var alt = ElmHearing.Read("Hall", 7, "court", "absent").Seats;
        Check(!alt.Any(s => s.Name == "格蕾特·朗格") && alt[5].MemberId == "member-06");
        Check(alt[29].Status == "缺席" && alt[21].Vote == "弃权");
        Check(ElmHearing.Read("Hall", 7, "court", "away").Seats[5] is { Status: "缺席", Changed: false });
    }

    private static void HearingQuorum()
    {
        var active = ElmHearing.Read("Hall", 4).Seats.Select(s => s.MemberId).ToArray();
        Check(!ElmHearing.CheckAttendance("full", active[..23]).HasQuorum(AssemblyMatter.Ordinary));
        Check(ElmHearing.CheckAttendance("full", active[..24]).HasQuorum(AssemblyMatter.Ordinary));
        var other = active.Where(s => s != "grete-lange").Take(23).ToArray();
        var ordinary = ElmHearing.CheckAttendance("vacant", other);
        Check(ordinary.HasQuorum(AssemblyMatter.Ordinary) && !ordinary.HasQuorum(AssemblyMatter.ConstitutionalAmendment));
        Check(ElmHearing.CheckAttendance("retired", other).HasQuorum(AssemblyMatter.ConstitutionalAmendment));
        Throws<ArgumentException>(() => ElmHearing.CheckAttendance("absent", ["grete-lange"]));
        Throws<ArgumentException>(() => ElmHearing.CheckAttendance("vacant", ["grete-lange"]));
        Throws<ArgumentException>(() => ElmHearing.CheckAttendance("retired", ["member-45"]));
        Throws<ArgumentException>(() => ElmHearing.CheckAttendance("full", [active[0], active[0]]));
        Throws<ArgumentException>(() => ElmHearing.CheckAttendance("full", ["Celestin"]));
        Throws<ArgumentException>(() => ElmHearing.CheckAttendance("full", ["Oswin"]));
    }

    private static void HearingVisibility()
    {
        foreach (string viewer in HearingChapters.Append("Hall"))
        for (int i = 0; i <= 13; i++)
        {
            var court = ElmHearing.Read(viewer, i, "court", submittedIn: "Oswin");
            var house = ElmHearing.Read(viewer, i, "house", submittedIn: "Oswin");
            bool floor = viewer is "Hall" or "Celestin" or "Ilena";
            int knows = viewer == "Celestin" ? 5 : floor ? 11 : 13;
            if (i < knows)
            {
                Check(JsonSerializer.Serialize(court) == JsonSerializer.Serialize(house));
                Check(court.Opinion == "" && court.SubmittedIn == "");
            }
            else Check(court.Opinion == "court" && house.Opinion == "house");
            Check(court.Invoked == (i >= (floor ? 8 : 13)) && court.Invoked == house.Invoked);
            Check(court.Objected == (i >= (floor ? 9 : 13)) && court.Ruled == (i >= (floor ? 10 : 13)));
            Check(court.ReadAloud == (i >= (floor ? 11 : 13)));
            Check(court.Announced == (i >= (floor ? 12 : 13)));
            Check(court.Seats.SequenceEqual(house.Seats));
            if (i < (floor ? 7 : 13))
                Check(court.Seats.All(s => !s.Changed && s.Vote == "") && court.Court + court.House + court.Abstain == 0);
            if (!court.Announced)
                Check(court.CourtWin == null && house.CourtWin == null && court.FinalCourt + court.FinalHouse == 0);
            else Check(court.CourtWin == true && house.CourtWin == false);
        }
        var late = ElmHearing.Read("Oswin", 13, "house", submittedIn: "Karla");
        Check(late.SignedAt == ElmHearing.At(6) && late.ReadAt == ElmHearing.At(11));
        Check(late.AnnouncedAt == ElmHearing.At(12) && late.ReceivedAt == ElmHearing.At(13));
        Check(late.SubmittedIn == "Karla");
        Check(ElmHearing.Read("Hall", 11, "court").FinalCourt == 0);
        Check(ElmHearing.Read("Hall", 12, "court").CourtWin == true);
        Check(ElmHearing.Read("Oswin", 12, "court").CourtWin == null);
    }
}
