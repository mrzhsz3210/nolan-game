using Nolan.Core.Winter.Politics;

internal static partial class Program
{
    private static readonly ElmOrder VisitElm = new(0, "Oswin", "白榆", "envoy");
    private static readonly ElmOrder DeferElm = new(1, "Ilena", "白榆", "local");
    private static ElmTown WhiteTown(ElmContestView view) => view.Cities.Single(c => c.Name == "白榆");

    private static void ContestOpening()
    {
        var before = ElmContest.Read(0, "Oswin", []);
        Check(before is { Oswin: 11, Ilena: 6, Neutral: 3, Points: 20, Spirit: "宪政危机" });
        Check(before.Cities.Length == 20 && before.Cities.Select(c => c.Name).Distinct().Count() == 20);
        Check(before.Cities.All(c => c.Moves.Length == 3 && c.Pie.Lead == c.Lead));
        Check(WhiteTown(before).Pie == new ElmPie(38, 35, 27));
        var visit = ElmContest.Read(0, "Oswin", [VisitElm]);
        Check(visit is { Oswin: 11, Ilena: 6, Neutral: 3, Points: 16 });
        Check(WhiteTown(visit).Pie == new ElmPie(46, 35, 19));
        var change = ElmContest.Read(1, "Ilena", [VisitElm, DeferElm]);
        Check(change is { Oswin: 10, Ilena: 7, Neutral: 3, Points: 14 });
        Check(WhiteTown(change).Pie == new ElmPie(41, 47, 12));
        Check(change.Receipts is [{ Cost: 6, Role: "Ilena", Id: "local" }]);
        Check(WhiteTown(change).Description.Contains("御前代表已到访"));
        ElmOrder[] empty =
        [
            VisitElm with { Id = "local" }, DeferElm with { Day = 0 }, VisitElm with { Role = "Ilena" },
            new(0, "System", "白榆", "oswin")
        ];
        Check(WhiteTown(ElmContest.Read(0, "Oswin", empty)).Pie.Neutral == 0);
        Throws<ArgumentException>(() => ElmContest.Read(0, "Oswin", [.. empty, VisitElm]));
        var lost = ElmContest.Read(7, "Oswin", [VisitElm, DeferElm]);
        Check(WhiteTown(lost).Moves.Single(m => m.Id == "envoy").Available);
        Check(!WhiteTown(lost).Moves.Single(m => m.Id == "local").Available);
        Check(WhiteTown(ElmContest.Read(7, "Oswin", [VisitElm])).Moves.Single(m => m.Id == "local").Available);
        Throws<ArgumentException>(() => ElmContest.Read(1, "Ilena", [DeferElm], new(IlenaHasOffice: false)));
        Throws<ArgumentException>(() => ElmContest.Read(1, "Ilena", [DeferElm], new(ElmDeferral: false)));
        Throws<ArgumentException>(() => ElmContest.Read(2, "Oswin", [VisitElm, VisitElm with { Day = 2, Id = "draw" }]));
        Throws<ArgumentException>(() => ElmContest.Read(0, "Oswin", [VisitElm], new(OswinPoints: 3)));
    }
}
