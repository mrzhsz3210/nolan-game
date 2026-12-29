namespace Nolan.EmpireEconomy;

public sealed partial class NationalEngine
{
    // 海外粮商承接有现货的互市订单。用已有的境外结算池付款。
    // 当地先满足家庭和材料采购，外商对所余的食品和农产品按报价挑货。
    static void ExternalOrders(Book b)
    {
        decimal cash=b.Balance(Acct.Outside);
        decimal available=Math.Max(0,cash-Foundation.Value.Balance(Acct.Outside)*.75m);
        decimal pressure=(cash-Foundation.Value.Balance(Acct.Outside))/10_000_000m;
        decimal willingness=Math.Clamp(1+pressure,0,1.5m);
        decimal offers=Book.Round(Math.Min(available,4_000_000m*willingness));
        decimal paid=0;
        foreach(int k in new[]{0,1,4,5})
        {
            decimal ceiling=offers*(k switch {0=>.69m,1=>.14m,4=>.09m,_=>.08m});
            var list=b.Cities.Select(t=>t.Firms[k]).Where(f=>f.Stock>0 && f.Normal>0).ToArray();
            decimal lots=list.Sum(f=>f.Stock);
            foreach(var f in list)
            {
                decimal value=Book.Round(Math.Min(f.Stock*f.Price*.25m,ceiling*f.Stock/lots));
                if(b.Target(f.C)) value=Book.Round(value*b.Policy.Freight);
                if(value>0) paid+=b.Buy(Acct.Outside,f.C,k,value,"境外粮商与加工品采购").Paid;
            }
        }
        b.Set("Engine.export",paid);
    }
}
