using System.Runtime.CompilerServices;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.WinterMarket;

public static class WinterTaxChecks
{
    public static void Run()
    {
        var b = TaxBook("b", true, true);
        var oct = b.October;
        var close = b.Closing;
        Check(b.Effective && b.Revision == 0);
        Check(oct is { Revenue: 38350000, Old: 7149500, A: 4499500, B: 6203900, Welfare: 5232000,
            Loss: 945600, Postal: 600000, Local: 345600, Gap: 0, PostLeft: 30000 });
        Check(close is { Revenue: 38380000, Old: 7191500, A: 4491500, B: 6196300,
            Loss: 995200, Postal: 600000, Local: 395200, Gap: 0 });
        Check(oct.Cities[4] is { Name: "白榆", Revenue: 990000, Old: 49500, A: 49500, B: 49500 });
        Check(close.Cities[4] is { Revenue: 1000000, Old: 100000, A: 50000, B: 50000 });
        Check(oct.Cities[1].BKeep - oct.Cities[1].OldKeep == -58800);
        Check(oct.Cities[2].BKeep - oct.Cities[2].OldKeep == 702000);
        Check(oct.Cities.Where(c => c.Local > 0).Select(c => c.Name)
            .SequenceEqual(["维廷根", "提登明德", "施瓦茨坦", "萨尔茨里特"]));
        Check(oct.Cities.Where(c => c.Local > 0).Select(c => c.Local).SequenceEqual([280000, 30000, 20000, 15600]));
        Check(close.Cities.Where(c => c.Local > 0).Select(c => c.Local).SequenceEqual([299000, 39000, 29000, 28200]));

        // 全国收支、地方承担和民生专款分开。专项未补足时，已有的普通预算结余不能自行改作冬赈。
        Check(oct is { Designated: 4286400, CentralRelief: 4886400, BudgetIncome: 7254400,
            BudgetExpense: 7202400, BudgetGap: 0 });
        var a = TaxBook("a", true, true);
        Check(a.October is { Loss: 2650000, Local: 400000, Gap: 1650000, BudgetGap: 1598000 });
        Check(a.Closing is { Gap: 1700000, Local: 400000 });
        Check(TaxBook("b", true, true, PostalOnly).October is { Gap: 345600, BudgetGap: 293600, Local: 0 });
        Check(TaxBook("b", true, true, IndexThresholds).October is { Gap: 22200, BudgetGap: 0 });

        // 每项条款均实际影响税额或应拨，物价联动可与分界修订叠加。
        Check(TaxBook("b", true, true, RaiseThreshold).October.Proposed == 6074100);
        Check(TaxBook("b", true, true, RaiseSecondRate).October.Proposed == 6283300);
        Check(TaxBook("b", true, true, IndexThresholds).October.Proposed == 6127300);
        var revised = TaxBook("b", true, true, RaiseThreshold | RaiseSecondRate | IndexThresholds | PostalOnly);
        Check(revised.Terms.Contains("112.2") && revised.Terms.Contains("17%"));
        Check(revised.October.Proposed == 6069300 && revised.Closing.Applied == 6064100);
        Check(!TaxBook("", true, true).Effective);
        Reject(() => TaxBook("unrecognized", true, true));
        Reject(() => TaxBook("a", false, false, -1));
        Reject(() => TaxBook("b", true, true, 16));

        // 三案 × 十六组条款 × 两项独立审批。次年制度不会修改本年的通知或实缴。
        var market = Evaluate(new(WinterCalibration.Day(12, 31), "full", "tools", true, "reroute",
            "share", true, "rail", "old", false));
        foreach (string plan in new[] { "old", "a", "b" })
        for (int revision = 0; revision < 16; revision++)
        foreach (bool paired in new[] { false, true })
        foreach (bool approved in new[] { false, true })
        {
            var book = TaxBook(plan, paired, approved, revision);
            bool applies = plan != "old" && paired && approved;
            Check(book.Effective == applies && book.Plan == plan && book.Paired == paired && book.Approved == approved);
            Check(book.Revision == (plan == "old" ? 0 : revision));
            Totals(book.October, applies);
            Totals(book.Closing, applies);
            var projected = book.Project(market);
            Check(projected.ForecastTax == book.October.Proposed && projected.NewTax == book.Closing.Applied);
            Check(projected.PaidTax == 6949500 && projected.Wages == market.Wages && projected.Food == market.Food);
            Check(projected.Cities.Select(x => x.Due).SequenceEqual(market.Cities.Select(x => x.Due)));
            Check(projected.Cities.Select(x => x.Proposed).SequenceEqual(book.October.Cities.Select(x => x.Proposed)));
            Check(projected.Cities.Select(x => x.Settled).SequenceEqual(book.Closing.Cities.Select(x => x.Applied)));
            if (plan == "old" || (revision & PostalOnly) != 0)
                Check(book.October.Local == 0 && book.Closing.Local == 0);
        }
        Check(market.ForecastTax == oct.Old && market.NewTax == close.Old && market.Cities[4].Settled == 100000);
        Reject(() => b.Project(market with { Cities = [] }));
        Reject(() => b.Project(market with { Cities = market.Cities.Reverse().ToArray() }));
    }

    private static void Totals(TaxReview review, bool applies)
    {
        var rows = review.Cities;
        Check(rows.Length == 20 && rows.Sum(c => c.Revenue) == review.Revenue);
        Check(rows.Sum(c => c.Old) == review.Old && rows.Sum(c => c.A) == review.A && rows.Sum(c => c.B) == review.B);
        Check(rows.Sum(c => c.Proposed) == review.Proposed && rows.Sum(c => c.Applied) == review.Applied);
        Check(rows.Sum(c => c.Local) == review.Local && rows.Sum(c => c.AfterRelief) + review.Local +
            review.Proposed == review.Revenue);
        Check(rows.All(c => c.Applied == (applies ? c.Proposed : c.Old) && c.AfterRelief >= 0));
        Check(review.PostLeft + review.Postal == 630000 && review.Postal <= 600000 && review.Local <= 400000);
        Check(review.Loss == review.Postal + review.Local + review.Gap);
        Check(review.Designated + review.Postal + review.Gap == review.CentralRelief);
        Check(review.BudgetIncome == review.Proposed + 630000 + 420500);
        Check(review.BudgetExpense == review.CentralRelief + review.PostLeft + 2286000);
    }

    private static void Reject(Action invalid)
    {
        try { invalid(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Invalid tax input accepted.");
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? conditionText = null)
    {
        if (!condition) throw new InvalidOperationException($"Tax review failed: {conditionText}");
    }
}
