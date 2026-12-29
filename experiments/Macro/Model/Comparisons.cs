using System.Collections.Immutable;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Macro;

public sealed record Band(string Name, decimal Edge, decimal Before, decimal After, decimal TwoYearGain,
    decimal CurrentCashPenalty, decimal PriorKeep, decimal CurrentKeep)
{
    public decimal Change => CurrentKeep - PriorKeep;
}

public static class TaxTest
{
    // 压在界线上的两个年度，第一年推迟 1 万，第二年全数收回。用万洛朗展示。
    public static Band Test(string name, TaxSchedule law, decimal boundary)
    {
        decimal Tax(decimal x) => law.Assess(x * 10000m) / 10000m;
        decimal below = Tax(boundary - 1), above = Tax(boundary);
        return new(name, boundary, below, above, above * 2 - below - Tax(boundary + 1),
            1m, boundary - 1 - below, boundary - above);
    }

    public static Band[] Bands() =>
        [.. new[] {100m,250m,500m}.SelectMany(x => new[] {Test("旧法", TaxSchedule.Old, x),
            Test("甲案", TaxSchedule.A, x), Test("乙案", TaxSchedule.B, x)})];

    // 当年同一张核定通知，缓征的地税不被永久抹去。此处假定年内尚未补交。
    public static ElmLevy Elm(bool defer, bool advance)
    {
        if (advance && !defer) throw new ArgumentException("Nothing to bridge.");
        var seed = WinterCalibration.Cities.Single(c => c.Name == "白榆");
        var land = Receipts.Assess(seed).Land;
        var due = TaxSchedule.Old.Assess(seed.PriorRevenue);
        var delay = defer ? Post(land / 10) : 0;
        decimal bridge = advance ? delay : 0;
        decimal collected = Receipts.Assess(seed, deferred: delay).Recurring;
        return new(land, due, delay, bridge, collected, collected + bridge - due,
            delay, bridge, TaxSchedule.Old.Assess(collected));
    }
}

public sealed record ElmLevy(decimal AssessedLand, decimal FixedDue, decimal HeldBack, decimal Advance,
    decimal Revenue, decimal After, decimal FarmerOwes, decimal CityOwes, decimal NextDue);

public sealed record Interruption(string Kind, int Workers, int SectorJobs, int Days, decimal Buffer,
    decimal Alternative, decimal LostDays, decimal LostPay, decimal Aid, decimal RemainingFund,
    decimal AtRisk, decimal Covered, decimal Diverted, decimal Delayed, decimal CaughtUp,
    decimal Remaining, decimal DownstreamDays)
{
    public decimal Share => (decimal)Workers / SectorJobs;
}

public static class ActionTest
{
    // 相同的 24 天，现有合同量折成下游正常需求日。库存和绕行只抵扣一次。
    // 数量相对独立，不能把下游工日、未交割合同和行业增加值全加成 GDP 损失。
    public static Interruption Run(bool junction, int days, int bufferDays, decimal substitute,
        int aidDays = 3, decimal fund = 9000, decimal promised = 0, decimal arrived = 0)
    {
        if (days is < 1 or > 24 || bufferDays < 0 || substitute is < 0 or > 1
            || aidDays < 0 || fund < 0 || promised < 0 || arrived < 0 || arrived > promised)
            throw new ArgumentException("Invalid work stoppage.");
        string city = junction ? "提登明德" : "铎林";
        var table = PopulationTable.Open(WinterCalibration.Cities.Single(c => c.Name == city));
        int jobs = table.Industries[(int)(junction ? Industry.Transport : Industry.LightIndustry) - 1].Total;
        int workers = junction ? 300 : 3000;
        decimal shareOfRoute = junction ? .75m : (decimal)workers / jobs;
        decimal missed = days * shareOfRoute;
        decimal inventory = Math.Min(missed, bufferDays);
        var shipment = missed <= inventory ? new Delivery(missed, 0, 0, 0)
            : Delivery.Route(missed, inventory, (missed - inventory) * substitute, 0, 0);
        decimal stalled = shipment.Outstanding;
        // 有效需求被阻挡时才停工。短期合同允许复工后首月再补两日份。
        decimal restored = Math.Min(2, stalled);
        decimal lost = days * workers;
        decimal pay = Post(lost * (.6m + .4m * .5m));
        decimal aid = Math.Min(fund + arrived, Math.Min(pay, Post(Math.Min(days, aidDays) * workers * .5m)));
        return new(city, workers, jobs, days, bufferDays, substitute, lost, pay, aid, fund + arrived - aid,
            missed, inventory, shipment.Detour, stalled, restored, stalled - restored, stalled * 12000);
    }
}

