using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Macro;

public enum Counter { Food, Housing, Heat, Goods, Services }

/// <summary>微观侧的当期回单。现金实付只含本期消费，回收旧账另列。按同城、同类、同价、同月先汇总。</summary>
public sealed record Purchase(string City, int Month, Counter Category, decimal PriceIndex, decimal Sales,
    decimal Cash, decimal CreditSales, decimal Repaid, decimal CashGap, decimal MissingGoods);

/// <summary>商户在手的应收款与本期补单结果。预付要求及已经落实的商户周转金由合同给出。</summary>
public sealed record Shop(string City, Counter Category, int Month = 0, decimal Owed = 0)
{
    public Reorder Close(Purchase p, decimal advanceRate, decimal workingCash = 0)
    {
        if (p.Month != Month + 1 || p.City != City || p.Category != Category || !Enum.IsDefined(Category)
            || p.Cash + p.CreditSales != p.Sales || p.Repaid > Owed || advanceRate is <= 0 or > 1
            || p.PriceIndex <= 0) throw new ArgumentException("Receipt does not belong to this counter.");
        foreach (var value in new[] { Owed,p.Cash,p.CreditSales,p.Repaid,p.CashGap,p.MissingGoods,workingCash })
            if (value < 0 || value != Post(value)) throw new ArgumentException("Invalid posting.");
        decimal collected = p.Cash + p.Repaid;
        decimal volume = p.Sales * 100 / p.PriceIndex;
        decimal funded = Math.Min(volume, (collected + workingCash) * 100 / p.PriceIndex / advanceRate);
        var next = this with { Month = p.Month, Owed = Owed + p.CreditSales - p.Repaid };
        return new(next, collected, volume, funded, p.MissingGoods * 100 / p.PriceIndex,
            p.CashGap * 100 / p.PriceIndex);
    }
}

public sealed record Reorder(Shop Next, decimal Collected, decimal RealSales, decimal Funded,
    decimal SourcingRequest, decimal CannotAfford)
{
    // 无货的问询转交采购方，不当成交、不垫钱。只用同类店面的现金缺口调节对应普通订单。
    public decimal Signal(decimal share)
    {
        if (share is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(share));
        var demand = RealSales + CannotAfford;
        return demand == 0 ? 1 : 1 - share * (1 - Funded / demand);
    }
}

public sealed record ShopTrial(string Title, Purchase Receipt, Reorder Outcome, decimal Savings);
public static class WhiteElm
{
    public static ShopTrial[] Compare()
    {
        var even = WorkRoll.Assign(100,20,400,100,1);
        var uneven = WorkRoll.Assign(100,20,400,80,1);
        var normal = even.Spend(24,0);
        var poor = uneven.Spend(24,0);
        var onTab = uneven.Spend(24,4);
        var shop = new Shop("白榆",Counter.Goods);
        ShopTrial Flow(string title, Spending spend, decimal supply = 0, decimal cash = 0)
        {
            var p = new Purchase(shop.City,1,shop.Category,100,spend.Sales-supply,spend.Receipts-supply,
                spend.OnCredit,0,spend.Unmet,supply);
            return new(title,p,shop.Close(p,1,cash),spend.AddedSavings+supply);
        }
        var credit = Flow("乙 · 允许赊购",onTab);
        var second = new Purchase(shop.City,2,shop.Category,100,2400,2400,0,80,0,0);
        return [
            Flow("甲 · 人人足班",normal),
            Flow("乙 · 缺钱未购",poor),
            credit,
            Flow("乙 · 有商户周转金",onTab,0,80),
            Flow("甲 · 缺货未购",normal,80),
            new("次月 · 旧账收清",second,credit.Outcome.Next.Close(second,1),0)
        ];
    }
}
