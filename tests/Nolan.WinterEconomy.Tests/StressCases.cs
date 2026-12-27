using System.Text.Json;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using static Nolan.Content.Winter.Economy.NationalTrial;
using static Nolan.Core.Finance.FinanceMode;
using static Nolan.Core.Winter.Economy.WinterCalibration;

internal static partial class Program
{
    private static void SupplyAndHandoff()
    {
        WinterDelivery Project(WinterShipment trial, string route = "stagger", string coal = "import",
            bool built = true, Discovery discovery = default) =>
            WinterDelivery.Project(trial, Managed, coal, route, built, discovery, new(.25m, .5m));
        var purchase = Project(WinterFreight);
        Check(purchase is { Borrowed: 20000, Prepaid: 60000, FinalPayment: 40000, Duty: 5000, ExtraDays: 0 });
        var shortLoan = Project(WinterFreight with { AvailableCredit = 19999 });
        Check(shortLoan is { Borrowed: 0, Prepaid: 0, FuelReceived: 0, ExtraDays: 9, NeedsAction: true });
        Check(Project(WinterFreight, coal: "rail").ExtraDays == 3);
        Check(Project(WinterFreight, coal: "rail", discovery: new(FuelDaysSaved: 3)).ExtraDays == 0);
        Check(Project(WinterFreight with { RailCapacity = 90 }, coal: "rail").ExtraDays == 0);
        Check(Project(WinterFreight with { ImportUnits = 50 }).ExtraDays == 4);
        Check(Project(WinterFreight, route: "reroute").HandlingDays == 0);
        Check(Project(WinterFreight, built: false).HandlingDays == 3);
        Check(Project(WinterFreight with { TimetableService = 0 }).HandlingDays == 2);
        Check(Project(WinterFreight with { YardDemand = 111 }, route: "").HandlingDays == 1);
        Check(Project(WinterFreight with { LocalCapacity = 99 }, route: "").HandlingDays == 1);
        Check(Project(WinterFreight with { DetourService = 0 }, route: "").HandlingDays == 0);
        Check(Project(WinterFreight with { DetourService = 0 }, route: "reroute") is { HandlingDays: 2, Food: 9 });
        Throws<ArgumentException>(() => Project(WinterFreight with { LocalCapacity = -1 }));
        WinterDispatchChecks();
    }

    private static void BudgetHandoff()
    {
        BudgetRequest[] requests =
        [
            new(BudgetItem.Works, 60, 90), new(BudgetItem.Relief, 70, 100), new(BudgetItem.Interest, 10, 10)
        ];
        var full = FinanceParticipation.Unopened.Select(Manual);
        var guided = full.Select(Guided);
        var managed = guided.Select(Managed);
        var manual = BudgetDraft.Prepare(175, requests, full, manual: new Dictionary<BudgetItem, decimal>
        {
            [BudgetItem.Relief] = 85, [BudgetItem.Works] = 80
        });
        var delegated = BudgetDraft.Prepare(175, requests, managed);
        var directed = BudgetDraft.Prepare(175, requests, guided, BudgetItem.Works);
        Check(manual.Amounts.Lines[BudgetItem.Works].Original == 80);
        Check(delegated.Amounts.Lines[BudgetItem.Works].Original == 65);
        Check(directed.Amounts.Lines[BudgetItem.Works].Original == 90);
        Check(delegated.Enact(true, true)?.Total == 175 && delegated.Enact(true, false) == null);
        Check(BudgetDraft.Prepare(125, requests, managed).Enact(true, true) == null);
        Throws<InvalidOperationException>(() => BudgetDraft.Prepare(175, requests, managed, BudgetItem.Works));
        Throws<InvalidOperationException>(() => BudgetDraft.Prepare(175, requests, guided,
            manual: new Dictionary<BudgetItem, decimal> { [BudgetItem.Works] = 60 }));
    }

