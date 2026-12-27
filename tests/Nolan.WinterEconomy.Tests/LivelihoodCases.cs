using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.WinterCalibration;

internal static partial class Program
{
    private static void NationalJobs()
    {
        var tables = Cities.Select(PopulationTable.Open).ToArray();
        Check(tables.Sum(x => x.Farm) == 1170024 && tables.Sum(x => x.Industrial) == 267278 &&
              tables.Sum(x => x.Services) == 380698);
        Check(tables.Sum(x => x.Employed) == 1818000 && tables.Sum(x => x.Seeking) == 121200);
        Check(tables.All(x => x.Industries.Length == 16 && x.Livelihoods.Length == 10));
        Check(tables.All(x => x.Employed == x.Livelihoods.Sum() && x.Employed + x.Seeking + x.Outside == x.Residents));
        Check(tables.Count(x => x.Industries.Any(i => i.MajorEnterprise > 0)) == 3);
        Check(tables.Count(x => x.Industries[(int)Industry.Mining - 1].Total > 0) == 2);
        Check(tables.Count(x => x.Industries[(int)Industry.ArcaneManufacture - 1].Total > 0) == 2);
        Check(tables.All(x => x.Industries.All(i => i.MajorEnterprise <= i.Total * .2m)));
    }

    private static void FarmCycle()
    {
        var land = new FarmTenure(60, 20, 20);
        var changed = land.Redistribute(2, 8);
        Check(land.Area == changed.Area && changed.Rent(2) == 56);
        Throws<ArgumentOutOfRangeException>(() => land.Redistribute(30, 0));
        var season = new CropYear(1080000);
        var cold = new CropYear(1080000, true);
        for (int m = 1; m <= 5; m++) season = season.CloseNext();
        Check(season.Booked == 216000 && season.Available == 0);
        var flooded = season.Affect("river", .10m);
        Check(flooded.Affect("river", .10m) == flooded);
        Throws<InvalidOperationException>(() => flooded.Marketable(1, 0, 0, 0, 0));
        for (int m = 6; m <= 10; m++) flooded = flooded.CloseNext();
        for (int m = 1; m <= 10; m++) cold = cold.CloseNext();
        Check(flooded.Booked == 972000 && flooded.Available == 972000 && !cold.Harvested);
        Check(flooded.Marketable(1000, 2000, 3000, 4000, 5000) == 957000);
        Check(cold.CloseNext().Harvested);
        var layer = FoodCover.Allocate(1020000, flooded.Available, 30000, 5000, 6000, 2000);
        Check(layer is { Shortage: 5000, BufferLeft: 0, Released: 30000 });
        Check(layer.Supplied + layer.Shortage == 1020000);
        Check(FoodCover.Allocate(200, 120, 100) is { Released: 80, BufferLeft: 20 });
    }

    private static void HousingAndQualifications()
    {
        var skills = new Qualifications(100, 5, 10);
        Check(skills.CanServe(true) == 15 && skills.CanServe(false) == 5 && skills.Graduate(5).CanServe(true) == 20);
        Throws<InvalidOperationException>(() => skills.Graduate(90));
        var (home, city) = EmploymentFlow.Commute(new(100, 40, 50, 0, 0), new(200, 90, 100, 0, 0), 5, 100, 20);
        Check(home.Residents == 100 && home.EmployedResidents == 55 && home.HouseholdIncome == 500);
        Check(city.Residents == 200 && city.JobsHere == 95 && city.PurchasesHere == 20);
        var move = Migration.Quarter(10000, 10000, 90, 90, 200, 3, 100, 105);
        Check(move is { Workers: 33, Relatives: 66 } && move.SourceAfter + move.DestinationAfter == 20000);
        Check(Migration.Quarter(10000, 10000, 90, 90, 200, 3, 105, 100).Movers == 0);
        Check(Migration.Quarter(10000, 10000, 90, 90, 200, 3, 105, 100, emergencyHousing: true).Movers == 198);
    }

