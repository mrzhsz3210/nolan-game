using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Elm;

// One counterfactual at the end of month 34. Only procurement signals enter
// the next production step. This is not a replacement for the city's fiscal ledger.
public record CounterRow(Purchase City, Purchase Removed, Purchase Added, Purchase Combined,
    Reorder Old, Reorder New);
public record Segment(int Workers,decimal Days,Bill Bill);
public record Link(int Month, int Workers, decimal Days, decimal Pay, decimal FoodLoss, decimal[] Prices,
    decimal Normal, decimal Original, decimal Missing, decimal Deposit, decimal OriginalCity,
    decimal CombinedCity, decimal OldFactor, decimal NewFactor, decimal OldOrder, decimal NewOrder,
    decimal OldFood, decimal NewFood, decimal LightOrder, decimal ServiceOrder,
    decimal LightPay, decimal ServicePay, List<Segment> Segments, List<CounterRow> Rows);

public static class Bridge
{
    static readonly Empire Model = new(new(Story.Elm,Policy.Wait,FinanceMode.Managed));
    static readonly Lazy<State> Prior = new(()=> Model.Through(Model.Open(),33));
    static readonly Lazy<State> Actual = new(()=> Model.Next(Prior.Value));
    static readonly Lazy<State> Following = new(()=> Model.Next(Actual.Value));
    static readonly Lazy<Link>[] Cases = Enumerable.Range(0,4).Select(k=>new Lazy<Link>(()=>Calculate(k))).ToArray();
    public static Link Read(int mode) => (uint)mode<4 ? Cases[mode].Value : throw new ArgumentException();

    private static Link Calculate(int mode)
    {
        const string city="白榆";
        var frame=Actual.Value;
        var elm=frame.At(city);
        var prior=Prior.Value.At(city);
        var s=elm.Sectors.Single(x=>x.Branch==Industry.Milling);
        int lane=2*elm.Sectors.IndexOf(s);
        var bands=PayrollBand.From(s).Where(b=>b.Temporary).ToArray();
        var people=bands.Sum(b=>b.Workers);
        var days=bands.Sum(b=>b.Workdays);
        var pay=bands.Sum(b=>b.Paid);
        var b=elm.Prices;
        decimal[] prices=[b.Food,b.Housing,b.Heating,b.Clothing,b.Services];
        var w=Basket.Weights(Livelihood.IndustrialWorker);
        var standard=s.StandardTemporary;
        var need=Post(standard*b.Index(w)/100);
        var missing=Post(standard*w.Food*b.Food*elm.FoodLoss/10000);
        var original=need-missing;
        var saved=pay-original;
        if (bands.Length!=1 || people!=818 || days!=19632 || pay!=18537.46m || pay!=s.TemporaryPay ||
            prior.Deposits[lane]!=0 || saved!=elm.Deposits[lane] || elm.Given!=0 ||
            original!=17983.18m || missing!=689.34m || saved!=554.28m || frame.Month!=34)
            throw new InvalidOperationException("The reference payroll no longer matches the pinned receipt.");

        // Households.Close splits the original sale across available merchandise.
        // Preserve the same total need, same stock and payroll down to the last heller.
        var baseSale=Split(original,w.Food*b.Food*(1-elm.FoodLoss),w.Housing*b.Housing,
            w.Heating*b.Heating,w.Clothing*b.Clothing,w.Services*b.Services);
        int burdened=mode==0 ? 0 : 164;
        var payroll=Split(pay,burdened,people-burdened);
        var segments=new List<Segment>();
        for (int g=0;g<2;g++)
        {
            int n=g==0 ? burdened : people-burdened;
            if (n==0) continue;
            decimal Portion(decimal total)=>Split(total,burdened*1.2m,people-burdened*1.2m)[g];
            var stock=baseSale.Select(Portion).ToArray();
            var needs=stock.ToArray();
            needs[0]+=Portion(missing);
            var bill=Ledger.Close(Book.Open(),payroll[g],0,needs,prices,stock,new decimal[5],
                mode>=2 ? n*4 : 0,true,true,mode==3 ? 2 : 0);
            segments.Add(new(n,n*days/people,bill));
        }
        if (segments.Sum(x=>x.Bill.Income)!=pay || segments.Sum(x=>x.Bill.Need)!=need ||
            segments.Sum(x=>x.Bill.Missing)!=missing) throw new InvalidOperationException("Lane totals.");
        var rows=new List<CounterRow>();
        for (int k=0;k<5;k++)
        {
            var old=elm.Counters[k];
            var shop=prior.Counters[k].Next;
            decimal price=prices[k];
            decimal Value(decimal volume)=>Post(volume*price/100);
            var whole=new Purchase(city,34,(Counter)k,price,old.Collected,old.Collected,0,0,
                Value(old.CannotAfford),Value(old.SourcingRequest));
            if (shop.Close(whole,1)!=old) throw new InvalidOperationException("Counter reconstruction.");
            var take=new Purchase(city,34,(Counter)k,price,baseSale[k],baseSale[k],0,0,0,k==0?missing:0);
            decimal S(Func<Line,decimal> get)=>segments.Sum(x=>get(x.Bill.Lines[k]));
            var add=new Purchase(city,34,(Counter)k,price,S(x=>x.Sales),S(x=>x.Cash),S(x=>x.Tab),
                S(x=>x.PaidBack),S(x=>x.Gap),S(x=>x.Missing));
            if (take.Sales>whole.Sales || take.MissingGoods>whole.MissingGoods ||
                take.Sales!=add.Sales+add.CashGap || take.MissingGoods!=add.MissingGoods)
                throw new InvalidOperationException("Replacement exceeds original.");
            var combined=whole with { Sales=whole.Sales-take.Sales+add.Sales,
                Cash=whole.Cash-take.Cash+add.Cash, CreditSales=add.CreditSales,Repaid=add.Repaid,
                CashGap=whole.CashGap-take.CashGap+add.CashGap,
                MissingGoods=whole.MissingGoods-take.MissingGoods+add.MissingGoods };
            rows.Add(new(whole,take,add,combined,old,shop.Close(combined,1)));
        }
        var retail=rows.Sum(x=>x.Combined.Sales);
        if (retail!=elm.Retail-original+segments.Sum(x=>x.Bill.Sales))
            throw new InvalidOperationException("Double counted sales.");
        var next=rows.Select(x=>x.New).ToArray();
        decimal share=Model.Plan.Feedback;
        var factor=1-share*(1-next.Sum(x=>x.Funded)/next.Sum(x=>x.RealSales+x.CannotAfford));
        var changed=elm with { NextOrder=factor,FoodOrder=next[0].Signal(share),
            GoodsOrder=next[3].Signal(share),ServiceOrder=next[4].Signal(share) };
        var trial=frame with { Cities=frame.Cities.Replace(elm,changed) };
        var control=Following.Value.At(city);
        var after=Model.Next(trial).At(city);
        static decimal Orders(City c,Industry type)=>c.Sectors.Single(x=>x.Branch==type).Orders;
        return new(34,people,days,pay,elm.FoodLoss,prices,standard,original,missing,saved,elm.Retail,retail,
            elm.NextOrder,factor,Orders(control,Industry.Commerce),Orders(after,Industry.Commerce),
            Orders(control,Industry.Milling),Orders(after,Industry.Milling),
            Orders(after,Industry.LightIndustry),Orders(after,Industry.HouseholdServices),
            after.Sectors.Single(x=>x.Branch==Industry.LightIndustry).TemporaryPay,
            after.Sectors.Single(x=>x.Branch==Industry.HouseholdServices).TemporaryPay,segments,rows);
    }
}