    private static void MidCrisisDowngrade()
    {
        var incident = new BankCase("crisis", FinanceOrigin.Market, FinanceSeverity.Major,
            new(10, 90, 0, 90), 25, 80, 15) { WagesDue = 10, BusinessDue = 5 };
        var manual = new BankDesk().Select(Manual).Register(incident);
        var locked = manual.Choose(incident.Id, RescuePriority.Payroll);
        var settled = locked.Select(Managed);
        Check(manual.Response(incident.Id) == FinanceResponse.Takeover);
        Check(settled.Response(incident.Id) == FinanceResponse.Background);
        Check(settled.Cases[incident.Id] is { Priority: RescuePriority.Payroll, Paid: true, Outstanding: 0 });
        Check(settled.Cases[incident.Id].Bank is { OfficialLoan: 15, Deposits: 65, Capital: 10 });
        Check(locked.Pay(incident.Id, 15).Select(Managed).Cases[incident.Id] == settled.Cases[incident.Id]);
        Throws<InvalidOperationException>(() => settled.Select(Manual));
        Throws<InvalidOperationException>(() => locked.Choose(incident.Id, RescuePriority.Depositors));
        foreach (var mode in Enum.GetValues<FinanceMode>())
        {
            var story = new BankDesk().Select(mode).Register(incident with { Origin = FinanceOrigin.RequiredStory });
            Check(story.Response(incident.Id) == FinanceResponse.Takeover);
            var solved = story.Choose(incident.Id, RescuePriority.Payroll);
            if (mode == Manual) solved = solved.Pay(incident.Id, 15);
            Check(solved.Cases[incident.Id].Paid);
        }
        var limited = new BankDesk().Select(Guided).Register(incident with { AuthorizedFacility = 2 });
        var payroll = limited.Choose(incident.Id, RescuePriority.Payroll);
        var homes = limited.Choose(incident.Id, RescuePriority.Depositors);
        Check(payroll.Cases[incident.Id] is { WagesPaid: 10, ResidentsPaid: 2, Outstanding: 13 });
        Check(homes.Cases[incident.Id] is { WagesPaid: 2, ResidentsPaid: 10, Outstanding: 13 });
        Check(payroll.Select(Managed).Cases[incident.Id].Bank.OfficialLoan == 2);
        Check(new BankDesk().Register(incident).Cases[incident.Id].Paid);
    }

    private static void SeparatedImpacts()
    {
        EconomyPeriod At(int month, params Shock[] shocks)
        {
            var run = new EconomicRun(Baseline(shocks), Managed);
            return run.AdvanceThrough(run.Open(), month);
        }
        var localCrop = At(10, new Shock("flood", Hazard.Harvest, 4, 1, .10m, "白榆"));
        var reference = At(10);
        Check(localCrop.Cities[4].Real < reference.Cities[4].Real);
        Check(localCrop.Cities[1].Real == reference.Cities[1].Real && localCrop.Shortage == 0);
        var mixed = At(9, new("run", Hazard.Banks, 9, 2, .30m),
            new("script", Hazard.Banks, 9, 2, .03m, Origin: FinanceOrigin.ScriptedFocus));
        Check(mixed.Cities.All(c => c.WorkLoss == .035m));
        var withheld = new Shock("delay", Hazard.Payments, 11, 2, 1m, "白榆");
        var december = At(12, withheld);
        var january = At(13, withheld);
        Check(december.Cities[4].Levy.Outstanding == 12250 && january.TaxThisMonth == 12250);
        Check(january.Cities[4].Levy.Paid == 0 && january.Cities[4].OldLevies.IsEmpty);
        var extended = At(13, withheld with { Duration = 3 });
        Check(extended.Cities[4].OldLevies.Single().Outstanding == 12250);
    }

    private static void PrecisionAtBoundaries()
    {
        var office = Nolan.Content.Winter.Economy.WorksTrial.Open();
        var bid = BridgeBid with { Work = 1 };
        var initial = office.Award(bid, true, true);
        var steps = initial;
        for (int i = 0; i < Academy.DayMinutes; i++)
            steps = steps.Work(bid.Id, 1, new(1, 1, 1));
        var once = initial.Work(bid.Id, Academy.DayMinutes, new(1, 1, 1));
        Check(once.Sections[bid.Id] == steps.Sections[bid.Id]);
        Check(steps.Sections[bid.Id].Phase == SitePhase.AwaitingInspection && steps.Funding == once.Funding);
        var debt = Baseline().Loans.Series[0] with { Principal = .02m, Holdings = [.01m, .01m, 0, 0, 0, 0] };
        var renew = debt.Rollover(12, 0, .01m, .05m, 12);
        for (int i = 0; i < debt.Holdings.Length; i++)
            Check(renew.New!.Holdings[i] + renew.Unpaid!.Holdings[i] == debt.Holdings[i]);
    }

