using System.Runtime.CompilerServices;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.WinterCalibration;
using static Nolan.Core.Winter.Economy.WinterMarket;

public static class WinterLinkChecks
{
    public static void Run()
    {
        Pay();
        Annual();
        Population();
        Routes();
        Firms();
        Banks();
        WinterMinuteChecks.Run();
        WinterCycleChecks.Run();
        WinterTurnoverChecks.Run();
        WinterTransitionChecks.Run();
        var cards = AdditionalComparisons();
        Check(cards.Length == 10 && cards.SequenceEqual(AdditionalComparisons()));
        Check(cards.All(c => c.Split('\n') is [{ Length: > 0 and <= 20 }, { Length: >= 35 and <= 150 }]));
        Check(cards.Concat(Comparisons()).Select(c => c.Split('\n')[0]).Distinct().Count() == cards.Length + Comparisons().Length);
        Check(cards[0].Contains("可领23洛朗") && cards[2].Contains("185102人") && cards[4].Contains("积压40批"));
        Check(cards[^1].Contains("20416.67增至24500洛朗") && cards[^1].Contains("仍是49000洛朗"));
    }

    private static void Pay()
    {
        var log = new Timesheet(24, 22, 2, Made: 110, Rejected: 5);
        Check(log.Pay(PayBasis.Monthly, 24, .5m) == 23);
        Check(log.Pay(PayBasis.Monthly, 24) == 22 && log.Pay(PayBasis.Monthly, 24, 1) == 24);
        Check(log.Pay(PayBasis.Shift, 1) == WorkRoll.Assign(1, 22, 0, 1, 1).Wages);
        Check(log.Pay(PayBasis.Piece, .20m) == 21 && (log with { Rejected = 0 }).Pay(PayBasis.Piece, .20m) == 22);
        Check(new Timesheet(24, 0, 24).Pay(PayBasis.Monthly, 24, .25m) == 6);
        Check(new Timesheet(24, 0, 24).Pay(PayBasis.Shift, 1) == 0);
        Check(new Timesheet(24, 0, 24).Classify(11) == Workload.LongUnderemployment);
        var leave = new Timesheet(24, 0, 0, 24);
        Check(leave.Pay(PayBasis.Monthly, 24) == 24 && leave.Classify(0) == Workload.Normal);
        Check(new Timesheet(2, 1, 1).Pay(PayBasis.Monthly, .05m) == .02m);
        Check(new Timesheet(2, 1, 1).Pay(PayBasis.Monthly, .07m) == .04m);
        Reject<ArgumentException>(() => log.Pay(PayBasis.Shift, 1, .5m));
        Reject<ArgumentException>(() => log.Pay(PayBasis.Monthly, 24, 1.01m));
        Reject<ArgumentException>(() => (log with { Stopped = 3 }).Pay(PayBasis.Shift, 1));
        Reject<ArgumentException>(() => (log with { Rejected = 111 }).Pay(PayBasis.Piece, 1));
        Reject<ArgumentException>(() => (leave with { Made = 1 }).Pay(PayBasis.Piece, 1));
    }

    private static void Annual()
    {
        var item = new Earning("wage", 11, Livelihood.IndustrialWorker, 22);
        var first = new IncomeYear(Livelihood.Smallholder).Record(item).Record(item)
            .Record(new("farm", 10, Livelihood.Smallholder, 60)).Close(12);
        Check(first.InMonth(11) == 22 && first.Receipts.Count == 2);
        Check(first.Primary == Livelihood.Smallholder && ReferenceEquals(first, first.Close(12)));
        Check(ReferenceEquals(first, first.Record(item)));
        Reject<InvalidOperationException>(() => first.Record(item with { Amount = 23 }));
        Reject<ArgumentException>(() => first.Record(item with { Id = "late" }));
        Reject<InvalidOperationException>(() => first.Close(36));
        var second = first.Record(new("farm2", 22, Livelihood.Smallholder, 15))
            .Record(new("wage2", 23, Livelihood.IndustrialWorker, 12))
            .Record(new("wage3", 24, Livelihood.IndustrialWorker, 10))
            .Record(new("future", 25, Livelihood.Smallholder, 100)).Close(24);
        Check(second.Primary == Livelihood.IndustrialWorker && second.InMonth(11) == 22);
        Check(first.InMonth(24) == 0 && second.InMonth(24) == 10 && second.InMonth(23) == 12);
        Check(second.Close(36).Primary == Livelihood.Smallholder);
        Check(first.Close(24).Primary == first.Primary);
        var shop = new IncomeYear(Livelihood.Artisan).Record(new("self", 1, Livelihood.Artisan, 30))
            .Record(new("staff", 12, Livelihood.Employer, 30));
        Check(shop.Close(12).Primary == Livelihood.Artisan);
        Check(shop.Record(new("more", 12, Livelihood.Employer, .01m)).Close(12).Primary == Livelihood.Employer);
    }

