using System.Collections.Immutable;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Macro;

internal static class Market
{
    // 工业燃料经海港分流，在洛维恩换装。白榆只把一部分货运交给这条线。
    private static decimal CoalShare(string name) => name switch
    {
        "提登明德" => 1, "维廷根" => .85m, "洛维恩" => .65m,
        "铎林" => .75m, "白榆" => .20m, _ => 0
    };

    private static decimal Quote(decimal prior, decimal replacement, decimal demand, decimal supply, PricePace pace) =>
        decimal.Round(Prices.Next(prior, replacement / prior - 1, demand, supply, pace), 6);

    private static decimal BoughtLastMonth(City city, State world)
    {
        // 只传来自终端的普通订单，外地份额从本地份额里扣。政府与出口合同另计。
        decimal market = city.Name switch
        {
            "铎林" or "维廷根" => .65m * city.GoodsOrder + .35m * world.At("洛维恩").GoodsOrder,
            _ => city.GoodsOrder
        };
        return market;
    }

    public static City Produce(City old, State world, Pulse pulse, FoodBalance? grain)
    {
        int month = (pulse.Time - 1) % 12 + 1;
        var table = old.Seed.Population;
        bool works = pulse.Expansion && old.Name is "铎林" or "维廷根";
        bool ore = pulse.Expansion && old.Name == "艾森格拉特";
        // 竣工和另行开客运是两条条件。试验只从本城已求职且合格的人中招工。
        int staff = table.Industries[(int)Industry.Transport - 1].Total;
        int hired = works ? Math.Min(staff / 5, table.Seeking) : 0;
        decimal pressure = staff == 0 ? 0 : (decimal)hired / staff;
        decimal fuel = pulse.CoalDelay * CoalShare(old.Name);
        decimal food = grain?.Share ?? 0;
        decimal onFarm = month == 10 ? 1 - (grain?.YieldLoss ?? 0) : old.FarmIndex;
        decimal heat = old.Name switch { "白榆" => 0, _ => fuel * .35m };
        var b = old.Prices;
        // 基期报价表示可替代来源的成本。只把实际依赖传进来，不再叠全国同一冲击。
        var prices = new Basket(
            Quote(b.Food, 100 + 6 * pressure + 8 * fuel, 1, 1 - food, PricePace.FoodOrEnergy),
            Quote(b.Housing, 100 + 18 * pressure, 1 + pressure * .2m, 1, PricePace.Rent),
            Quote(b.Heating, 100, 1, 1 - heat, PricePace.FoodOrEnergy),
            Quote(b.Clothing, 100 + 6 * fuel, old.GoodsOrder, 1 - .25m * fuel, PricePace.Ordinary),
            Quote(b.Services, 100 + 4 * pressure, old.ServiceOrder, 1, PricePace.Ordinary));
        var cpi = prices.Index(Basket.Weights(Livelihood.IndustrialWorker));
        var inputs = old.Inputs.Close(food, fuel, 0);
        var sales = BoughtLastMonth(old, world);
        var sectors = ImmutableArray.CreateBuilder<Sector>(16);
        decimal totalDays = 0, normal = 0, lost = 0, foreman = 100, casual = 24;
        decimal taxable = 0, reference = 0, real = 0, nominal = 0;
        for (int j = 0; j < 16; j++)
        {
            var part = table.Industries[j];
            int jobs = part.Total;
            var type = part.Industry;
            if (jobs == 0)
            {
                sectors.Add(new(type, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1));
                continue;
            }
            bool mill = type is >= Industry.Mining and <= Industry.ArcaneManufacture;
            bool machine = type is Industry.Machinery or Industry.LightIndustry;
            bool haul = type == Industry.Transport;
            bool shop = type is Industry.HouseholdServices or Industry.Commerce;
            decimal shift = haul ? pressure : 0;
            decimal speed = works && machine ? 1.25m : 1m;
            decimal scale = works && machine ? 1.15m : ore && type == Industry.Mining ? 1.12m : 1 + shift;
            decimal potential = old.Seed.Potential[j];
            decimal standard = Period(potential, month);
            if (type == Industry.Machinery && world.Tender is { } tender)
                scale += tender.Delta(old.Name, pulse.Time, standard, b.Clothing);
            // 招标与规格认证后才取得试销订单，限两城，六期到期。仍受原料、产能、周转约束。
            decimal trial = machine && old.Name is "铎林" or "维廷根" ? .10m * pulse.NewBuyer : 0;
            decimal desire = scale * (mill ? 1 - pulse.SalesLost : 1) + trial;
            desire *= type switch
            {
                Industry.LightIndustry => sales,
                Industry.Milling when old.Name == "科恩费尔德" =>
                    .7m * old.FoodOrder + .3m * world.At("白榆").FoodOrder,
                Industry.Milling => old.FoodOrder,
                Industry.Commerce => old.NextOrder,
                Industry.HouseholdServices => old.ServiceOrder,
                _ => 1
            };
            // 正向信用也须有买家，这里只有扩张期的机具厂有可承接的第二批意向单。
            bool extra = works && machine && pulse.CreditShock > 0;
            if (extra) desire += pulse.CreditShock;
            decimal capacity = (1 + shift) * speed * (ore && type == Industry.Mining ? 1.12m : 1);
            decimal financing = (mill || shop || haul) ? (scale + trial) * (1 + pulse.CreditShock) : scale;
            decimal material = (haul || mill && old.Name != "白榆") ? capacity * (1 - fuel) : capacity;
            decimal delivered = Math.Min(desire, Math.Min(capacity, Math.Min(material, financing)));
            decimal load = delivered / capacity;
            if (haul) jobs += hired;
            decimal days = 24 * jobs * load;
            totalDays += days;
            // 有合格产出的节工另记。只累计本来需要、却没做成的工作。
            decimal wanted = Math.Min(scale + trial, capacity);
            lost += 24 * jobs * Math.Max(0, wanted - delivered) / capacity;
            if (type == Industry.Machinery) casual = 24 * load;

            // 春耕、生长记在制。收获期冲回估计，不能再把出售加进产出。
            decimal booked = type == Industry.Crops ? CropBooking(potential, month, grain?.YieldLoss ?? 0) : standard;
            decimal baseAdded = Post(booked * delivered);
            decimal middle = j < 3 ? .25m : j < 9 ? .5m : .1m;
            decimal input = inputs.InputCost(type);
            decimal tag = j < 3 ? b.Food : haul ? old.Inputs.Freight : mill ? b.Clothing : b.Services;
            // 基期先确定同一笔中间投入。若分别给“产出”和“投入”取半赫勒，平价年也会丢掉尾差。
            decimal baseInputs = Post(baseAdded * middle);
            decimal receipts = (baseAdded + baseInputs) * tag / 100;
            decimal used = baseInputs * input / 100;
            decimal produced = Post(Prices.RealValueAdded(receipts, used, tag, input));
            decimal current = Post(receipts) - Post(used);
            real += produced;
            nominal += current;
            bool taxed = type is >= Industry.Mining and <= Industry.HouseholdServices or Industry.Professions;
            decimal comparable = taxed ? standard + Post(standard * middle) : 0;
            if (taxed) { taxable += receipts; reference += comparable; }
            // 基期六成分配给劳动与家庭经营，其余留给折旧、资本和其他收入。
            // 两类合约分别核算。农业在两次收获之间按售粮期平摊可支取收入。
            decimal labor = Post(standard * .60m * (1 + shift));
            decimal temporary = Post(labor * (mill || haul ? .40m : .25m));
            decimal fixedPay = labor - temporary;
            decimal adjusted = type == Industry.Crops ? onFarm : load;
            decimal trained = works && machine ? 1.03m : 1;
            decimal rate = works && machine ? 1.01m : 1;
            decimal piecePay = Post(temporary * adjusted * rate);
            decimal wage = piecePay + Post(fixedPay * trained * (type == Industry.Crops ? adjusted : 1));
            if (type == Industry.Machinery) foreman = 100 * trained;
            sectors.Add(new(type, jobs, desire, delivered, days, produced, current, wage, Post(used),
                Post(receipts), capacity, piecePay, temporary, fixedPay, comparable, load));
            normal += PayrollBand.NormalCount(sectors[j]);
        }

        decimal ratios = (month == 1 ? 0 : old.CommerceYtd) + (reference == 0 ? 1 : taxable / reference);
        var services = ServiceAccess.Match(100, 100, 96, works && fuel < .25m ? 95 : 80, 100, true);
        return old with
        {
            Real = real, Nominal = nominal, CommerceYtd = ratios, Prices = prices, Inputs = inputs,
            FuelLoss = fuel, FoodLoss = food, TempDays = casual, Cost = cpi, Hired = hired,
            WageIndex = works ? 101 : 100, SkilledIndex = foreman, FarmIndex = onFarm,
            OpenedPlaces = services.Served - 80, WorkingDays = totalDays,
            LocalLoss = lost / (24 * (table.Employed + hired)), Normal = normal / (table.Employed + hired),
            Sectors = sectors.MoveToImmutable()
        };
    }

    private static decimal CropBooking(decimal annual, int month, decimal loss)
    {
        decimal Total(int m) => Post(annual * (m switch
        {
            < 3 => 0m, <= 5 => (m - 2) * .2m / 3, <= 8 => .2m + (m - 5) * .1m,
            9 => .75m, _ => 1 - loss
        }));
        return month > 10 ? 0 : Total(month) - Total(month - 1);
    }
}
