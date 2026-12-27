using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

/// <summary>单城试算，单位洛朗。留款是上缴后的余额，代发冬赈另列，未计入中央收入。</summary>
public sealed record TaxCity(string Name, decimal Revenue, decimal Old, decimal A, decimal B,
    decimal Proposed, decimal Applied, decimal Local)
{
    public decimal OldKeep => Revenue - Old;
    public decimal AKeep => Revenue - A;
    public decimal BKeep => Revenue - B;
    public decimal Keep => Revenue - Proposed;
    public decimal AfterRelief => Keep - Local;
}

/// <summary>
/// 同一批材料上的三案和修订稿。只有 Applied 按审批结果选择税法。其余试算均不生成收付。
/// Welfare 取按旧法足额缴纳时应保住的民生总额，Gap 是其中尚无补足来源的金额。
/// BudgetGap 另算中央经常预算短缺，普通科目结余未经审批不能自行填补民生专账。
/// </summary>
public sealed record TaxReview(TaxCity[] Cities, decimal Revenue, decimal Old, decimal A, decimal B,
    decimal Proposed, decimal Applied, decimal Welfare, decimal Loss, decimal Postal, decimal Local,
    decimal Gap, decimal PostLeft, decimal BudgetIncome, decimal BudgetExpense)
{
    public decimal BudgetGap => Math.Max(0, BudgetExpense - BudgetIncome);
    public decimal CentralRelief => Welfare - Local;
    public decimal Designated => Welfare - Loss;
}

/// <summary>
/// 十月议事只使用 October。Closing 用于年终实收揭晓后重核下一年应缴，始终另存原案。
/// Effective 表示新法在 1029 年首次核定时适用，旧法本身无须再次表决。
/// </summary>
public sealed record TaxBookView(string Plan, int Revision, bool Paired, bool Approved,
    bool Effective, string Terms, TaxReview October, TaxReview Closing)
{
    /// <summary>把修订稿接回经济计算。保留本年通知、实缴、仓场及市场结果。</summary>
    public MarketView Project(MarketView basis)
    {
        ArgumentNullException.ThrowIfNull(basis);
        if (basis.Cities.Length != October.Cities.Length || basis.Cities.Length != Closing.Cities.Length)
            throw new ArgumentException("Tax table and market must cover the same cities.", nameof(basis));
        var rows = new CityLine[basis.Cities.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            var line = basis.Cities[i];
            var proposal = October.Cities[i];
            var assessment = Closing.Cities[i];
            if (line.Name != proposal.Name || line.Name != assessment.Name || line.Estimate != proposal.Revenue)
                throw new ArgumentException("Tax records do not match the market.", nameof(basis));
            rows[i] = line with { Proposed = proposal.Proposed, Settled = assessment.Applied };
        }
        return basis with { Cities = rows, ForecastTax = October.Proposed, NewTax = Closing.Applied };
    }
}

public static partial class WinterMarket
{
    // 可叠加的试演修订。原三种比较栏始终保留原案，物价系数取试演输入，非本期实测。
    public const int RaiseThreshold = 1, RaiseSecondRate = 2, IndexThresholds = 4, PostalOnly = 8;
    private const int AmendmentMask = RaiseThreshold | RaiseSecondRate | IndexThresholds | PostalOnly;
    private const decimal TrialPriceFactor = 1.02m, PostalMaximum = 600000m;
    private static readonly EconomyTrial ReviewBaseline = OpeningTrial();