// 第四篇同一时刻的交接，过去的发票只读。此处只保留一件商品的购买。
public sealed record Visit(decimal Personal, decimal Household, bool Bought = false, decimal Paid = 0)
{
    public Visit Purchase(Witness witness, bool atCounter, bool consent)
    {
        if (Bought || witness.SoldOut || !consent || !atCounter || Personal < witness.CostOfGoods)
            return this;
        return this with { Personal = Personal - witness.CostOfGoods, Bought = true, Paid = witness.CostOfGoods };
    }
}

public sealed record Reading(string Who, string Source, string Evidence, string Choice);
public sealed record Witness(decimal Bill, decimal PaidDays, decimal Short, decimal BasketLoss,
    decimal Allowance, decimal CostOfGoods, bool SoldOut, ImmutableArray<Reading> Notes)
{
    // 抽取城市环境，按三口之家的消费篮子单独核对，非温特家，亦不进入全国汇总第二次。
    public static Witness From(State s, State? previous)
    {
        if (s.Month <= 0 || (previous != null && previous.Month + 1 != s.Month))
            throw new ArgumentException("Only contiguous, settled months can be read.");
        var elm = s.At("白榆");
        var d = s.At("铎林");
        var quote = elm.Prices;
        decimal bill = Post((9 * quote.Food + 7 * quote.Housing + 5 * quote.Heating + 3 * quote.Clothing) / 100);
        decimal days = elm.Sectors[(int)Industry.Transport - 1].HoursRatio * 24;
        decimal shortage = Post(9 * quote.Food / 100 * elm.FoodLoss);
        decimal missing = Math.Max(0, bill - shortage - Post(days));
        decimal proportion = elm.Given == 0 ? 0 : elm.Given / (elm.ShortOfCash + elm.Given);
        // 此例假设属于获准家庭，按组内平均折算到户，金额只作说明。
        decimal grant = Post(missing * proportion);
        decimal price = Post(3 * quote.Clothing / 100);
        bool soldOut = elm.FuelLoss > .05m;
        var last = previous?.At("铎林");
        string crown = last == null ? "地方月报还没有送达。" :
            $"上期铎林机械业交货量相当于常月的 {last.Sectors[6].Delivered:P1}。本期国库实收 {s.Received / 10000:N2} 万洛朗。";
        string regent = last == null ? "清册尚在路上。" :
            $"上期白榆运输业工日为常月的 {previous!.At("白榆").Sectors[10].HoursRatio:P1}。清册只列已核部分。";
        string kara = $"受访工场这个月平均排到 {d.TempDays:N2} 天。临工的日薪指数 {d.WageIndex:N0}，师傅的约定月薪指数 {d.SkilledIndex:N0}。";
        decimal total = missing - grant + shortage;
        string absent = shortage > 0 ? $"铺子缺的粮折价 {shortage:N2} 洛朗，拿钱去也买不齐。" : "";
        string cash = missing > grant ? $"有货的部分还差 {missing-grant:N2} 洛朗。" : "有货的部分付得起。";
        string home = total > 0 ?
            $"来访人带来班条。这个月折合 {days:N2} 天，照旧过日子要 {bill:N2} 洛朗。已领补助 {grant:N2}。{cash}{absent}" :
            "上次见面担心的开销，这个月靠家里的工钱和已收的钱够付了。没有因这一笔再来求助。";
        return new(bill, days, missing - grant, shortage, grant, price, soldOut, [
            new("奥斯温","月报与国库来单", crown, "在下一轮采购中维持两地供货，还是给新用途留出订单？"),
            new("伊蕾娜","地方回函", regent, "在授权内查验到站凭据和收讫簿，分别核实发运与发放。"),
            new("卡拉","工场访谈", kara, "先听工会意见。可建议谈短班待遇，已有委托再办具体事项。"),
            new("塞莉斯汀","白榆来访记录", home, total > 0 ? "由来访者决定是否接受转介。下次会面再核实结果。" : "保留这次回访，空出的时间照常安排。"),
            new("玛蒂尔德","同日稍后 · 私人行程", soldOut ? "铺子里那卷缎带没到。今晚先去赴约，还是再去另一家问问？" :
                $"柜上的缎带标价 {price:N2} 洛朗。店员愿意代留到傍晚。", "选择买下才从个人钱袋付款。店员没有来访者的卷宗。")
        ]);
    }
}
