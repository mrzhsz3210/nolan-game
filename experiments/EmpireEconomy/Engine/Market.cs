namespace Nolan.EmpireEconomy;

public sealed partial class NationalEngine
{
    /// <summary>只改变交易入口，不结账，不添货。适用于独立模块小样本。</summary>
    public static void AttachMarket(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);
        var market=new Intercity(book);
        book.Market=market.Trade;
    }
}

// 以基期计量的库存和现价成交分开。每次请求先分给常供者，再从有余货的其他来源补足。
// 断运只限制跨城份额，不降低本地货架。对每笔订单一次核限，不能拆给不同供应地绕过。
internal sealed class Intercity
{
    readonly Book b;
    readonly Firm[][] supply;
    readonly decimal[] planned=new decimal[16], normal=new decimal[16];
    readonly decimal[] imported = new decimal[16];
    readonly decimal[] share = [.22m,.20m,.30m,.85m,.18m,.32m,.45m,.75m,.08m,.14m,.26m,.06m,.03m,.04m,.10m,0m];

    internal Intercity(Book book)
    {
        b=book;
        supply=new Firm[16][];
        for(int k=0;k<16;k++)
        {
            int branch=k;
            supply[k]=b.Cities.Where(x=>x.Firms.Length>branch)
                .Select(x=>x.Firms[branch]).Where(x=>x.Normal>0 || x.Stock>0 || x.Jobs>0)
                .OrderByDescending(x=>x.Normal).ThenBy(x=>x.C).ToArray();
            normal[k]=supply[k].Sum(x=>x.Normal);
        }
    }

