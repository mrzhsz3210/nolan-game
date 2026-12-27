using System.Text.Json;
using Nolan.Core.Winter.Politics;

internal static partial class Program
{
    private static void ContestCounting()
    {
        var sample = ElmContest.Read(0, "Oswin", []);
        var other = sample.Cities.Where(c => c.Name != "白榆").Select(c => c.Pie).ToArray();
        foreach (var pie in new[] { new ElmPie(40, 40, 20), new ElmPie(30, 30, 40), new ElmPie(41, 18, 41) })
        {
            Check(pie.Lead == "Neutral");
            Check(ElmContest.Tally([.. other, pie]) == (10, 6, 4));
        }
        var tie = new ElmPie(40, 40, 20);
        Check(tie.Neutral == 20 && tie.Lead == "Neutral");
        var edge = tie.Move("Ilena", "Oswin", .00001m);
        Check(edge.Oswin == 40.00001m && ElmContest.Tally([.. other, edge]) == (11, 6, 3));
        Check(edge.Move("Oswin", "Ilena", .00002m).Lead == "Ilena");
        var empty = edge.Move("Neutral", "Ilena", 21);
        Check(empty.Neutral == 0 && empty.Ilena == 59.99999m && empty.Move("Neutral", "Oswin", 8) == empty);
        Throws<ArgumentException>(() => new ElmPie(30, 30, 30));
        Throws<ArgumentException>(() => new ElmPie(40, 61, -1));
        Throws<ArgumentException>(() => ElmContest.Tally(other));
        Throws<ArgumentException>(() => ElmContest.Tally([.. other, tie, tie]));
        Throws<ArgumentException>(() => edge.Move("Neutral", "Neutral", 0));
        Throws<ArgumentException>(() => edge.Move("Ilena", "Oswin", -1));
        Throws<ArgumentException>(() => edge.Move("Oswin", "Other", 0));
    }

    private static void ContestResources()
    {
        var same = ElmContest.Read(2, "Oswin", [VisitElm]);
        Check(WhiteTown(same).Moves.Single(m => m.Id == "envoy") is { Available: false, Cooldown: 5 });
        Check(WhiteTown(same).Moves.Single(m => m.Id == "draw") is { Available: false, Cooldown: 5 });
        Check(WhiteTown(same).Moves.Single(m => m.Id == "local") is { Available: true, Cooldown: 0 });
        Check(same.Cities.Where(c => c.Name != "白榆").All(c => c.Moves.Single(m => m.Id == "envoy").Available));
        Check(WhiteTown(ElmContest.Read(0, "Ilena", [VisitElm])).Moves.All(m => m.Available));
        var free = ElmContest.Read(0, "Oswin", [VisitElm, VisitElm with { Id = "local" },
            VisitElm with { City = "铎林" }, VisitElm with { City = "铎林", Id = "draw" }]);
        Check(free.Points == 8 && free.Receipts.Sum(r => r.Cost) == 14 && free.Receipts.Sum(r => r.Gain) == 2);
        var draw = VisitElm with { Id = "draw" };
        Check(WhiteTown(ElmContest.Read(0, "Oswin", [draw])).Lead == "Neutral");
        var twice = ElmContest.Read(14, "Oswin", [draw, draw with { Day = 7 }]);
        Check(twice.Points == 24 && twice.Receipts.Sum(r => r.Gain) == 4);
        Check(!WhiteTown(twice).Moves.Single(m => m.Id == "draw").Available);
        Throws<ArgumentException>(() => ElmContest.Read(14, "Oswin", [draw, draw with { Day = 7 }, draw with { Day = 14 }]));

        var exhausted = new ElmContestStart(0, 20, ElmDelivered: 0, CityPromise: true);
        ElmOrder[] history =
        [
            DeferElm with { Day = 0 }, new(1, "System", "白榆", "court"),
            new(2, "System", "白榆", "broken"), DeferElm with { Day = 10 }, DeferElm with { Day = 20 }
        ];
        var scarce = ElmContest.Read(20, "Oswin", history, exhausted);
        Check(WhiteTown(scarce).Pie.Oswin == 5.5m);
        var spent = ElmContest.Read(20, "Oswin", [.. history, draw with { Day = 20 }], exhausted);
        Check(spent.Points == 1 && spent.Receipts is [{ Gain: 1 }]);
        Check(WhiteTown(spent).Pie == WhiteTown(scarce).Pie.Move("Oswin", "Neutral", 5.5m));
        Check(WhiteTown(spent).Trend == "御前 → 中立");
        Throws<ArgumentException>(() => ElmContest.Read(27, "Oswin",
            [.. history, draw with { Day = 20 }, draw with { Day = 27 }], exhausted));
    }

