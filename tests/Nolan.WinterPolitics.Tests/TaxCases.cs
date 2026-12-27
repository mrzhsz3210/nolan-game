using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

internal static partial class Program
{
    private static void TaxDocuments()
    {
        var vote = StartLaw().File(Previous, Draft, Motion.Ordinary).File(Tax, "a", Motion.Tax)
            .OpenRegular().Schedule(Previous).Schedule(Tax);
        Check(vote.Session!.Left == 2 && vote.Session.Order.SequenceEqual([Previous, Tax]));
        Throws<InvalidOperationException>(() => vote.ReturnIncompleteTax(Previous));
        var incomplete = vote.ReturnIncompleteTax(Tax);
        Check(incomplete.Session!.Left == 4 && incomplete.Session.Order.Single() == Previous);
        Check(incomplete.Prestige == vote.Prestige && incomplete.Bills[Tax].Stage == ActStage.NeedsDocuments);
        Check(incomplete.Bills[Tax].Record.IsEmpty && incomplete.Bills[Tax].Returns.IsEmpty);
        Check(incomplete.Bills[Previous] == vote.Bills[Previous] && incomplete.Bills[Tax].ResubmitFrom == null);
        Throws<InvalidOperationException>(() => incomplete.Vote(Tax, Opening.Deputies.Keys, RoutineVotes));
        Throws<InvalidOperationException>(() => incomplete.ReturnIncompleteTax(Tax));
        var defeated = vote.Vote(Tax, Opening.Deputies.Keys, BaseVotes);
        Check(defeated.Session!.Left == 2 && defeated.Bills[Tax].ResubmitFrom == Epoch.AddMonths(3));
        Throws<InvalidOperationException>(() => defeated.ReturnIncompleteTax(Tax));
        var other = defeated.Vote(Previous, Opening.Deputies.Keys, RoutineVotes).Assent(Previous, true);
        Check(other.Advance(Epoch.AddMonths(1)).OpenRegular().Session!.Order.Single() == Previous);
    }

    private static void TaxPairing()
    {
        var date = Epoch.AddYears(1);
        var voted = StartLaw().File(Tax, "a", Motion.Tax).File(Budget, Draft, Motion.AnnualBudget)
            .File(Bill, Draft, Motion.Supplement).OpenRegular().Schedule(Tax).Vote(Tax, Opening.Deputies.Keys, RoutineVotes);
        Throws<InvalidOperationException>(() => voted.PairTaxBudget(Budget, Tax));
        var enacted = voted.Assent(Tax, effective: date);
        Throws<InvalidOperationException>(() => enacted.PairTaxBudget(Bill, Tax));
        var paired = enacted.PairTaxBudget(Budget, Tax);
        Check(paired.Bills[Budget].PairedTax == new TaxReference(Tax, "a") && !paired.TaxReady(Tax, Budget));
        Throws<InvalidOperationException>(() => paired.PairTaxBudget(Budget, Tax));
        Legislature Grant(Legislature book) => book.Schedule(Budget).Vote(Budget, Opening.Deputies.Keys, RoutineVotes)
            .Assent(Budget, effective: date);
        var provision = Grant(paired);
        Check(provision.TaxReady(Tax, Budget) && !provision.Bills[Tax].Applies(Epoch));
        Check(!Grant(enacted).TaxReady(Tax, Budget) && !provision.TaxReady(Tax, Bill));
        var withheld = paired.Schedule(Budget).Vote(Budget, Opening.Deputies.Keys, BaseVotes);
        Check(!withheld.Advance(date).TaxReady(Tax, Budget));
        var later = withheld.Advance(Epoch.AddMonths(1)).OpenRegular()
            .Vote(Budget, Opening.Deputies.Keys, RoutineVotes).Assent(Budget, effective: date);
        Check(later.TaxReady(Tax, Budget));
        var alt = provision.Advance(Epoch.AddMonths(1)).File("unrelated", "b", Motion.Tax).OpenRegular()
            .Schedule("unrelated").Vote("unrelated", Opening.Deputies.Keys, RoutineVotes).Assent("unrelated");
        Check(!alt.TaxReady("unrelated", Budget) && alt.TaxReady(Tax, Budget));
    }

