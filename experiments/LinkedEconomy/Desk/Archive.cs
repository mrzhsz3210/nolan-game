using System.Globalization;
using System.Reflection;
using System.Text;

namespace Nolan.Linked.Desk;

internal static class Archive
{
    static string Resource(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException("缺少界面资源 " + name);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static string Page(object? precomputed)
    {
        var bundle = new { pairs = Catalog.Pairs, choices = Catalog.Examples, offline = precomputed };
        return Resource("Page.html")
            .Replace("/*PAPER*/", Resource("Paper.css"), StringComparison.Ordinal)
            .Replace("/*DATA*/", Wire.Json(bundle), StringComparison.Ordinal)
            .Replace("/*DESK*/", Resource("Desk.js"), StringComparison.Ordinal);
    }

    // 输出纯 HTML 以及可交叉核算的四张表。浏览器仅在预设之间切换，不在页面另算一遍家庭收入。
    public static void Build(string directory)
    {
        Directory.CreateDirectory(directory);
        var all = new Dictionary<string,object>();
        using var cash = Table("两城逐月复算.csv");
        using var group = Table("家庭分组月账.csv");
        using var goods = Table("五类商铺回单.csv");
        using var funds = Table("专项收支与在途.csv");
        cash.WriteLine("方案,中文名,月份,城市,临工人数,实际工日,减少工日,减少实际增加值,应发工资,延发,补发,实得工资,政府实领,互助实领,当月成交,当月实付,新赊,偿还旧欠,期末欠款,期末积蓄,缺钱,缺货,全城实收收入,全城销售,全城实际增加值,当月市库实收,当月上缴,市库余额,本月轻工订单系数,本月轻工临工工资,本月服务订单系数,本月服务临工工资,下月日用补单系数,下月服务补单系数");
        group.WriteLine("方案,月份,城市,分组,户数,工日,实领工资,救助,互助,消费需要,期初积蓄,期初欠款,成交,实付,新赊,还旧,期末欠款,期末积蓄,缺钱,缺货");
        goods.WriteLine("方案,月份,城市,类目,有效价格指数,组内成交,组内现付,组内新赊,偿旧,组内缺钱,组内缺货,全城成交,全城实际回款,期初应收,期末应收,实销量_基期洛朗,可负担补单_基期洛朗,寻货_基期洛朗");
        funds.WriteLine("方案,月份,专款期初,批准,拨付,到站,在途期末,待领期末,家庭实领,运费,专款期末,白榆工会期初,白榆工会汇出,工会在途期末,铎林到账,工会家庭实领,白榆工会期末,铎林工会期初,铎林工会期末,原减班,停工,重叠,净少班,新班价系数,白榆常路缺货比例,磨坊专运份数,磨坊组缺货比例");
        foreach(var ex in Catalog.Examples)
        {
            var run = TwoCitySession.Run(ex.Scenario);
            all[ex.Id] = new
            {
                records = Report.Months(run),
                notes = run.Months.Select(m => Enumerable.Range(1,5).Select(r =>
                    Voices.Read(run,m.Number,r,false)).ToArray()).ToArray(),
                permitted = run.Months.Where(x=>x.Number is 11 or 12 or 13)
                    .Select(m=>Voices.Read(run,m.Number,4,true)).ToArray()
            };
            foreach(var m in run.Months)
            {
                var c=m.Civic; var prev=m.Opening;
                Write(funds, ex.Id, m.Stamp, prev.PublicCash, c.Approved, c.AidSent, c.AidArrived, c.End.AidTransit,
                    c.End.Unclaimed, c.Elm.Relief.Total, c.FreightCost, c.End.PublicCash, prev.ElmFund,
                    c.UnionSent, c.End.UnionTransit, c.UnionArrived,c.Forge.Mutual.Total,c.End.ElmFund, prev.ForgeFund,
                    c.End.ForgeFund,m.Number==20 ? ex.Scenario.Policy.Cut : 0,m.Number==20 ? ex.Scenario.Policy.Strike : 0,
                    c.OverlapDays,c.Forge.OffDays,c.Forge.WageFactor,m.Elm.City.FoodLoss,
                    c.Elm.ExtraFoodShare*m.Elm.Output.Input.Roster.Workers,c.Elm.FoodLoss);
                foreach (var t in new[]{m.Elm,m.Forge})
                {
                    var o=t.Output; var i=o.Input; var city=t.City;
                    Write(cash, ex.Id, ex.Label, m.Stamp, city.Name, i.Roster.Workers, i.Workdays, o.LostWorkdays,
                        o.LostOutput,o.Earned,o.Deferred,o.ArrearsPaid,i.CashPay,i.Policy.Relief.Total,i.Policy.Mutual.Total,
                        t.NewSales,t.Paid,t.NewCredit,t.Recovered,t.Owed,t.Savings,t.MoneyGap,t.ShortStock,city.Income,
                        city.Retail,city.Real,t.Settlement.LocalRevenue,city.TaxesPaid,city.Purse.Cash,
                        city.Sectors[5].Orders,city.Sectors[5].TemporaryPay,city.Sectors[12].Orders,
                        city.Sectors[12].TemporaryPay,city.GoodsOrder,city.ServiceOrder);
                    foreach (var g in new[]{t.Homes.Heavy,t.Homes.Other})
                    {
                        var b=g.Bill;
                        Write(group,ex.Id,m.Stamp,city.Name,g==t.Homes.Heavy?"负担较重":"其他",g.Count,g.Workdays,
                            g.CashPay,g.Relief,g.Mutual,b.Need,b.Start.Savings,b.Start.Owed,b.Sales,b.Cash,b.Credit,b.Returned,
                            b.End.Owed,b.End.Savings,b.Gap,b.Missing);
                    }
                    for (int k=0;k<5;k++)
                    {
                        var h=t.Homes.Receipts[k];
                        var line=city.Counters[k];
                        Write(goods,ex.Id,m.Stamp,city.Name,Report.Goods[k],h.PriceIndex,h.Sales,h.Cash,h.CreditSales,
                            h.Repaid,h.CashGap,h.MissingGoods,t.Settlement.Combined[k].Sales,line.Collected,
                            m.Number==1?0:t.Output.Start.City.Counters[k].Next.Owed,line.Next.Owed,line.RealSales,line.Funded,line.SourcingRequest);
                    }
                }
            }
        }
        var path = Path.Combine(directory, "白榆与铎林-离线对照.html");
        File.WriteAllText(path,Page(all),new UTF8Encoding(false));
        Console.WriteLine(path);

        StreamWriter Table(string name) => new(Path.Combine(directory,name),false,new UTF8Encoding(true));
    }

    // 全部字符串来自固定的类目、时期、预设和城市名称，不接受任意用户公式。
    static void Write(StreamWriter writer, params object[] values)
        => writer.WriteLine(string.Join(',',values.Select(x=>Convert.ToString(x,CultureInfo.InvariantCulture))));
}
