using System.Collections.Immutable;
using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

/// <summary>第 27 章对照。单独给入初始量、合同和冲击；不会改写已经开工的仓场。</summary>
public sealed record EconomyTrial(ImmutableArray<DistrictSeed> Cities, BudgetPlan Authorized, DebtBook Loans,
    PublicPurse Treasury, decimal OtherAnnualRevenue, decimal OutputPerPerson, decimal Harvest,
    decimal FoodUses, decimal GrainReserve, ImmutableArray<Shock> Shocks)
{
    public ImmutableHashSet<string> DelayFirstPayment { get; init; } = ImmutableHashSet<string>.Empty;
    public TaxAct? Reform { get; init; }
}

public sealed record DistrictPeriod(PopulationTable Population, ImmutableArray<decimal> Potential,
    PublicPurse Purse, Levy Levy, decimal RevenueYear, decimal FixedExpenses,
    decimal Nominal, decimal Real, decimal Days, decimal Earnings, decimal Consumption,
    decimal OrderRatio, Basket Prices, decimal CostOfLiving, decimal Stability, decimal WorkLoss,
    CreditReview Credit, Investment Investment)
{
    public CropYear Cultivation { get; init; } = new(1m);
    public ProducerBasket InputPrices { get; init; } = ProducerBasket.Base;
    public ImmutableArray<Levy> OldLevies { get; init; } = [];
    public RiskHistory WorkRisk { get; init; }
    public decimal ReferenceSales { get; init; }
    public decimal TaxableSales { get; init; }
    public decimal SalesRatioYtd { get; init; }
    public Receipts SourcesYtd { get; init; }
}

public sealed record EconomyPeriod(int Month, ImmutableArray<DistrictPeriod> Cities, PublicPurse Treasury,
    DebtBook Loans, CropYear Crop, decimal Reserve, decimal Shortage, decimal TaxThisMonth,
    decimal WelfareThisMonth, decimal Interest, decimal Refinanced, decimal TemporaryInterest,
    RiskHistory Risk, FinanceResponse? BankResponse)
{
    public decimal OperatingIncome { get; init; }
    public decimal OutlaysPaid { get; init; }
    public decimal ExtraInterestYtd { get; init; }
    public decimal TemporaryRemainder { get; init; }
    public decimal ContingencyDiverted { get; init; }
    public RiskHistory FoodRisk { get; init; }
    public RiskHistory NationalWorkRisk { get; init; }
    public int Population => Cities.Sum(x => x.Population.Residents);
    public decimal Real => Cities.Sum(x => x.Real);
    public decimal Nominal => Cities.Sum(x => x.Nominal);
    public decimal RealPerPerson => Real / Population;
    public decimal Stability => Cities.Sum(x => x.Stability * x.Population.Residents) / Population;
    public decimal PriceIndex => Cities.Sum(x => x.Consumption) == 0 ? 100 :
        Cities.Sum(x => x.CostOfLiving * x.Consumption) / Cities.Sum(x => x.Consumption);
}

/// <summary>
/// 月度精度的独立对照场。每次返回新快照，读回后只处理未结算月份。城市资料为试验全量，禁止直接用作玩家月报。
/// 固定必要支出在开局确定，日后同一城减收不会自动缩减原支出。消费需求只影响下月普通订单。
/// </summary>
public sealed class EconomicRun
{
    private readonly EconomyTrial _trial;
    private readonly FinanceParticipation _participation;
    private readonly FinanceSafeguards _limits = new(.25m, .5m);
    private readonly ImmutableArray<Shock> _shocks;

    public EconomicRun(EconomyTrial trial, FinanceMode mode)
    {
        _trial = trial;
        _participation = FinanceParticipation.Unopened.Select(mode);
        if (trial.Cities.IsDefaultOrEmpty || trial.Cities.Select(city => city.Name).Distinct().Count() != trial.Cities.Length ||
            trial.Treasury.Principal != trial.Loans.Principal || trial.Treasury.Budget != trial.Authorized.Total)
            throw new ArgumentException("Trial opening balance mismatch.");
        if (trial.Harvest <= 0 || trial.FoodUses <= 0 || trial.GrainReserve < 0 || trial.OutputPerPerson <= 0)
            throw new ArgumentOutOfRangeException(nameof(trial));
        foreach (var loan in trial.Loans.Series) loan.Validate();
        var shocks = new Dictionary<string, Shock>(StringComparer.Ordinal);
        foreach (var shock in trial.Shocks)
        {
            _ = shock.Exposure;
            ArgumentException.ThrowIfNullOrWhiteSpace(shock.Id);
            if (shock.FirstMonth < 1 || shock.Duration < 1 ||
                shock.District != null && !trial.Cities.Any(city => city.Name == shock.District) ||
                shocks.TryGetValue(shock.Id, out var previous) && shock != previous)
                throw new ArgumentException("Conflicting or unknown shock.");
            shocks[shock.Id] = shock;
        }
        _shocks = [.. shocks.Values.OrderBy(x => x.Id, StringComparer.Ordinal)];
    }

