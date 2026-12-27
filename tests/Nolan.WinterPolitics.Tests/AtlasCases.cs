using System.Text.Json;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

internal static partial class Program
{
    private static CityPoliticalView[] Atlas(int month = 12, int day = 31, string visit = "ledger",
        string print = "issue", string network = "meeting", string release = "sign", string argument = "time",
        string viewer = "Karla", string poll = "") =>
        WinterCabinet.CityPolitics(new DateOnly(1028, month, day).DayNumber - Epoch.DayNumber,
            visit, print, network, release, argument, viewer, poll);

    private static CityPoliticalView Place(CityPoliticalView[] map, string name = "白榆") => map.Single(c => c.Name == name);
    private static decimal Share(PoliticalShare[] table, string name) => table.Single(c => c.Name == name).Percent;
    private static string Snapshot(CityPoliticalView[] map) => JsonSerializer.Serialize(map);

    private static void AtlasBoundaries()
    {
        var original = WinterCabinet.CityPolitics(0, "", "", "", "");
        Check(original.Length == 20 && original.Select(c => c.Name).SequenceEqual(Districts.SelectMany(d => d.Cities)));
        var groups = original.GroupBy(c => c.District).ToArray();
        Check(groups.Count(g => g.Count() == 4) == 4 && groups.Count(g => g.Count() == 1) == 4);
        Check(groups.Sum(g => g.Select(c => c.Seats).Distinct().Single()) == 44);
        Check(Place(original).District == "白榆平原联合区" && Place(original).Seats == 8);
        Check(Share(Place(original).Currents, "社会改良主义") == 12);
        Check(Share(Place(original).Council, "社会改良党") == 13);
        Check(original.All(c => c.Loyalty == null && c.Contacts == null && c.Copies == null && c.Risk == "" &&
            c.Note == "" && c.After.Length == 0 && c.Election == ""));
        foreach (var c in original.Concat(Atlas()).Concat(Atlas(viewer: "Oswin")))
        {
            Check(c.Currents.Length == 10 && c.Currents[^1].Name == "无明确政治倾向");
            Check(c.Council.Length == 8);
            foreach (var table in new[] { c.Currents, c.Council })
            {
                Check(table.All(p => p.Percent >= 0m) && table.Sum(p => p.Percent) == 100m);
                Check(table.Select(p => p.Name).Distinct().Count() == table.Length);
                Check(table.All(p => !p.Name.Contains("卡拉")));
            }
        }
        var january = Atlas(1, 31, viewer: "Oswin");
        var february = Atlas(2, 1, viewer: "Oswin");
        Check(Place(january, "铎林").Loyalty == 52 && Place(february, "铎林").Loyalty == 51);
        Check(Place(january, "洛维恩").Loyalty == 78 && Place(february, "洛维恩").Loyalty == 79);
        Check(Place(january).Loyalty == 61 && Place(february).Loyalty == 61);
        Check(Share(Place(february).Currents, "无明确政治倾向") == 1.95m);
        Check(Place(february).Currents.SequenceEqual(Place(Atlas(2, 29)).Currents));
        Check(Place(original).Council.SequenceEqual(Place(Atlas()).Council));
        Throws<ArgumentOutOfRangeException>(() => WinterCabinet.CityPolitics(-1, "", "", "", ""));
        Throws<ArgumentException>(() => Atlas(poll: "choose-the-result"));
    }

    private static void PressSchedule()
    {
        Check(Place(Atlas(10, 16)) is { Contacts: 2, Copies: 0, Risk: "平静" });
        Check(Place(Atlas(10, 17)) is { Contacts: 10, Copies: 0, Risk: "平静" });
        Check(Place(Atlas(10, 17, "mill")) is { Contacts: 17, Copies: 0, Risk: "渐受注意" });
        Check(!Place(Atlas(11, 1)).Note.Contains("工时") && Place(Atlas(11, 2)).Note.Contains("工时"));
        Check(Place(Atlas(11, 5)).Copies == 0 && Place(Atlas(11, 6)) is { Copies: 320, Risk: "渐受注意" });
        Check(Place(Atlas(11, 6)).Note.Contains("工时 12 条，工钱 4 条"));
        Check(Place(Atlas(11, 6, argument: "wage")).Note.Contains("工时 4 条，工钱 12 条"));
        Check(Place(Atlas(11, 6, argument: "both")).Note.Contains("工时 8 条，工钱 8 条"));
        Check(Place(Atlas(11, 6, argument: "")).Note.Contains("工时 4 条，工钱 4 条"));
        Check(Place(Atlas(12, 5)).Contacts == 10 && Place(Atlas(12, 6)) is { Contacts: 20, Risk: "偏高" });
        Check(!Place(Atlas(12, 11)).Note.Contains("核查组") && Place(Atlas(12, 12)).Note.Contains("核查组"));
        Check(Place(Atlas(visit: "mill")) is { Contacts: 27, Copies: 320, Risk: "偏高" });
        Check(Place(Atlas(visit: "mill", print: "circle", network: "pairs", release: "quiet"))
            is { Contacts: 21, Copies: 60, Risk: "平静" });
        Check(Place(Atlas(visit: "mill", print: "circle", network: "pairs", release: ""))
            is { Contacts: 21, Copies: 60, Risk: "渐受注意" });
        Check(Snapshot(Atlas(visit: "mill")) == Snapshot(Atlas(visit: "mill", release: "")));
        Check(Place(Atlas(visit: "")) is { Contacts: 2, Copies: 0, Risk: "平静" });
        Check(Place(Atlas(print: "")) is { Contacts: 10, Copies: 0, Risk: "平静" });
        Check(Snapshot(Atlas(network: "")) == Snapshot(Atlas(network: "", release: "")));
    }