    private static void OctoberAgenda()
    {
        var approved = Case with { Tax = "a" };
        var refused = approved with { TaxApproved = false };
        var incomplete = approved with { TaxPaired = false };
        Check(At(9, 30, approved) == At(9, 30, Case with { Tax = "old" }));
        Check(At(10, 9, approved) == At(10, 9, refused) && At(10, 9, refused) == At(10, 9, incomplete));
        Check(At(10, 9, approved).TaxStage.Contains("预留 2 点") && At(10, 9, approved).AgendaLeft == 2);
        var signed = At(10, 10, approved);
        Check(signed.TaxStage.Contains("甲案 27 票赞成、19 票反对") && signed.TaxStage.Contains("等待配套"));
        Check(signed is { AgendaLeft: 2, Prestige: 95, Vote: "pending", Yes: 0, No: 0, TaxEligible: false });
        var no = At(10, 10, refused);
        Check(no.TaxStage.Contains("22 票赞成、24 票反对") && no.TaxStage.Contains("否决") && no.AgendaLeft == 2);
        var missing = At(10, 10, incomplete);
        Check(missing.TaxStage.Contains("送回补件") && missing.TaxStage.Contains("未表决"));
        Check(missing is { AgendaLeft: 4, Prestige: 95, TaxEligible: false, TaxEffective: false });
        Check(missing == At(10, 10, incomplete with { TaxApproved = false }));
        Check(!At(1, 1, approved with { Agenda = "" }, 1029).TaxEligible);
        Check(At(10, 10, Case with { Tax = "old" }).TaxStage.Contains("沿用旧法"));
        Check(At(10, 10, Case with { Tax = "" }).TaxStage.Contains("等待选择"));
    }

    private static void TaxEditions()
    {
        var labels = new HashSet<string>();
        var references = new HashSet<TaxReference>();
        foreach (string plan in new[] { "a", "b" })
        for (int revision = 0; revision < 16; revision++)
        {
            var item = Case with { Tax = plan, TaxRevision = revision, Managed = plan == "a" };
            string number = revision.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            string label = (plan == "a" ? "甲案" : "乙案") + (revision == 0 ? "" : "·修" + number);
            var reference = new TaxReference(Tax, revision == 0 ? plan : plan + "-" + number);
            var scheduled = At(10, 9, item);
            Check(scheduled.TaxStage.StartsWith(label) && scheduled.Ballots.All(b => b.Id != Tax));
            var voted = At(10, 10, item);
            var first = voted.Ballots.Single(b => b.Id == Tax);
            Check(labels.Add(first.Version) && first.Version == label && first.Outcome == "通过");
            Check(voted.TaxStage.Contains(label) && voted.PairedTax == null && !voted.TaxEligible);
            var filed = At(11, 1, item);
            Check(filed.PairedTax == reference && references.Add(filed.PairedTax));
            Check(!filed.TaxEligible && filed.Ballots.All(r => r.Id != Budget));
            var paired = At(12, 1, item);
            Check(paired.TaxEligible && !paired.TaxEffective && paired.PairedTax == reference);
            var year = At(1, 1, item, 1029);
            Check(year.TaxEffective && year.PairedTax == reference && year.TaxStage.Contains(label));
            string budget = (item.Managed ? "托管预算" : "御前预算") + " / " + label;
            Check(year.Ballots.Single(r => r.Id == Budget).Version == budget);
            var old = year.Ballots.Single(r => r.Id == Tax);
            Check(old.Version == first.Version && old.Day == first.Day && old.Seats.SequenceEqual(first.Seats));
            Check(year == At(1, 1, item, 1029));
        }
        Check(labels.Count == 32 && references.Count == 32);
    }