    private static void Population()
    {
        var home = new ResidentBook(new(2000, 7000, 1000), new(5001, 3001, 1998));
        var elm = new ResidentBook(new(45000, 120000, 20000), new(106745, 77700, 555));
        var flow = Migration.Quarter(10000, 185000, 50, 50, 150, 3, 64, 70);
        Check(flow is { Workers: 33, Relatives: 66 });
        AgeCounts ages = new(40, 50, 9);
        var (from, to) = home.MoveTo(elm, flow, ages);
        Check(from.Ages.Total == 9901 && to.Ages.Total == 185099);
        Check(from.Origins == new CityOrigin(4952, 2971, 1978) && to.Origins == new CityOrigin(106794, 77730, 575));
        Check((from.Origins.Total + to.Origins.Total) == home.Ages.Total + elm.Ages.Total);
        var known = home.MoveTo(elm, flow, ages, new(99, 0, 0));
        Check(known.Destination.Origins == new CityOrigin(106844, 77700, 555) && known.Destination.Ages == to.Ages);
        Reject<ArgumentException>(() => home.MoveTo(elm, flow, ages, new(100, 0, 0)));
        Reject<ArgumentException>(() => home.MoveTo(elm, flow, new(70, 29, 0)));
        Reject<ArgumentException>(() => from.MoveTo(to, flow, ages));

        var census = new PopulationEntry("event", 5, new(0, 0, 2), 4, 3, OriginChange: new(2, 1, 0));
        var after = to.Apply(census);
        Check(after.Ages == new AgeCounts(45041, 120051, 20010) && after.Origins.Total == 185102);
        Check(ReferenceEquals(after, after.Apply(census)));
        Reject<InvalidOperationException>(() => after.Apply(census with { Births = 6 }));
        Reject<ArgumentException>(() => to.Apply(census with { OriginChange = new(3, 1, 0) }));
        Reject<ArgumentException>(() => to.Apply(new("reassign", OriginChange: new(1, -1, 0))));
        Reject<ArgumentException>(() => to.Apply(new("age", 45041, CameOfAge: 45041, OriginChange: new(45041, 0, 0))));
        var guest = new PopulationEntry("guest", Arrivals: new(1, 2, 0), OriginChange: new(0, 3, 0), From: "阿斯特蕾");
        Reject<ArgumentException>(() => after.Apply(guest));
        Reject<ArgumentException>(() => after.Apply(guest with { Registered = true, From = null }));
        var arrived = after.Apply(guest with { Registered = true });
        Check(arrived.Ages.Total == 185105 && arrived.Origins.Elf == after.Origins.Elf + 3);
        Check(arrived.Events["guest"].Registered && arrived.Events["guest"].From == "阿斯特蕾");
    }

    private static void Routes()
    {
        var ordinary = Corridors(new());
        Check(ordinary.GrainRoad.Delivered == 100 && ordinary.GrainRiver.Delivered == 100);
        Check(ordinary.Food is { Domestic: 100, Mutual: 0, Shortage: 0 });
        var blocked = Corridors(new(GrainRiverBlocked: true));
        Check(blocked.GrainWaiting == 100 && blocked.Food is { Supplied: 20, Shortage: 80 });
        var road = Corridors(new(FarmRoad: 93));
        Check(road.GrainRiver.Delivered == 93 && road.GrainWaiting == 0 && road.Food.Mutual == 7);
        Check(Corridors(new(FarmRoad: 0, ReliefGrain: 0)).Food.Shortage == 100);
        var freeze = Corridors(new(UpperFrozen: true));
        Check(freeze.TimberRail.Delivered == 40 && freeze.TimberRiver.Delivered == 0 && freeze.TimberMissing == 60);
        Check(freeze.GrainRiver == ordinary.GrainRiver && freeze.Food == ordinary.Food);
        Check(Corridors(new(MillRail: 10)).TimberMissing == 30);

        Check(Corridors(new(ConfirmedCredit: 19999.99m)) is { Coal: null, Borrowed: 0, FuelReceived: 0 });
        Check(Corridors(new(CoalAtPort: 0)) is { Coal: { Deposit: 60000, Duty: 0, BalancePaid: 0 }, Borrowed: 20000 });
        Check(Corridors(new(CoalAtPort: 50)) is { Wit: 25, Capital: 25, Dolin: 0,
            Coal: { AtPort: 50, Inland: 50, Duty: 2500, BalancePaid: 20000 } });
        var stranded = Corridors(new(CapitalRail: 0));
        Check(stranded is { Wit: 25, Capital: 35, Dolin: 0, WaitingAtCapital: 40, Coal.Duty: 5000 });
        Check(ordinary.Coal == stranded.Coal && ordinary.Dolin == 40 && ordinary.WaitingAtCapital == 0);
        for (int quantity = 0; quantity <= 100; quantity++)
        {
            var shipment = Corridors(new(CoalAtPort: quantity, CapitalRail: 8));
            Check(shipment.FuelReceived + shipment.WaitingAtCapital == quantity);
            Check(shipment.Dolin <= 8 && shipment.Coal!.Duty == quantity * 50);
        }
        Reject<ArgumentException>(() => Corridors(new(CoalAtPort: 101)));
        Reject<ArgumentException>(() => Corridors(new(FarmRoad: -1)));

        foreach (var phase in Enum.GetValues<OreLinePhase>())
        {
            var test = Corridors(new(OreLine: phase));
            if (phase != OreLinePhase.Open)
                Check(test.Ore == new Delivery(0, 40, 120, 60));
            else
            {
                Check(test.Ore == new Delivery(80, 20, 140, 0));
                Check(test.OreWorks.Sections.Values.All(s => s.Phase == SitePhase.Accepted));
                Check(test.OreWorks.Funding.Central.Cash == 13000 && test.OreWorks.Funding.Local.Cash == 5000);
            }
            if (phase == OreLinePhase.AwaitingInspection)
                Check(test.OreWorks.Sections["ore-track"].Phase == SitePhase.AwaitingInspection);
        }
    }