    private static void TwoCityDebate()
    {
        Check(Place(Atlas(11, 13), "铎林").Copies == null);
        var firstLetter = Place(Atlas(11, 14), "铎林");
        Check(firstLetter is { Contacts: 0, Copies: 0 } && firstLetter.Note.Contains("外埠报纸"));
        Check(Place(Atlas(12, 9, print: "circle"), "铎林").Copies == null);
        Check(Place(Atlas(12, 10, print: "circle"), "铎林").Note.Contains("工友转述"));
        Check(Place(Atlas(12, 15, print: "circle", network: "pairs"), "铎林").Copies == null);
        Check(Place(Atlas(12, 16, print: "circle", network: "pairs"), "铎林") is { Contacts: 0, Copies: 0 });
        var time = Atlas();
        var pay = Atlas(argument: "wage");
        var combined = Atlas(argument: "both");
        var without = Atlas(print: "");
        foreach (var c in time)
        {
            var second = Place(pay, c.Name);
            var third = Place(combined, c.Name);
            Check(c.Council.SequenceEqual(second.Council));
            if (c.Name is "白榆" or "铎林")
            {
                Check(Share(c.Currents, "社会改良主义") > Share(third.Currents, "社会改良主义"));
                Check(Share(second.Currents, "诸城自治主义") > Share(third.Currents, "诸城自治主义"));
                Check(Share(c.Currents, "社会主义") == Share(Place(without, c.Name).Currents, "社会主义"));
            }
            else
                Check(c.Currents.SequenceEqual(second.Currents) && c.Currents.SequenceEqual(Place(without, c.Name).Currents));
        }
    }

    private static void AtlasKnowledge()
    {
        foreach (string viewer in new[] { "public", "Oswin", "Ilena", "Celestin", "Mathilde", "unknown" })
        {
            var publicMap = Atlas(viewer: viewer, poll: "expanded");
            Check(publicMap.All(c => c.Contacts == null && c.Copies == null && c.Risk == ""));
            Check(publicMap.All(c => c.Loyalty.HasValue == (viewer == "Oswin")));
            Check(publicMap.Count(c => c.Note.Length > 0) == 2);
            Check(Place(publicMap).Note.Contains("匿名") && !Place(publicMap).Note.Contains("班簿"));
            Check(Snapshot(publicMap) == Snapshot(Atlas(visit: "mill", network: "pairs", release: "quiet",
                viewer: viewer, poll: "expanded")));
            Check(Snapshot(Atlas(print: "circle", viewer: viewer, poll: "official")) ==
                Snapshot(Atlas(visit: "", viewer: viewer, poll: "official")));
            Check(Snapshot(Atlas(11, 5, viewer: viewer)) == Snapshot(Atlas(11, 5, visit: "", viewer: viewer)));
        }
        Check(Place(Atlas(11, 13, viewer: "public"), "铎林").Note == "");
        Check(Place(Atlas(11, 14, viewer: "public"), "铎林").Note.Contains("匿名"));
        Check(Place(Atlas(viewer: "karla")).Contacts == 20);
        var report = Atlas(poll: "official");
        string original = Snapshot(report);
        report[0].Currents[0] = report[0].Council[0] = report[0].After[0] = new("串写", 333);
        Check(Snapshot(Atlas(poll: "official")) == original);
    }

    private static void AtlasElection()
    {
        var official = Atlas(poll: "official");
        var expanded = Atlas(poll: "expanded");
        var another = Atlas(argument: "wage", poll: "expanded");
        foreach (var c in official)
        {
            var second = Place(expanded, c.Name);
            Check(c.Election.Contains("官员互选") && second.Election.Contains("扩大选举"));
            Check(c.Council.SequenceEqual(second.Council) && c.Currents.SequenceEqual(second.Currents));
            Check(!c.After.SequenceEqual(second.After));
            Check(c.After.Length == 8 && c.After.Sum(p => p.Percent) == 100m && c.After.All(p => p.Percent >= 0));
            Check(second.After.Length == 8 && second.After.Sum(p => p.Percent) == 100m && second.After.All(p => p.Percent >= 0));
            Check(second.After.SequenceEqual(Place(another, c.Name).After) == (c.Name is not ("白榆" or "铎林")));
            if (Environment.GetEnvironmentVariable("NOLAN_PRINT_ATLAS") == "1")
                Console.WriteLine($"{c.Name} {c.Election} {second.Election}");
        }
        Check(Place(official).Election.Contains("65.526% 赞成，3/4 城通过同版名单"));
        Check(Place(official).Election.Contains("第 22 席改由社会改良党出任"));
        Check(Place(expanded).Election.Contains("54.0643% 赞成，1/4 城通过同版名单"));
        Check(Place(expanded).Election.Contains("原代表留任"));
        Check(official.Concat(expanded).All(c => c.Election.Contains("20 席承诺核账，冬赈仍须另议")));
        Check(official.All(c => c.Election.Contains("登记后")));
        Check(expanded.Count(c => c.Election.Contains("原代表留任")) == 4);
        var september = Atlas(9, 30, viewer: "Oswin", poll: "official");
        var october = Atlas(10, 1, viewer: "Oswin", poll: "official");
        Check(Place(september, "魏登哈芬").Loyalty == 69 && Place(october, "魏登哈芬").Loyalty == 70);
        Check(Place(september).Election.Contains("2/4 城") && Place(october).Election.Contains("3/4 城"));
        Check(Opening.Roster.Seats["seat-22"].MemberId == "member-22");
        Check(Opening.ConfirmedSeats("trial-audit") == 0 && Opening.CountAlliance("chamber") == 24);
    }
}
