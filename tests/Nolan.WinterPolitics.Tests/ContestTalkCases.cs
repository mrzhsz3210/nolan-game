using System.Text.Json;
using Nolan.Core.Winter.Politics;

internal static partial class Program
{
    private static readonly ElmOrder SignElm = VisitElm with { Id = "pledge" };
    private static readonly ElmOrder DeliverElm = VisitElm with { Id = "keep" };
    private static readonly ElmOrder CloseContest = new(1, "System", "洛维恩", "close");

    private static void ContestTalks()
    {
        var ask = VisitElm with { Id = "ask" };
        var no = ask with { Seed = 1 };
        var yes = ask with { Seed = 0 };
        var failed = ElmContest.Read(0, "Oswin", [no]);
        Check(failed.Points == 18 && failed.Receipts is [{ Cost: 2, Agreed: false }]);
        Check(!JsonSerializer.Serialize(failed.Receipts[0]).Contains("Conditions"));
        var fake = JsonSerializer.Deserialize<ElmOrder>("""
            {"Day":0,"Role":"Oswin","City":"白榆","Id":"ask","Seed":1,"PriorAnswer":true,"PriorConditions":0}
            """)!;
        Check(ElmContest.Read(0, "Oswin", [fake]).Receipts.Single().Agreed == false);
        Check(WhiteTown(failed).Pie == new ElmPie(38, 35, 27));
        Check(WhiteTown(failed).Talks.Single(m => m.Id == "ask") is { Available: false, Cooldown: 3 });
        Throws<ArgumentException>(() => ElmContest.Read(2, "Oswin", [no, yes with { Day = 2 }]));
        var repeat = ElmContest.Read(7, "Oswin", [no, yes with { Day = 7 }]);
        Check(repeat.Points == 18 && repeat.Receipts[^1] is { Cost: 0, Agreed: false });
        Check(WhiteTown(repeat).Reply == WhiteTown(failed).Reply);
        Check(WhiteTown(repeat).Pie == WhiteTown(ElmContest.Read(7, "Oswin", [no])).Pie);
        Check(repeat.Receipts[^1].Text.Contains("沿用第 0 日"));

        var changed = ask with { Id = "offer", Seed = 0 };
        var success = ElmContest.Read(1, "Oswin", [no, changed, DeferElm]);
        Check(success.Points == 15 && success.Receipts[^1] is { Cost: 3, Agreed: true });
        Check(WhiteTown(success).Lead == "Ilena" && WhiteTown(success).Reply.Contains("准附市方异议"));
        Check(WhiteTown(success).Talks.All(m => !m.Available));
        Throws<ArgumentException>(() => ElmContest.Read(10, "Oswin", [no, changed, SignElm with { Day = 10 }]));
        var court = new ElmOrder(1, "System", "白榆", "court");
        var fresh = ask with { Day = 3, Seed = 3 };
        var reviewed = ElmContest.Read(3, "Oswin", [no, court, fresh]);
        Check(reviewed.Points == 16 && reviewed.Receipts[^1] is { Cost: 2, Agreed: true });
        Check(ElmContest.Read(3, "Oswin", [yes]).Receipts is [{ Agreed: true }]);
        Check(WhiteTown(ElmContest.Read(3, "Oswin", [no, court])).Talks.Single(m => m.Id == "ask").Cost == 2);
        Check(WhiteTown(ElmContest.Read(3, "Ilena", [no, court, fresh])).Reply == "");
        Check(ElmContest.Read(3, "Ilena", [no, court, fresh]).Receipts.Length == 0);
        if (Environment.GetEnvironmentVariable("NOLAN_PRINT_ATLAS") == "1")
            Console.WriteLine($"白榆原问未得 {no.Seed}，原问获准 {yes.Seed}，附异议获准 {changed.Seed}，法院受理后获准 {fresh.Seed}");
    }