    private static void BenefitsAndEvidence()
    {
        Check(ServiceAccess.Match(100, 110, 45, 100, 90, true).Served == 45);
        Check(ServiceAccess.Match(100, 110, 100, 100, 90, false).Served == 0);
        Check(ServiceAccess.CareCosts(80, 70, 30) == (70m, 10m, 0m));
        var first = ReliefDelivery.Allocate(1000, 950, 1000, 900, 900);
        var second = ReliefDelivery.Allocate(1000, 800, 1000, 1000, 1000);
        Check(first is { Missing: 100, ReportedRate: 94.74m, ActualRate: 90 });
        Check(second is { Missing: 200, ReportedRate: 100, ActualRate: 80 });
        var missing = new ReliefAccount(100, 20);
        var recovered = missing.Recover(12);
        Check(recovered is { PaidToHomes: 80, OutstandingLoss: 8, HeldByCity: 12 });
        Check(recovered.Reissue(12) is { PaidToHomes: 92, OutstandingLoss: 8, HeldByCity: 0 });
        Throws<ArgumentOutOfRangeException>(() => recovered.Reissue(13));
    }

    private static void PricesAndContracts()
    {
        var basket = Basket.Base with { Food = 120 };
        Check(basket.Index(new(9, 7, 5, 3, 0)) == 107.5m);
        Check(basket.Index(Basket.Weights(Livelihood.Employer)) == 104);
        Check(Prices.Next(100, 1, 200, 100, PricePace.FoodOrEnergy) == 108);
        Check(Prices.Next(100, 1, 200, 100, PricePace.Rent) == 102);
        Check(Prices.Next(100, 1, 200, 100, PricePace.Ordinary, true) == 100);
        Check(Prices.Wage(100, .10m, true, 2) == 103 && Prices.Wage(100, .10m, false, 2) == 100);
        Check(Prices.RealValueAdded(1200, 550, 120, 110) == 500);
        Check(Prices.Stability(.9m, .8m, .7m) == 83 && Prices.Stability(1, 1, 1, 5) == 100);
        Check(PriceControl.Apply(10, 8, 80, 100, true, 80) is { Posted: 8, Missing: 20, SubsidyCost: 80 });
        Throws<InvalidOperationException>(() => PriceControl.Apply(10, 8, 80, 100, false, 80));
    }

    private static void DelayedInvestment()
    {
        var initial = new Investment(0, 0, 0, 100);
        var first = initial.Review(.95m, 10, true, 130, 100, 15);
        var second = first.Review(.95m, 10, true, 130, 100, 15);
        Check(first.Pending == 0 && second is { Installed: 100, Pending: 15 });
        Check(second.Deliver(5) is { Installed: 105, Pending: 10 });
        Check(first.Review(.90m, 10, false, 150, 100, 15).Pending == 0);
        Check(first.Review(.90m, 10, true, 99, 100, 15).Pending == 0);
        var one = new Prosperity().Quarter(true, .04m, 100, 110, 100, .03m);
        var gilded = one.Quarter(true, .04m, 100, 110, 100, .03m);
        Check(!one.Gilded && gilded.Gilded && !gilded.Quarter(false, null, null, null, null, null).Gilded);
        Check(!gilded.Quarter(true, .01m, 100, 95, 100, -.01m).Quarter(true, .02m, 100, 95, 100, -.02m).Gilded);
    }

    private static void DeliveryAndCurrency()
    {
        Check(Delivery.Route(100, 60, 80, 1, 1.5m) is { Delivered: 100, Detour: 40, Freight: 120 });
        Check(Delivery.Route(100, 60, 10, 1, 1.5m).Outstanding == 30);
        Check(Delivery.Loss(.40m, .25m) == .30m);
        var (balance, allocated) = new ForeignAccount(10, 1000, 20).Buy(50, 12);
        Check(allocated == 22 && balance is { Private: 0, ClientCustody: 1000, Official: 8 });
        Check(ForeignAccount.Prioritize(80, 20, 50, 60) == (20m, 50m, 10m, 0m));
        Check(ForeignAccount.Rate(1, 200, 100) == 1.03m);
        var export = new ExportAccount(100).Dispatch(60, 120);
        Check(export.Settled == 0 && export.Collect(100).Receivable == 20);
        Throws<InvalidOperationException>(() => export.Dispatch(41, 82));
    }

