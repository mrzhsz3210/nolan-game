using Nolan.Core.Winter.Economy;
using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Economy.WinterCalibration;

internal static partial class Program
{
    private static CityPoliticalView[] Survey(ElmSupportInput? input = null, int day = 366,
        string viewer = "Oswin", string poll = "") =>
        WinterCabinet.CityPolitics(day, "", "", "", "", viewer: viewer, poll: poll, support: input);

    private static void SupportCensus()
    {
        var original = Survey();
        Check(original.Length == 20 && original.All(c => c.Support != null));
        var figures = original.Select(c => c.Support!).ToArray();
        Check(figures.Sum(c => c.Population) == 4_040_000);
        var average = figures.Sum(c => c.Population * c.Percent) / 4_040_000;
        Check(figures.All(c => c.NationalPercent == average) && average != figures.Average(c => c.Percent));
        foreach (var city in original)
        {
            var support = city.Support!;
            Check(support.Population == Cities.Single(d => d.Name == city.Name).Population);
            Check(support.Groups.Length == 10 && support.Groups.Select(g => g.Name).Distinct().Count() == 10);
            Check(support.Groups.Sum(g => g.Population) == support.Population);
            Check(support.Groups.All(g => g.Population >= 0 && g.Percent is >= 0 and <= 100));
            Check(support.Percent == decimal.Round(support.Groups.Sum(g => g.Population * g.Percent)
                / support.Population, 6));
        }
        var elm = Place(original).Support!;
        Check(elm is { Population: 185000, Percent: 51 } && elm.Groups.Average(g => g.Percent) != 51);
        Check(Snapshot(original) == Snapshot(Survey(new())));
    }

    private static void SupportResults()
    {
        var market = new MarketInput(Day(12, 31), "full", "audit", true, "stagger", "focus",
            false, "import", "b", true);
        var focus = WinterMarket.Evaluate(market);
        var share = WinterMarket.Evaluate(market with { Roster = "share" });
        Check(focus.Wages == 2400 && focus.Wages == share.Wages && focus.ShortHomes == 20 && share.ShortHomes == 0);
        var request = new OfficeInput(366, true, true, true, true, Day(11, 10), Day(12, 20),
            "erase", "aid", true, "field", "refer", false, false, false);
        var issued = WinterOffice.Evaluate(request);
        var waiting = WinterOffice.Evaluate(request with { TransferLimit = 0 });
        Check(issued.Listed == 1000 && issued.Listed == waiting.Listed);
        Check(issued.Delivered == 1000 && waiting.Delivered == 800);
        var a = Place(Survey(new(waiting.Delivered, focus.ShortHomes))).Support!;
        var b = Place(Survey(new(issued.Delivered, focus.ShortHomes))).Support!;
        var c = Place(Survey(new(issued.Delivered, share.ShortHomes))).Support!;
        Check(a.Percent == 49.822357m && b.Percent == 51.645395m && c.Percent == 52.177643m);
        Check(decimal.Round(a.NationalPercent, 6) == 55.033945m);
        Check(decimal.Round(b.NationalPercent, 6) == 55.117425m);
        Check(decimal.Round(c.NationalPercent, 6) == 55.141798m);
        static decimal Opinion(MunicipalSupport result, string name) => result.Groups.Single(g => g.Name == name).Percent;
        Check(Opinion(b, "产业与运输工人") - Opinion(a, "产业与运输工人") == 4);
        Check(Opinion(c, "产业与运输工人") - Opinion(b, "产业与运输工人") == 4);
        Check(Opinion(b, "家庭经营农户") - Opinion(a, "家庭经营农户") == 1);
        Check(Opinion(b, "家庭经营农户") == Opinion(c, "家庭经营农户"));
        Check(Opinion(c, "行政公职人员") == Opinion(a, "行政公职人员"));
        Check(a.Note.Contains("实领 800 户") && a.Note.Contains("工钱不足 20 户"));
        Check(c.Note.Contains("实领 1000 户") && c.Note.Contains("工钱不足 0 户"));
        if (Environment.GetEnvironmentVariable("NOLAN_PRINT_ATLAS") == "1")
            foreach (var elm in new[] { a, b, c })
                Console.WriteLine($"{elm.Note} 白榆 {elm.Percent:F6}% 全国 {elm.NationalPercent:F6}%");
    }

    private static void SupportTiming()
    {
        var both = new ElmSupportInput(1000, 20);
        foreach (var input in new[] { both with { Delivered = 799 }, both with { Delivered = 1001 },
                     both with { ShortHomes = -1 }, both with { ShortHomes = 101 } })
            Throws<ArgumentOutOfRangeException>(() => Survey(input));
        Check(Snapshot(Survey(both, Day(10, 16))) == Snapshot(Survey(null, Day(10, 16))));
        Check(Snapshot(Survey(both, Day(10, 17))) == Snapshot(Survey(new(null, 20), Day(10, 17))));
        Check(Snapshot(Survey(new(800), Day(11, 30))) == Snapshot(Survey(null, Day(11, 30))));
        Check(Place(Survey(new(800), Day(12))).Support!.Note.Contains("实领 800 户"));
        Check(Place(Survey(both, Day(12, 25))).Support!.Note == Place(Survey(new(null, 20))).Support!.Note);
        Check(Place(Survey(new(828), Day(12, 26))).Support!.Note.Contains("实领 828 户"));
        Check(Place(Survey(new(800, 100))).Support!.Groups.All(g => g.Percent is >= 0 and <= 100));
        Check(Snapshot(Survey(both)) == Snapshot(Survey(both)));
        Check(Place(Survey()).Support!.Percent == 51);
    }

    private static void SupportIsolation()
    {
        foreach (var poll in new[] { "official", "expanded" })
        {
            var before = Survey(new(800, 20), poll: poll);
            var after = Survey(new(1000, 0), poll: poll);
            foreach (var c in before)
            {
                var other = Place(after, c.Name);
                Check(c.Loyalty == other.Loyalty && c.Council.SequenceEqual(other.Council));
                Check(c.Currents.SequenceEqual(other.Currents));
                Check(c.After.SequenceEqual(other.After) == (c.Name != "白榆"));
                Check((c.Support!.Percent == other.Support!.Percent) == (c.Name != "白榆"));
            }
            foreach (var viewer in new[] { "Ilena", "Karla", "Celestin", "Mathilde", "public", "other" })
            {
                var hidden = Survey(new(800, 100), viewer: viewer, poll: poll);
                Check(hidden.All(c => c.Support == null));
                Check(Snapshot(hidden) == Snapshot(Survey(null, viewer: viewer, poll: poll)));
            }
        }
    }
}