    private static void Firms()
    {
        var start = new EconomicRun(OpeningTrial(), FinanceMode.Managed).Open();
        var all = start.Cities.SelectMany(city => Enum.GetValues<Industry>().Select(s => BranchSlice.From(city, s))).ToArray();
        Check(all.Length == 320 && all.Sum(x => x.Employment.Total) == 1818000);
        Check(all.Sum(x => x.Total) == 404000000);
        Check(all.Where(x => x.Major > 0).Select(x => x.Enterprise).SequenceEqual(["铎林枪械厂", "瓦尔道武器厂", "提登明德船厂"]));
        foreach (var part in all)
        {
            decimal sector = start.Cities.Single(c => c.Population.District.Name == part.City).Potential[(int)part.Sector - 1];
            Check(part.Ordinary + part.Major == sector);
            Check(part.Major <= sector * .20m && part.Employment.MajorEnterprise <= part.Employment.Total * .20m);
            Check((part.Enterprise != null) == (part.Major > 0));
            Check(part.Ordinary >= 0 && Settlement.Post(part.Major) == part.Major);
        }
    }

    private static void Banks()
    {
        Check(ExposureTrial.Opening.All(b => b.Ledger.Ready));
        var works = ExposureTrial.Apply(industryLoss: 1100);
        Check(works.Select(b => b.Ledger.Capital).SequenceEqual([300m, 800m, 900m, 300m]));
        Check(works[0].Ledger.Solvent && !works[0].Ledger.Ready && works[1].Ledger.Ready && works[2].Ledger.Ready);
        Reject<InvalidOperationException>(() => works[0].Ledger.Lend(1, true));
        Check(works[1].Ledger.Lend(1, true).Loans == works[1].Ledger.Loans + 1);
        var shops = ExposureTrial.Apply(tradeLoss: 1200);
        Check(shops.Select(b => b.Ledger.Impairment).SequenceEqual([200m, 700m, 100m, 200m]));
        var debt = ExposureTrial.Apply(authorizedBondWriteDown: 1100);
        Check(debt.Select(b => b.Ledger.Bonds).SequenceEqual([900m, 900m, 7200m, 900m]));
        Check(debt.All(b => b.Ledger.Impairment == 0));
        var mixed = ExposureTrial.Apply(1100.01m, 1200.02m, 1100.03m);
        Check(ExposureTrial.Opening.Sum(b => b.Ledger.Capital) - mixed.Sum(b => b.Ledger.Capital) == 3400.06m);
        Check(ExposureTrial.Opening.Select(b => b.Ledger.Deposits).SequenceEqual(mixed.Select(b => b.Ledger.Deposits)));
        Check(ExposureTrial.Apply().SequenceEqual(ExposureTrial.Opening));
        Check(ExposureTrial.Apply(11000, 12000, 11000).All(b => !b.Ledger.Solvent && b.Ledger.RiskAssets == 0));
        Reject<ArgumentOutOfRangeException>(() => ExposureTrial.Apply(11000.01m));
        Reject<ArgumentOutOfRangeException>(() => ExposureTrial.Apply(tradeLoss: 12000.01m));
        Reject<ArgumentOutOfRangeException>(() => ExposureTrial.Apply(authorizedBondWriteDown: 11000.01m));
    }

    private static void Reject<T>(Action perform, [CallerArgumentExpression(nameof(perform))] string? expression = null)
        where T : Exception
    {
        try { perform(); }
        catch (T) { return; }
        throw new InvalidOperationException($"未拒绝错误输入 {expression}");
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition) throw new InvalidOperationException($"生计、运输与持仓核对失败 {expression}");
    }
}