    private static void ContestPressure()
    {
        static ElmMove Local(ElmContestView view, string city) =>
            view.Cities.Single(c => c.Name == city).Moves.Single(m => m.Id == "local");
        var court = new ElmOrder(0, "Oswin", "洛维恩", "local");
        var again = court with { Day = 10 };
        var third = court with { Day = 20 };
        var held = ElmContest.Read(9, "Oswin", [court]);
        var preview = Local(held, "洛维恩");
        Check(preview is { Available: false, Cooldown: 1, Cost: 8 });
        Check(preview.Label.Contains("再次催请") && preview.Direction.Contains("下次催请 10 点"));
        Check(Local(held, "白榆").Cost == 6 && Local(held, "铎林").Cost == 6);
        Check(Local(ElmContest.Read(10, "Ilena", [court]), "洛维恩").Cost == 6);
        Throws<ArgumentException>(() => ElmContest.Read(9, "Oswin", [court, again with { Day = 9 }]));
        Throws<ArgumentException>(() => ElmContest.Read(10, "Oswin", [court, again], new(OswinPoints: 13)));
        var exact = ElmContest.Read(10, "Oswin", [court, again], new(OswinPoints: 14));
        Check(exact.Points == 0 && exact.Receipts.Select(r => r.Cost).SequenceEqual([6, 8]));
        var actual = ElmContest.Read(30, "Oswin", [court, again, third], new(OswinPoints: 24));
        Check(actual.Points == 0 && actual.Receipts.Select(r => r.Cost).SequenceEqual([6, 8, 10]));
        Check(Local(actual, "洛维恩") is { Available: false, Cooldown: 0, Cost: 12 });
        var aloft = court with { City = "铎林", Role = "Ilena" };
        var second = ElmContest.Read(10, "Ilena", [aloft, aloft with { Day = 10 }]);
        Check(second.Points == 6 && Local(second, "铎林").Cost == 10);
        Check(Local(second, "洛维恩").Cost == 6 && Local(second, "白榆").Cost == 6);
        var regular = ElmContest.Read(10, "Ilena", [DeferElm]);
        Check(Local(regular, "白榆").Cost == 6);
        ElmOrder[] signed = [SignElm with { City = "洛维恩" }, DeliverElm with { City = "洛维恩" }];
        var combined = ElmContest.Read(10, "Oswin", [.. signed, court, again]);
        Check(combined.Points == 1 && combined.Pledges is [{ Status: "kept" }]);
        Check(combined.Cities[0].Reply == ElmContest.Read(10, "Oswin", signed).Cities[0].Reply);
        Check(combined.Cities[0].Talks.All(m => !m.Available));
        Throws<ArgumentException>(() => ElmContest.Read(0, "Oswin", [VisitElm with { Id = "draw" }],
            new(OswinPoints: int.MaxValue)));
    }

    private static void ContestEvents()
    {
        var court = new ElmOrder(0, "System", "白榆", "court");
        ElmOrder SystemEvent(string id) => court with { Id = id };
        ElmTown Shift(string id) => WhiteTown(ElmContest.Read(0, "Oswin", [SystemEvent(id)]));
        Check(Shift("court").Pie == new ElmPie(36, 33, 31));
        Check(Shift("kept").Pie == new ElmPie(43, 35, 22) && Shift("kept").Description.Contains("已收"));
        Check(Shift("broken").Pie == new ElmPie(33, 35, 32));
        Check(Shift("cabinet").Pie == new ElmPie(40, 37, 23));
        Check(Shift("oswin").Pie == Shift("kept").Pie && Shift("ilena").Pie == new ElmPie(38, 40, 22));
        Check(WhiteTown(ElmContest.Read(0, "Oswin", [], new(ElmDelivered: 800))).Pie == new ElmPie(36, 34, 30));
        Check(WhiteTown(ElmContest.Read(0, "Oswin", [], new(CityPromise: true))).Description.Contains("旧约"));
        Check(!WhiteTown(ElmContest.Read(0, "Ilena", [], new(CityPromise: true))).Description.Contains("旧约"));
        Check(WhiteTown(ElmContest.Read(6, "Oswin", [])).Pie == new ElmPie(38, 35, 27));
        Check(WhiteTown(ElmContest.Read(7, "Oswin", [])).Pie == new ElmPie(37.75m, 34.75m, 27.5m));
        Check(WhiteTown(ElmContest.Read(7, "Oswin", [VisitElm with { Day = 7 }])).Pie == new ElmPie(45.75m, 34.75m, 19.5m));
        var army = VisitElm with { City = "罗滕瓦尔", Id = "local" };
        var joint = ElmContest.Read(0, "Oswin", [army]).Cities.Single(c => c.Name == army.City);
        var prior = ElmContest.Read(0, "Oswin", []).Cities.Single(c => c.Name == army.City);
        Check(joint.Pie.Oswin > prior.Pie.Oswin && joint.Pie.Ilena > prior.Pie.Ilena);
        Check(joint.Trend == "中立 → 御前、中立 → 公主");
        foreach (var pair in new[] { ("kept", "broken"), ("broken", "kept"), ("court", "court"),
                     ("cabinet", "cabinet"), ("oswin", "ilena"), ("ilena", "oswin") })
            Throws<ArgumentException>(() => ElmContest.Read(0, "Ilena", [SystemEvent(pair.Item1), SystemEvent(pair.Item2)]));
        Throws<ArgumentException>(() => ElmContest.Read(0, "Ilena", [court with { Seed = 4 }]));
        Throws<ArgumentException>(() => ElmContest.Read(0, "Ilena", [court with { Id = "kept", City = "铎林" }]));
        Throws<ArgumentException>(() => ElmContest.Read(0, "Ilena", [court with { Id = "envoy" }]));
        Throws<ArgumentException>(() => ElmContest.Read(0, "Ilena", [VisitElm with { Id = "court" }]));
        Throws<ArgumentException>(() => ElmContest.Read(0, "Karla", []));
    }