    private static void PlayerDecades()
    {
        static DecadeLine[] Financial(DecadeView view) => [.. view.Years.Select(x => x with { News = "" })];
        var normal = WinterMarket.Decade("auto", "calm");
        Check(normal.Years.All(x => x is { Income: 8000000, Expense: 8000000, Cash: 900000, Debt: 2000000, Due: 0 }));
        foreach (string shock in new[] { "calm", "coal", "credit", "mixed" })
        {
            var managed = WinterMarket.Decade("auto", shock);
            var guided = WinterMarket.Decade("assisted", shock);
            var manual = WinterMarket.Decade("full", shock);
            Check(Financial(guided).SequenceEqual(Financial(manual)));
            var expected = shock switch
            {
                "calm" => (8000000m, 8000000m),
                "coal" => (7715855.47m, 7715855.47m),
                "credit" => (7997170.97m, 7882584.39m),
                "mixed" => (8869454.46m, 8818058.18m),
                _ => throw new ArgumentOutOfRangeException(nameof(shock))
            };
            Check((managed.Years[3].Income, manual.Years[3].Income) == expected);
            if (shock is "coal" or "calm") Check(Financial(managed).SequenceEqual(Financial(guided)));
            else Check(managed.Years[3].Income > guided.Years[3].Income && guided.Note != manual.Note);
            foreach (var view in new[] { managed, guided, manual })
            {
                Check(view.Note.Length is > 0 and <= 70 && view.Years.Length == 10);
                Check(view.Years[0] == normal.Years[0] && view.Years[1] == normal.Years[1]);
                decimal opening = 900000, debt = 2000000;
                for (int i = 0; i < 10; i++)
                {
                    var report = view.Years[i];
                    Check(report.Year == 1028 + i && report.News.Length is > 0 and <= 20);
                    Check(report.Income >= 0 && report.Expense >= 0 && report.Cash >= 0 && report.Debt >= 0 && report.Due >= 0);
                    Check(opening + report.Income - report.Expense + report.Debt - debt == report.Cash);
                    opening = report.Cash;
                    debt = report.Debt;
                }
                if (shock == "mixed")
                {
                    Check(view.Years[2] is { Cash: 0, Income: 6846000, Debt: 2254000, Due: 0 });
                    Check(view.Years[3].News.Contains("115.4") && view.Years[3].Debt < view.Years[2].Debt);
                }
                if (shock == "coal")
                    Check(view.Years[2].Income == normal.Years[2].Income && view.Years[3].Income < normal.Years[3].Income);
            }
            Console.WriteLine($"  {shock,-6} 托管 {managed.Years[2].News}，次年实收 {managed.Years[3].Income:0.00}，" +
                $"全面 {manual.Years[2].News}，次年实收 {manual.Years[3].Income:0.00}");
        }
        normal.Years[0] = normal.Years[1];
        Check(WinterMarket.Decade("auto", "calm").Years[0].Year == 1028);
        Throws<ArgumentOutOfRangeException>(() => WinterMarket.Decade("invalid", "calm"));
        Throws<ArgumentOutOfRangeException>(() => WinterMarket.Decade("auto", "bogus"));
    }

    private static void FiscalYearReceipts()
    {
        var example = Baseline();
        var blocked = new EconomicRun(example with
        {
            Treasury = example.Treasury with { Cash = 0, Credit = 0, Limit = example.Treasury.Principal }
        }, Managed);
        var first = blocked.Next(blocked.Open());
        Check(first.Treasury.Payable > 0 && first.OutlaysPaid == first.OperatingIncome);
        var next = blocked.Next(first);
        Check(next.Treasury.Payable == 0 && next.OutlaysPaid > first.OutlaysPaid);
        var billed = Settlement.Period(example.Authorized.Total, 1) + Settlement.Period(example.Authorized.Total, 2);
        Check(first.OutlaysPaid + next.OutlaysPaid == billed);
        var opening = Baseline(new Shock("coal", Hazard.Coal, 34, 3, .6m));
        var comparative = new EconomicRun(opening, Guided);
        var final = comparative.AdvanceThrough(comparative.Open(), 120);
        var line = WinterMarket.Decade("assisted", "coal").Years[^1];
        Check(final.Treasury.Cash == line.Cash && final.Treasury.Principal == line.Debt && final.Treasury.Payable == line.Due);
    }

    private static void MixedTenYears()
    {
        int runs = 0, months = 0;
        for (int seed = 1; seed <= 8; seed++)
        {
            var random = new Random(seed + 1028);
            int autumn = 12 * random.Next(0, 9) + 9;
            var trial = Baseline(
                new("rain", Hazard.Harvest, autumn - 4, 1, random.Next(5, 18) / 100m),
                new("fuel", Hazard.Coal, autumn, 2, random.Next(10, 50) / 100m, Alternative: random.Next(0, 5) / 10m),
                new("order", Hazard.Orders, autumn - 3, 2, random.Next(10, 60) / 100m, "铎林"),
                new("credit", Hazard.Banks, autumn, 1, random.Next(2, 15) / 100m));
            trial = trial with { GrainReserve = random.Next(0, 4) * 10000,
                Treasury = trial.Treasury with { Cash = 900000 + random.Next(-3, 4) * 50000 } };
            foreach (var mode in Enum.GetValues<FinanceMode>())
            {
                var run = new EconomicRun(trial, mode);
                var period = run.Open();
                for (int m = 0; m < 120; m++)
                {
                    period = run.Next(period);
                    Check(period.Reserve >= 0 && period.Population == 4040000 && period.Real > 0);
                    Check(period.Treasury.Cash >= 0 && period.Treasury.Principal <= period.Treasury.Limit);
                    Check(period.Cities.All(c => c.Days >= 0 && c.Levy.Outstanding >= 0 && c.Real > 0 &&
                        c.Purse.Cash >= 0 && c.Population.Outside >= 0 && c.Purse.Principal <= c.Purse.Limit));
                    months++;
                }
                Check(JsonSerializer.Serialize(period) == JsonSerializer.Serialize(run.AdvanceThrough(run.Open(), 120)));
                runs++;
            }
        }
        Console.WriteLine($"  {runs} mixed trials, {months} monthly closes plus accelerated replays");
    }
}