    private static void InputPrices()
    {
        var baseline = ProducerBasket.Base;
        foreach (var price in Enum.GetValues<ProducerPrice>())
            Check(baseline[price] == 100);
        var next = baseline.Close(0, .50m, 0);
        Check(next.Fuel == 108 && next.Freight == 104 && next.Building == 100);
        Check(next.InputCost(Industry.Transport) > next.InputCost(Industry.Machinery));
        Check(next.InputCost(Industry.Construction) == next.Building);
        Check(next.Close(0, 0, 0).Building > 100 && next.Close(0, 0, 0).Fuel < next.Fuel);
    }

    private static void WorkshopCashFlow()
    {
        var paid = new FirmAccount(0).Accept("wood", OrderKind.Construction, 1000, 1000)
            .Deliver("wood", 1000, 400, 400);
        Check(paid is { Cash: 200, Surplus: 200, AddedValue: 600, Receivable: 0 });
        Check(paid.Deliver("wood", 1000, 400, 400).Collect("wood", 1000) == paid);
        var waiting = new FirmAccount(800).Accept("wood", OrderKind.Construction, 1000)
            .Deliver("wood", 1000, 400, 400).Accept("other", OrderKind.LongTerm, 400);
        Check(waiting is { Surplus: 200, Cash: 0, Receivable: 1000 });
        Throws<InvalidOperationException>(() => waiting.Deliver("other", 400, 100, 100));
        var funded = waiting.Collect("wood", 1000).Deliver("other", 400, 100, 100);
        Check(funded is { Cash: 800, Receivable: 400 });
        var origin = new FirmAccount(0).Accept("supply", OrderKind.Consumer, 300);
        var (first, second) = origin.Reassign("supply", "portion", new(0), 200);
        Check(first.Orders["supply"].Outstanding == 100 && second.Orders["portion"].Outstanding == 200);
        Check(first.CloseOrdinaryDemand("supply").Orders["supply"].Outstanding == 0);
        Throws<InvalidOperationException>(() => waiting.CloseOrdinaryDemand("other"));
        Check(FirmAccount.Distribute(300, 100, 180, 100) == (100m, 180m, 20m, 0m));
    }

    private static void ImportReceipts()
    {
        Throws<InvalidOperationException>(() => ImportContract.Sign(10, 9, 100000, .60m, 60000));
        Throws<InvalidOperationException>(() => ImportContract.Sign(10, 10, 100000, .60m, 40000));
        var contract = ImportContract.Sign(10, 15, 100000, .60m, 60000);
        Check(contract is { Inland: 0, AtPort: 0, Deposit: 60000, QuotaLeft: 5 });
        var half = contract.Land(5, 20000, .05m, 2);
        Check(half is { Remaining: 20000, Duty: 2500, LocalSpent: 80000, Inland: 0 });
        Throws<InvalidOperationException>(() => half.Carry(6));
        Check(half.Cancel().Cancel() is { QuotaLeft: 10, RefundDue: 30000 });
        Check(half.Land(5, 0, 1) == half);
        var complete = half.Land(10, 20000, .05m).Carry(10);
        Check(complete is { BalancePaid: 40000, Remaining: 0, Duty: 5000, LocalSpent: 100000 });
        var fixedRate = ImportContract.Sign(10, 15, 100000, .6m, 60000, false, 1.2m, true);
        var free = ImportContract.Sign(10, 15, 100000, .6m, 60000, false, 1.2m, false);
        Check(fixedRate.Land(10, 40000, .05m, 1.5m).LocalSpent == 120000);
        Check(free.Land(10, 40000, .05m, 1.5m).LocalSpent == 132000);
        for (int cents = 1; cents <= 50; cents++)
        for (int portion = 1; portion <= 10; portion++)
        {
            var micro = ImportContract.Sign(13, 13, cents / 100m, portion / 10m, 1);
            for (int step = 1; step <= 13; step++)
            {
                var next = micro.Land(step, 1, 0);
                Check(next.LocalSpent >= micro.LocalSpent && next.UnusedPrepayment <= micro.UnusedPrepayment);
                micro = next;
            }
            Check(micro.Remaining == 0 && micro.LocalSpent == cents / 100m && micro.UnusedPrepayment == 0);
        }
    }
}