    public Purchase Trade(string buyer,int c,int k,decimal amount,string reason)
    {
        if(amount<0 || c<0 || c>=b.Cities.Length || k is <0 or >=16 ||
            string.IsNullOrWhiteSpace(reason) || string.IsNullOrWhiteSpace(buyer))
            throw new ArgumentException("购货金额、货主、城市或行业无效。");
        var wanted=Book.Round(amount);
        decimal budget=Math.Min(wanted,b.Balance(buyer)), paid=0, units=0;
        if(budget<=0) return new(wanted,0,0);
        var local=b.Cities[c].Firms[k];
        if(b.Stage==Phase.Produce && local.Price>0) planned[k]+=budget/local.Price;
        bool localSource=buyer!=local.Account && (local.Normal>0 || local.Stock>0 || local.Jobs>0);
        var list=supply[k];
        decimal freight=b.Active?b.Policy.Freight:1;
        int target=b.Policy.Target;
        decimal crossLimit=budget, fromTarget=budget;
        if(freight<1)
        {
            if(c==target) crossLimit=Book.Round(budget*freight);
            else fromTarget=Book.Round(budget*freight);
        }

        // 同城有常供者时保留一部分异地采购。分配按来源行业规模加权，避免每月永远由首城吃下所有订单。
        decimal preferred=localSource?Book.Round(budget*share[k]):budget;
        if(localSource) Fill(local,budget-preferred);
        if(paid<budget && list.Length>0 && preferred>0)
        {
            decimal weight=0;
            foreach(var seller in list)
                if(seller.C!=c) weight+=Math.Max(1,seller.Normal);
            // 同一买方同月使用相同的外地首选来源。其他组多一笔还息不应改变这张订单的去向。
            int salt=17;
            foreach(char ch in buyer) salt=unchecked(salt*31+ch);
            decimal point=weight*b.Draw(c,k,salt);
            foreach(var seller in list)
            {
                if(seller.C==c) continue;
                point-=Math.Max(1,seller.Normal);
                if(point>0) continue;
                Fill(seller,preferred);
                break;
            }
        }
        if(localSource && budget>paid) Fill(local,budget-paid);
        if(budget>paid && crossLimit>0 && list.Length>0)
        {
            int start=(c+b.Month+k)%list.Length;
            for (int j=0;j<list.Length && paid<budget && crossLimit>0;j++)
            {
                var seller=list[(j+start)%list.Length];
                if(seller.C!=c && seller.Stock>0) Fill(seller,budget-paid);
            }
        }
        // 只报告一次未满足的、有购买力的意愿。卖不出的货物不产生现金或产出。
        if(paid<budget)
        {
            Firm? decider=localSource?local:list.FirstOrDefault(x=>x.C!=c);
            if(decider!=null && decider.Price>0)
                decider.Requested+=decimal.Round((budget-paid)/decider.Price,6);
        }
        // 境外原料现货试验。先配国内可得的货，实际余款购入原料，进口物量直接给工场入料。
        // 不给国内任何一个供货者补产量或营业收入。当月无资金、无进口配额、运力中断均不得成交。
        if(b.Stage==Phase.Produce && paid<budget && k is 0 or 1 or 2 or 3 or 5 or 6)
        {
            decimal quota=k switch {2=>1_250_000m,3=>500_000m,6=>1_800_000m,5=>550_000m,_=>300_000m};
            decimal quote=k switch {2=>1.12m,3=>1.16m,6=>1.08m,_=>1.10m};
            decimal open=Math.Max(0,quota-imported[k]);
            decimal offer=Book.Round(Math.Min(open*quote,(budget-paid)*(b.Target(c)?freight:1)));
            decimal moved=b.Pay(buyer,Acct.Outside,offer,"缺料后另购境外现货");
            if(moved>0)
            {
                decimal deliver=Math.Min(open,decimal.Round(moved/quote,6,MidpointRounding.AwayFromZero));
                imported[k]+=deliver; units+=deliver; paid+=moved;
                b.Set($"Engine.import.{k}",imported[k]);
                b.Foreign.Add(new(c,k,deliver,moved,b.Payments.Count){Spot=true});
            }
        }
        return new(wanted,paid,units);

        void Fill(Firm supplier,decimal allotment)
        {
            if(allotment<=0 || supplier.Stock<=0) return;
            if(supplier.Price<=0) throw new InvalidOperationException("非正报价。");
            bool cross=supplier.C!=c;
            // 本月生产要用上月余货。供货方按本期已验资的材料询单保留下一期货源，不将同一批存货两次出售。
            decimal keep=0;
            if(b.Stage>=Phase.FiscalClose && normal[k]>0 && planned[k]>0)
            {
                decimal expected=planned[k]*supplier.Normal/normal[k];
                keep=Math.Min(supplier.Stock*.85m,expected*(k>=9 ? 1.34m:1.04m));
            }
            decimal free=decimal.Round(supplier.Stock-keep,6);
            decimal capacity=Book.Round(free*supplier.Price);
            decimal offer=Math.Min(capacity,Math.Min(allotment,budget-paid));
            if(cross)
            {
                offer=Math.Min(offer,crossLimit);
                if(supplier.C==target) offer=Math.Min(offer,fromTarget);
            }
            if(offer<=0) return;
            decimal quantity=offer==capacity?free:
                Math.Min(free,decimal.Round(offer/supplier.Price,6,MidpointRounding.AwayFromZero));
            if(quantity<=0) return;
            var cash=b.Pay(buyer,supplier.Account,offer,reason);
            if(cash!=offer) throw new InvalidOperationException("供货和付款无法同时完成。");
            supplier.Stock-=quantity;
            supplier.Sold+=quantity;
            supplier.Requested+=quantity;
            supplier.Sales+=cash;
            b.Shipments.Add(new(supplier.C,c,k,quantity,cash,reason){ PaymentNumber=b.Payments.Count });
            if(cross)
            {
                crossLimit-=cash;
                if(supplier.C==target) fromTarget-=cash;
                supplier.Export+=cash;
                local.Import+=cash;
                b.Cities[supplier.C].Exports+=cash;
                b.Cities[c].Imports+=cash;
            }
            paid+=cash;
            units+=quantity;
        }
    }
}