    private static void ContestAccord()
    {
        var before = ElmContest.Read(0, "Oswin", [SignElm]);
        Check(before is { Points: 15, Pledges: [{ Day: 0, Due: 7, Status: "pending", Warning: false }] });
        Check(before.Receipts is [{ Cost: 5, Agreed: true }]);
        Check(WhiteTown(before).Reply.Contains("同意联署御前") && WhiteTown(before).Reply.Contains("第 7 日"));
        Check(WhiteTown(before).Talks.Single(m => m.Id == "keep").Available);
        Check(WhiteTown(ElmContest.Read(0, "Oswin", [SignElm with { Seed = 88 }])).Pie == WhiteTown(before).Pie);
        var issued = ElmContest.Read(0, "Oswin", [SignElm, DeliverElm]);
        Check(issued.Pledges is [{ Status: "kept", Completed: 0 }]);
        Check(issued.Points == 15 && WhiteTown(issued).Pie == WhiteTown(before).Pie);
        Throws<ArgumentException>(() => ElmContest.Read(1, "Oswin", [SignElm, DeliverElm, DeliverElm]));
        Throws<ArgumentException>(() => ElmContest.Read(0, "Oswin", [DeliverElm]));
        Check(ElmContest.Read(0, "Ilena", [SignElm]).Pledges.Length == 0);
        var ready = ElmContest.Read(5, "Oswin", [SignElm, CloseContest]);
        Check(ready is { Active: false, Spirit: "", Pledges: [{ Warning: true, Status: "pending" }] });
        Check(WhiteTown(ready).Moves.All(m => !m.Available));
        Check(WhiteTown(ready).Talks.Where(m => m.Available).Single().Id == "keep");
        var timely = ElmContest.Read(8, "Oswin", [SignElm, CloseContest, DeliverElm with { Day = 7 }]);
        var late = ElmContest.Read(8, "Oswin", [SignElm, CloseContest]);
        Check(timely.Pledges is [{ Status: "kept", Completed: 7, Warning: false }]);
        Check(late.Pledges is [{ Status: "broken", Completed: 7, Warning: false }]);
        Check(late.Receipts is [{ Cost: 5 }, { Day: 8, Id: "broken" }]);
        Check(WhiteTown(late).Pie == WhiteTown(timely).Pie.Move("Oswin", "Neutral", 8));
        Check(WhiteTown(late).Reply.Contains("同意联署御前") && WhiteTown(late).Reply.Contains("失约"));
        Check(WhiteTown(ElmContest.Read(120, "Oswin", [SignElm, CloseContest])).Pie == WhiteTown(late).Pie);
        Throws<ArgumentException>(() => ElmContest.Read(8, "Oswin", [SignElm, CloseContest, DeliverElm with { Day = 8 }]));
        Throws<ArgumentException>(() => ElmContest.Read(9, "Oswin", [CloseContest, VisitElm with { Day = 9 }]));
    }

    private static void ContestAuthority()
    {
        var seal = SignElm with { Role = "Ilena" };
        var removed = new ElmOrder(2, "System", "洛维恩", "stripped");
        var then = ElmContest.Read(2, "Ilena", [seal, removed]);
        Check(!then.IlenaHasOffice && then.Pledges.Single().Status == "pending");
        Check(WhiteTown(then).Moves.Single(m => m.Id == "envoy").Available);
        Check(!WhiteTown(then).Moves.Single(m => m.Id == "local").Available);
        var different = then.Cities.Single(c => c.Name == "洛维恩");
        Check(!different.Talks.Single(m => m.Id == "pledge").Available);
        Check(different.Talks.Single(m => m.Id == "ask").Available);
        Throws<ArgumentException>(() => ElmContest.Read(2, "Ilena", [removed, seal with { Day = 2 }]));
        var kept = ElmContest.Read(14, "Ilena", [seal, removed, DeliverElm with { Role = "Ilena", Day = 5 }]);
        Check(!kept.IlenaHasOffice && kept.Pledges is [{ Status: "kept", Completed: 5 }]);
        var demand = SignElm with { City = "铎林" };
        Throws<ArgumentException>(() => ElmContest.Read(0, "Oswin", [demand]));
        Check(ElmContest.Read(0, "Oswin", [new(0, "System", "铎林", "court"), demand])
            .Pledges is [{ City: "铎林", Status: "pending" }]);
    }
}