    public EconomyPeriod Open()
    {
        var tables = _trial.Cities.Select(PopulationTable.Open).ToArray();
        decimal output = Post(tables.Sum(x => x.Residents) * _trial.OutputPerPerson);
        var sectors = Split(output, 45, 30, 25);
        var districts = ImmutableArray.CreateBuilder<DistrictPeriod>(tables.Length);
        var primary = Split(sectors[0], tables.Select(t => (decimal)t.Farm).ToArray());
        var industrial = Split(sectors[1], tables.Select(t => (decimal)t.Industrial).ToArray());
        var services = Split(sectors[2], tables.Select(t => (decimal)t.Services).ToArray());
        for (int i = 0; i < tables.Length; i++)
        {
            var table = tables[i];
            var seed = table.District;
            var annual = seed.PriorRevenue;
            var due = TaxSchedule.Old.Assess(annual);
            var levy = new Levy(annual, due);
            var local = new PublicPurse(Post(annual * WinterCalibration.MaintenanceBuffer), annual - due,
                Post(annual * WinterCalibration.LocalOpeningDebt), Post(annual * WinterCalibration.LocalDebtLimit),
                Post(annual * WinterCalibration.LocalCredit));
            var counts = table.Industries.Select(x => (decimal)x.Total).ToArray();
            ImmutableArray<decimal> potential =
            [
                .. Split(primary[i], counts.AsSpan(0, 3)),
                .. Split(industrial[i], counts.AsSpan(3, 6)),
                .. Split(services[i], counts.AsSpan(9, 7))
            ];
            districts.Add(new(table, potential, local, levy, 0, annual - due, 0, 0, 0, 0, 0, 1,
                Basket.Base, 100, 100, 0, default, new(0, 0, 0, 1)));
        }
        return new(0, districts.MoveToImmutable(), _trial.Treasury, _trial.Loans, new(_trial.Harvest),
            _trial.GrainReserve, 0, 0, 0, 0, 0, 0, default, null);
    }