    private static void ContestReplay()
    {
        ElmOrder[] story = [SignElm, DeferElm, SignElm with { Day = 2, Role = "Ilena", City = "洛维恩" },
            SignElm with { Day = 2, City = "罗滕瓦尔" }, CloseContest with { Day = 4 }];
        var ended = ElmContest.Read(30, "Oswin", story);
        var other = ElmContest.Read(30, "Ilena", story);
        Check(ended.Pledges is [{ Completed: 7, Status: "broken" }, { Completed: 9, Status: "broken" }]);
        Check(ended.Receipts.Select(r => r.Day).SequenceEqual([0, 2, 8, 10]));
        Check(other.Pledges is [{ Role: "Ilena", Status: "broken", Completed: 9 }]);
        Check(other.Receipts.Select(r => r.Day).SequenceEqual([1, 2, 10]));
        Check(ended.Cities.Select(c => c.Pie).SequenceEqual(other.Cities.Select(c => c.Pie)));
        var before = ElmContest.Read(0, "Oswin", story);
        Check(before.Active && before.Points == 15 && before.Pledges.Single().Status == "pending");
        string expected = JsonSerializer.Serialize(ended);
        ended.Cities[0].Moves[0] = ended.Cities[0].Moves[1];
        ended.Pledges[0] = ended.Pledges[1];
        Check(JsonSerializer.Serialize(ElmContest.Read(30, "Oswin", story)) == expected);
        var years = ElmContest.Read(1500, "Oswin", []);
        var segmented = ElmContest.Read(1500, "Oswin", [VisitElm with { City = "基弗瑙", Day = 992 }]);
        Check(WhiteTown(years).Pie == new ElmPie(0, 0, 100));
        Check(WhiteTown(years).Trend == "御前 → 中立" && WhiteTown(segmented).Trend == WhiteTown(years).Trend);
        foreach (var board in new[] { before, other, years, segmented })
        {
            Check(board.Oswin + board.Ilena + board.Neutral == 20);
            foreach (var city in board.Cities)
            {
                var pie = city.Pie;
                Check(pie.Oswin + pie.Ilena + pie.Neutral == 100 && pie.Oswin >= 0 && pie.Ilena >= 0 && pie.Neutral >= 0);
                var lines = city.Moves.Concat(city.Talks).Select(m => m.Direction + m.Label + m.Reason);
                Check(!lines.Append(city.Reply + city.Description + city.Trend).Any(t => t.Contains('%') || t.Contains("百分点")));
            }
        }
        Throws<ArgumentException>(() => ElmContest.Read(10, "Oswin", [DeferElm, VisitElm]));
        Throws<ArgumentException>(() => ElmContest.Read(0, "Oswin", [VisitElm with { City = "陌生来信" }]));
        Throws<ArgumentException>(() => ElmContest.Read(0, "Oswin", [], new(ElmDelivered: 1001)));
        Throws<ArgumentException>(() => ElmContest.Read(0, "Ilena", [], new(IlenaPoints: -1)));
        Throws<ArgumentException>(() => ElmContest.Read(-1, "Ilena", []));
    }
}