    /// <summary>
    /// plan 取 old、a、b。paired 和 approved 分别是配套与税法的有效批准。
    /// 修改首道分界至 110 万、第二段增加 1 个百分点、分界挂钩物价、仅用邮运四项可叠加。
    /// </summary>
    public static TaxBookView TaxBook(string plan, bool paired, bool approved, int revision = 0)
    {
        if ((revision & ~AmendmentMask) != 0) throw new ArgumentOutOfRangeException(nameof(revision));
        if (plan == "") plan = "old";
        var draft = plan switch
        {
            "old" => TaxSchedule.Old,
            "a" => TaxSchedule.A,
            "b" => TaxSchedule.B,
            _ => throw new ArgumentException("Unknown tax proposal.", nameof(plan))
        };
        if (plan == "old") revision = 0;
        if ((revision & RaiseThreshold) != 0) draft = draft with { First = 1100000m };
        if ((revision & RaiseSecondRate) != 0) draft = draft with { Rate2 = draft.Rate2 + .01m };
        bool indexed = (revision & IndexThresholds) != 0;
        bool municipal = (revision & PostalOnly) == 0;
        var act = new TaxAct(draft, approved, true, paired, Year + 1, indexed);
        var active = act.InForce(Year + 1, TrialPriceFactor);
        var proposal = indexed ? draft.Indexed(TrialPriceFactor) : draft;
        string terms = plan == "old" ? "沿用整档计征，按上年实收全额套档。" :
            (plan == "a" ? "甲案" : "乙案") + FormattableString.Invariant(
                $"分界 {proposal.First / 10000:0.##}、{proposal.Second / 10000:0.##}、{proposal.Third / 10000:0.##} 万，分段 5%、{proposal.Rate2 * 100:0}%、{proposal.Rate3 * 100:0}%、{proposal.Rate4 * 100:0}%。") +
            (indexed ? "随物价调整，试按上涨 2%。" : "分界固定。") +
            (municipal ? "邮运先补，四城承接。" : "仅由邮运补足，余缺另筹。");
        return new(plan, revision, paired, approved, active != TaxSchedule.Old, terms,
            ReviewTaxes(proposal, active, municipal, closing: false),
            ReviewTaxes(proposal, active, municipal, closing: true));
    }

    private static TaxReview ReviewTaxes(TaxSchedule proposal, TaxSchedule applied, bool municipal, bool closing)
    {
        var rows = new TaxCity[Cities.Length];
        decimal welfare = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            var city = Cities[i];
            decimal basis = closing ? city.ClosingRevenue : city.OctoberEstimate;
            decimal old = TaxSchedule.Old.Assess(basis);
            welfare += new Levy(basis, old, old).Designated;
            rows[i] = new(city.Name, basis, old, TaxSchedule.A.Assess(basis), TaxSchedule.B.Assess(basis),
                proposal.Assess(basis), applied.Assess(basis), 0);
        }

        decimal baseline = rows.Sum(c => c.Old);
        decimal proposed = rows.Sum(c => c.Proposed);
        var original = ReviewBaseline.Authorized;
        decimal post = original.Lines[BudgetItem.Postal].Approved;
        var relief = WelfareOffset.Calculate(baseline, proposed, Math.Min(post, PostalMaximum));
        decimal gap = relief.Uncovered;
        if (municipal && gap > 0)
        {
            // 四城同意按原册分批承接。各批按可承接额分摊，前批用完才动用余量。
            // 分别最多承接 30、4、3、3 万。未动用的额度既不作支出也不作收入。
            ReadOnlySpan<int> districts = [2, 3, 11, 17]; // 维廷根、提登明德、施瓦茨坦、萨尔茨里特
            Allocate(rows, districts, ref gap, [280000, 30000, 20000, 15600]);
            Allocate(rows, districts, ref gap, [19000, 9000, 9000, 12600]);
            Allocate(rows, districts, ref gap, [1000, 1000, 1000, 1800]);
        }

        decimal local = rows.Sum(c => c.Local);
        // 影子预算沿用首年非民生科目，先按旧法重算应维持的服务规模。
        // 邮运净余本就在经常收入中，改划时只减扩建。地方承接只减中央应拨款。
        decimal expense = original.Total - original.Lines[BudgetItem.Relief].Approved + welfare
            - relief.PostSurplus - local;
        return new(rows, rows.Sum(c => c.Revenue), baseline, rows.Sum(c => c.A), rows.Sum(c => c.B),
            proposed, rows.Sum(c => c.Applied), welfare, relief.RevenueLoss, relief.PostSurplus, local, gap,
            post - relief.PostSurplus, proposed + ReviewBaseline.OtherAnnualRevenue, expense);
    }

    private static void Allocate(TaxCity[] rows, ReadOnlySpan<int> districts, ref decimal gap,
        ReadOnlySpan<decimal> ceilings)
    {
        if (gap == 0) return;
        var grant = WelfareOffset.Calculate(gap, 0, 0, ceilings);
        for (int i = 0; i < districts.Length; i++)
        {
            int j = districts[i];
            rows[j] = rows[j] with { Local = rows[j].Local + grant.LocalCover[i] };
        }
        gap = grant.Uncovered;
    }
}
