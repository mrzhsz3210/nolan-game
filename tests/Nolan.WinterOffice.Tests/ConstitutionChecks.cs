using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

internal static partial class Program
{
    private static void DraftCatalogue()
    {
        string[] select = ["appoint", "elect", "nominate"];
        string[] authority = ["limited", "executive", "responsible"];
        string[] removal = ["direct", "report", "confirm"];
        string[] succession = ["both", "leave", "interim"];
        int count = 0;
        foreach (var s in Enum.GetValues<SelectionClause>())
        foreach (var a in Enum.GetValues<AuthorityClause>())
        foreach (var r in Enum.GetValues<RemovalClause>())
        foreach (var t in Enum.GetValues<SuccessionClause>())
        {
            var terms = new ChancellorTerms(s, a, r, t);
            var path = $"draft start {select[(int)s]} advance {authority[(int)a]} advance";
            var options = Page(path).Choices;
            Check(options.Length > 0);
            bool next = options.Any(c => c.Id == removal[(int)r]);
            bool accept = false;
            if (next)
            {
                path += " " + removal[(int)r] + " advance";
                var endings = Page(path).Choices;
                Check(endings.Length > 0);
                accept = endings.Any(c => c.Id == succession[(int)t]);
            }
            Check(accept == terms.Compatible(true));
            if (accept)
            {
                count++;
                path += " " + succession[(int)t];
                Check(Page(path).Choices.Single().Id == "finish");
                Check(Page(path + " finish").Choices.Any(c => c.Id == "propose"));
                var term = Seated(terms);
                Check(term.Spirit.Count == 1 && term.Spirit.Version.Terms == terms);
                Check(term.Spirit.Coordination > 0 && term.Spirit.Intervention > 0 && term.Spirit.Relief > 0);
            }
            else Throws<ArgumentException>(() => new ChancellorAmendment(terms, true, true, Opening));
        }
        Check(count == WinterConstitutions.Versions.Length && count < 81);
    }

    private static void CabinetSpirit()
    {
        var term = Seated(Usual with { Authority = AuthorityClause.Responsible });
        var before = term.Fork();
        var spirit = term.Spirit;
        long start = term.Minute;
        int baseValue = spirit.Coordination;
        Check(!spirit.Observe(start, 70, 3, 0, true, true));
        term.AdvanceTo(start + Days(32));
        Check(spirit.Observe(term.Minute, 70, 3, 0, true, true));
        Check(spirit.Count == 1 && spirit.Coordination == baseValue + 2 && spirit.Phase == "协作");
        Check(!spirit.Observe(term.Minute, 70, 3, 2, true, true));
        Check(spirit.Observe(term.Minute, 70, 3, 0, true, false, true));
        Check(spirit.Count == 1 && spirit.Coordination == baseValue - 2 && spirit.Phase == "分歧");
        Check(term.Terms == before.Terms && term.Court.Desk.Mandate == before.Court.Desk.Mandate);
        Check(term.Court.Prestige == before.Court.Prestige && before.Spirit.Coordination == baseValue);
    }
}