    private static void TaxRevisionBoundaries()
    {
        foreach (string version in new[] { "b", "b-04" })
        {
            var book = StartLaw().File(Tax, version, Motion.Tax).File(Budget, Draft, Motion.AnnualBudget)
                .OpenRegular().Schedule(Tax).Vote(Tax, Opening.Deputies.Keys, RoutineVotes).Assent(Tax)
                .PairTaxBudget(Budget, Tax).Schedule(Budget).Vote(Budget, Opening.Deputies.Keys, RoutineVotes)
                .Assent(Budget);
            Check(book.Bills[Tax].Record.Single().Division.Version == version);
            Check(book.Bills[Budget].PairedTax == new TaxReference(Tax, version));
            Check(book.TaxReady(Tax, Budget, version));
            Check(!book.TaxReady(Tax, Budget, version == "b" ? "b-04" : "b"));
            Check(!book.TaxReady(Tax, Budget, "a-04") && !book.TaxReady(Tax, Budget, "b-05"));
        }
        var changed = Case with { TaxRevision = 4, Agenda = "budget" };
        Check(At(9, 30, changed) == At(9, 30, changed with { TaxRevision = 0 }));
        Check(At(10, 1, changed with { Tax = "" }) == At(10, 1, Case with { Tax = "" }));
        Check(At(11, 1, changed).TaxEligible && At(11, 1, changed).PairedTax?.Version == "b-04");
        var denied = At(1, 1, changed with { TaxApproved = false }, 1029);
        Check(!denied.TaxEffective && denied.PairedTax == null);
        Check(denied.Ballots.Single(b => b.Id == Tax) is { Version: "乙案·修04", Outcome: "否决" });
        Check(denied.Ballots.Single(b => b.Id == Budget).Version == "御前预算");
        var missing = At(1, 1, changed with { TaxPaired = false }, 1029);
        Check(missing.TaxStage.Contains("乙案·修04") && !missing.TaxEffective && missing.PairedTax == null);
        Check(missing.Ballots.All(b => b.Id != Tax));
        var prior = At(1, 1, changed with { Tax = "old" }, 1029);
        Check(prior.PairedTax == null && prior.Ballots.All(b => b.Id != Tax));
        Throws<ArgumentOutOfRangeException>(() => At(10, 1, changed with { TaxRevision = -1 }));
        Throws<ArgumentOutOfRangeException>(() => At(10, 1, changed with { TaxRevision = 16 }));
    }

    private static void TaxOutcomeGrid()
    {
        foreach (var agenda in new[] { "budget", "extra", "relief" })
        foreach (var tax in new[] { "a", "b", "old" })
        foreach (var managed in new[] { false, true })
        foreach (var paired in new[] { false, true })
        foreach (var approved in new[] { false, true })
        {
            var item = Case with
            {
                Tax = tax, TaxPaired = paired, TaxApproved = approved, Agenda = agenda, Managed = managed,
                Assent = "return", ReviewTie = "yes", ReviewAssent = "sign"
            };
            bool qualifies = tax != "old" && paired && approved;
            var november = At(11, 1, item);
            Check(november.TaxEligible == (qualifies && agenda != "relief") && !november.TaxEffective);
            Check(november.AgendaLeft == (agenda == "relief" ? 2 : 1));
            var december = At(12, 1, item);
            Check(december.TaxEligible == qualifies && !december.TaxEffective);
            var yearEnd = At(12, 31, item);
            Check(!yearEnd.TaxEffective && yearEnd.Prestige == 90 && yearEnd.Yes == 23 && yearEnd.No == 23);
            Check(yearEnd.Vote == (agenda == "budget" ? "returned" : "signed"));
            var next = At(1, 1, item, 1029);
            Check(next.TaxEffective == qualifies && next.TaxEligible == qualifies);
            Check(next.TaxStage.Contains("可用于本年首次核定") == qualifies);
            Check(next.Vote == yearEnd.Vote);
            Check(At(1, 5, item, 1029) is { Vote: "signed", Funded: true, PromiseKept: true, Prestige: 90 });
        }
    }
}