    public EconomyPeriod AdvanceThrough(EconomyPeriod state, int target)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(target, state.Month);
        while (state.Month < target) state = Next(state);
        return state;
    }

    public EconomyPeriod Next(EconomyPeriod old)
    {
        int elapsed = checked(old.Month + 1);
        int month = old.Month % 12 + 1;
        var shocks = _shocks.Where(s => s.Applies(elapsed)).ToArray();
        var crop = month == 1 ? new CropYear(_trial.Harvest) : old.Crop;
        // 降雨的直接产量损失只落在受灾辖区。全国按基期种植业权重汇总，供粮食覆盖校验。
        var cultivation = old.Cities.Select(c => month == 1 ? new CropYear(1m) : c.Cultivation).ToArray();
        foreach (var weather in shocks.Where(s => s.Cause == Hazard.Harvest && s.FirstMonth == elapsed))
        {
            if (crop.Harvested) continue;
            decimal baseline = 0, revised = 0;
            for (int i = 0; i < cultivation.Length; i++)
            {
                var prior = cultivation[i];
                var town = old.Cities[i];
                if (weather.District == null || weather.District == town.Population.District.Name)
                    cultivation[i] = prior.Affect(weather.Id, weather.Exposure);
                baseline += prior.Actual * town.Potential[0];
                revised += cultivation[i].Actual * town.Potential[0];
            }
            crop = crop.Affect(weather.Id, baseline == 0 ? 0 : 1 - revised / baseline);
        }
        crop = crop.CloseNext();
        var reserve = old.Reserve;
        var shortage = old.Shortage;
        if (month == 10)
        {
            var food = FoodCover.Allocate(_trial.FoodUses, crop.Available, reserve);
            reserve = Math.Min(_trial.GrainReserve, food.BufferLeft + crop.Available - food.Local);
            shortage = food.Shortage / _trial.FoodUses;
        }

        decimal transfers = 0, welfare = 0;
        var towns = ImmutableArray.CreateBuilder<DistrictPeriod>(old.Cities.Length);
        for (int i = 0; i < old.Cities.Length; i++)
        {
            var result = CloseTown(old.Cities[i], elapsed, month, shocks, cultivation[i],
                shortage, out var transfer, out var designated);
            transfers += transfer;
            welfare += designated;
            towns.Add(result);
        }
        var cities = towns.MoveToImmutable();

        // 先到款再付款。常规续作只交换债权，不作收入。额外周转息从上期实际余额计算。
        var (debt, coupon, renewals) = old.Loans.Close(elapsed);
        var temporary = old.Treasury.Principal - old.Loans.Principal;
        var exactInterest = temporary * .04m / 12 + old.TemporaryRemainder;
        var extraInterest = Post(exactInterest);
        decimal income = transfers + Period(_trial.OtherAnnualRevenue, month);
        decimal quarterlyCash = old.Treasury.Cash + income;
        decimal budget = month == 1 ? _trial.Authorized.Total : old.Treasury.Budget;
        var treasury = (old.Treasury with { Cash = quarterlyCash, Budget = budget }).PayArrears();
        // 常规合同利息已含在年支出内。临时利息在实际付款月追加，占用机动科目，
        // 到年末扣掉已占用额度，不能先付利息又把同一份机动经费再花一次。
        var scheduled = Period(_trial.Authorized.Total, month);
        var extraYtd = (month == 1 ? 0 : old.ExtraInterestYtd) + extraInterest;
        var contingency = _trial.Authorized.Lines[BudgetItem.Contingency].Original;
        if (extraYtd > contingency)
            throw new InvalidOperationException("Temporary interest needs supplementary budget authority.");
        var amount = Math.Min(scheduled + extraInterest, treasury.Budget);
        var paid = treasury.Due(amount);
        decimal repayment = Math.Min(temporary, paid.Cash);
        paid = paid with
        {
            Cash = paid.Cash - repayment, Principal = paid.Principal - repayment,
            Credit = Math.Min(_trial.Treasury.Credit, paid.Credit + repayment)
        };
        // 全国粮缺与全国工日各比各自的正常月。两城先后遭受工日损失不算任一城连续受损。
        // Risk 仅供汇报，月末复核一律从原渠道的历史继续，保留并发和恢复中的状态。
        decimal totalLoss = cities.Sum(c => c.WorkLoss * c.Population.Employed) / cities.Sum(c => c.Population.Employed);
        var foodRisk = old.FoodRisk.Review(new(shortage, shortage));
        var workRisk = old.NationalWorkRisk.Review(new(0, totalLoss));
        // 到货延误本身即可要求地方应对，不据此虚增工日损失或连续月数。
        var immediate = default(RiskHistory).Review(new(0, 0,
            Warning: paid.Payable > 0 || cities.Any(c => c.Purse.Payable > 0 || !c.OldLevies.IsEmpty),
            ActualDelay: shocks.Any(s => s.Cause == Hazard.Coal && s.Exposure > 0)));
        var risk = foodRisk.MoreSevere(workRisk).MoreSevere(immediate);
        foreach (var city in cities) risk = risk.MoreSevere(city.WorkRisk);
        FinanceResponse? bank = null;
        foreach (var item in shocks.Where(s => s.Cause == Hazard.Banks && s.Exposure > 0))
        {
            var severity = item.Exposure >= .15m ? FinanceSeverity.Major :
                item.Exposure >= .10m ? FinanceSeverity.Moderate : FinanceSeverity.Minor;
            var response = _participation.RespondTo(item.Origin, severity, nationalPolicy: true);
            if (bank == null || response > bank) bank = response;
        }
        return new(elapsed, cities, paid, debt, crop, reserve, shortage, transfers, welfare, coupon,
            renewals, extraInterest, risk, bank)
        {
            OperatingIncome = income,
            FoodRisk = foodRisk,
            NationalWorkRisk = workRisk,
            OutlaysPaid = amount + old.Treasury.Payable - paid.Payable,
            ExtraInterestYtd = extraYtd,
            TemporaryRemainder = paid.Principal == debt.Principal ? 0 : exactInterest - extraInterest,
            ContingencyDiverted = (month == 1 ? 0 : old.ContingencyDiverted)
                + scheduled + extraInterest - amount
        };
    }

    private DistrictPeriod CloseTown(DistrictPeriod old, int elapsed, int month, Shock[] shocks,
        CropYear priorCrop, decimal shortage, out decimal transferred, out decimal designated)
    {
        var nowCrop = priorCrop.CloseNext();
        var table = old.Population;
        var seed = table.District;
        var hits = shocks.Where(s => s.District == null || s.District == seed.Name).ToArray();
        decimal coal = Loss(Hazard.Coal) * FuelExposure(seed.Name);
        decimal orders = Loss(Hazard.Orders);
        decimal bank = Loss(Hazard.Banks, scripted: false);
        decimal scripted = Loss(Hazard.Banks, scripted: true);
        var financial = _limits.Combine(_participation, [new(0, -100 * bank, 100 * bank)],
            new(0, -100 * scripted, 100 * scripted));
        decimal credit = Math.Max(0, 1 + financial.OutputPercent / 100);
        decimal currencyLoss = Loss(Hazard.Inflation);

        decimal days = 0, real = 0, nominal = 0, normal = 0;
        decimal referenceSales = 0, taxableSales = 0;
        var oldPrices = old.Prices;
        // 上期成交量先形成普通订单；政府、长期合同和外贸订单不从居民需求复制。
        for (int j = 0; j < table.Industries.Length; j++)
        {
            var branch = table.Industries[j];
            if (branch.Total == 0) continue;
            bool shop = branch.Industry is Industry.Commerce or Industry.HouseholdServices or Industry.LightIndustry;
            bool factory = branch.Industry is >= Industry.Mining and <= Industry.ArcaneManufacture;
            bool fuel = factory || branch.Industry == Industry.Transport;
            decimal order = factory ? 1 - orders : 1;
            if (shop) order *= old.OrderRatio;
            decimal volume = Math.Min(order, Math.Min(fuel ? 1 - coal : 1, credit));
            // 农时产值也按累计额舍入后作差，否则多城跨月累计会丢失赫勒。
            var baseOutput = j == 0
                ? Post(old.Potential[j] * nowCrop.Booked) - Post(old.Potential[j] * priorCrop.Booked)
                : Period(old.Potential[j], month);
            var produced = Post(baseOutput * volume);
            var index = j < 3 ? oldPrices.Food : fuel ? oldPrices.Heating : oldPrices.Services;
            var inputPrice = old.InputPrices.InputCost(branch.Industry);
            // Potential 分配的是基期增加值。先还原一份中间投入，再分开折算当期产出与投入。
            var inputShare = j < 3 ? .25m : j < 9 ? .5m : .1m;
            var inputs = produced * inputShare;
            var nominalProduction = (produced + inputs) * index / 100;
            var nominalInputs = inputs * inputPrice / 100;
            // 对照假定 04–13、15 号行业按实际交货成交，采用调价前本期合同的含投入总价。
            if (branch.Industry is >= Industry.Mining and <= Industry.HouseholdServices or Industry.Professions)
            {
                referenceSales += baseOutput * (1 + inputShare);
                taxableSales += nominalProduction;
            }
            decimal workdays = 24m * branch.Total * volume;
            days += workdays;
            if (volume * 24 >= 22) normal += branch.Total;
            real += Post(Prices.RealValueAdded(nominalProduction, nominalInputs, index, inputPrice));
            nominal += Post(nominalProduction - nominalInputs);
        }

        var ratio = Math.Clamp(days / (24m * table.Employed), 0, 1);
        var income = Post(days);
        var prices = new Basket(
            NextPrice(oldPrices.Food, shortage, PricePace.FoodOrEnergy),
            NextPrice(oldPrices.Housing, 0, PricePace.Rent),
            NextPrice(oldPrices.Heating, coal, PricePace.FoodOrEnergy),
            NextPrice(oldPrices.Clothing, 1 - ratio, PricePace.Ordinary),
            NextPrice(oldPrices.Services, 1 - ratio, PricePace.Ordinary));
        decimal needs = 0;
        for (int j = 0; j < table.Livelihoods.Length; j++)
            needs += table.Livelihoods[j] * 24m * prices.Index(Basket.Weights((Livelihood)(j + 1))) / 100;
        var spending = Math.Min(income, Post(needs * (1 - shortage)));
        decimal satisfaction = Math.Clamp(spending / needs, 0, 1);
        decimal nextOrder = Math.Clamp(.75m + .25m * satisfaction, 0, 1);
        var performance = Prices.Stability(satisfaction, normal / table.Employed, 1);
        var capex = old.Investment;
        if (month % 3 == 0)
            capex = capex.Review(ratio * .80m, nominal - income, nextOrder >= .95m, Math.Max(0, nominal - income),
                100000, .1m);

        int year = WinterCalibration.Year + (elapsed - 1) / 12;
        var law = _trial.Reform?.InForce(year) ?? TaxSchedule.Old;
        var tax = month == 1 && elapsed > 1 ? new Levy(old.RevenueYear, law.Assess(old.RevenueYear)) : old.Levy;
        // 每月先看同城同月成交额相对基期的比例。逐项累计后入账，后来的价格不追改已结月份。
        var annual = Receipts.Assess(seed);
        var salesRatioYtd = (month == 1 ? 0 : old.SalesRatioYtd)
            + (referenceSales > 0 ? taxableSales / referenceSales : 0);
        var sources = new Receipts(Post(annual.Land * month / 12), Post(annual.Commerce * salesRatioYtd / 12),
            Post(annual.Property * month / 12), Post(annual.Other * month / 12));
        var receipts = sources.Recurring - (month == 1 ? 0 : old.RevenueYear);
        var local = old.Purse with { Cash = old.Purse.Cash + receipts,
            Budget = month == 1 ? old.FixedExpenses : old.Purse.Budget };
        local = local.PayArrears().Due(Period(old.FixedExpenses, month));
        int dueCount = (month + 1) / 3;
        if (elapsed == 2 && _trial.DelayFirstPayment.Contains(seed.Name)) dueCount = 0;
        decimal blocked = Loss(Hazard.Payments);
        var outstanding = old.OldLevies;
        if (month == 1 && elapsed > 1 && old.Levy.Outstanding > 0) outstanding = outstanding.Add(old.Levy);
        var remaining = ImmutableArray.CreateBuilder<Levy>(outstanding.Length);
        decimal received = 0, earmarked = 0;
        foreach (var levy in outstanding)
        {
            var prior = Collect(levy, levy.Outstanding);
            if (prior.Outstanding > 0) remaining.Add(prior);
        }
        var nextTax = Collect(tax, Math.Max(0, Post(tax.Due * dueCount / 4) - tax.Paid));
        transferred = received;
        designated = earmarked;
        decimal quarterDue = Post(local.Principal * .05m / 4 + tax.Due / 4);
        var rating = CreditReview.Assess(local.Cash + local.Credit, quarterDue, false, local.Payable > 0);
        return old with
        {
            Purse = local, Levy = nextTax, RevenueYear = sources.Recurring, SourcesYtd = sources,
            ReferenceSales = Post(referenceSales), TaxableSales = Post(taxableSales), SalesRatioYtd = salesRatioYtd,
            Nominal = nominal, Real = real, Days = days, Earnings = income, Consumption = spending,
            OrderRatio = nextOrder, Prices = prices, CostOfLiving = needs / (24m * table.Employed) * 100,
            Stability = performance, WorkLoss = 1 - ratio, Credit = old.Credit.Update(rating, month % 3 == 0),
            WorkRisk = old.WorkRisk.Review(new(1 - ratio, 0)),
            Investment = capex, Cultivation = nowCrop, OldLevies = remaining.ToImmutable(),
            InputPrices = old.InputPrices.Close(shortage, coal, 1 - ratio, financial.PricePercent / 100, currencyLoss)
        };

        Levy Collect(Levy levy, decimal requested)
        {
            var amount = Post(requested * (1 - blocked));
            var actual = amount - local.Quote(amount).Shortfall;
            if (!local.TryStartWithLevy(actual, out local)) throw new InvalidOperationException("Levy funding mismatch.");
            var updated = levy.Pay(actual);
            received += actual;
            earmarked += updated.Designated - levy.Designated;
            return updated;
        }

        decimal Loss(Hazard cause, bool? scripted = null)
        {
            decimal unaffected = 1;
            foreach (var hit in hits)
                if (hit.Cause == cause && (scripted == null || scripted == (hit.Origin != FinanceOrigin.Market)))
                    unaffected *= 1 - hit.Exposure;
            return 1 - unaffected;
        }

        decimal NextPrice(decimal initial, decimal missing, PricePace pace)
        {
            var pressure = financial.PricePercent / 100;
            // 首轮用基期价格作为可替代货源报价。阻断解除后逐月回归，不能把月涨幅反复叠为永久损失。
            var costChange = (100 * (1 + pressure) - initial) / initial;
            return decimal.Round(Prices.Next(initial, costChange, 1, 1 - missing, pace,
                uncoveredCurrencyLoss: currencyLoss), 6, MidpointRounding.ToEven);
        }

        static decimal FuelExposure(string district) => district switch
        {
            "提登明德" => 1, "维廷根" => .85m, "洛维恩" => .65m, "铎林" => .75m,
            "白榆" => .20m, _ => 0
        };
    }
}

internal static class LevyPayment
{
    // 法定上缴单列，不挤占地方普通支出的预算。
    internal static bool TryStartWithLevy(this PublicPurse account, decimal transfer, out PublicPurse paid)
    {
        bool result = (account with { Budget = transfer }).TryStart(transfer, out paid);
        paid = paid with { Budget = account.Budget };
        return result;
    }
}
