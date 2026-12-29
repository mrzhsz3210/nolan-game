using System.Globalization;
using System.Text;
using Nolan.Macro;

internal static class BudgetExport
{
    public static void Write(string root, Cabinet[] simulations)
    {
        using var budget = new StreamWriter(Path.Combine(root,"预算与采购结果.csv"),false,new UTF8Encoding(true));
        budget.WriteLine("年景,运力_万,销路_万,补助_万,九月支付,十月救助实领,十一月救助实领,未支用,铎林十月工日,十月生活缺口,粮食年度缺口_吨,十二月工日,五月工日,七个月实际产出,七个月生活缺口,1031年二月中央实收,采购安排,铎林半年改派额,维廷根半年改派额,铎林七月工日,维廷根七月工日,铎林不足22天临工,维廷根不足22天临工,铎林七月机械业发薪,维廷根七月机械业发薪,下半年中央实付,下半年生活缺口,铎林1031年实收,维廷根1031年实收,铎林次年应缴,维廷根次年应缴,铎林次年实缴,维廷根次年实缴,铎林次年提取授信,铎林次年新增利息,铎林次年期末现金,维廷根次年期末现金,1032年中央实收,1032年末未锁现金");
        foreach (var t in simulations)
        foreach (var p in t.Awards)
        {
            var b = t.Budget;
            var d = p.Dolin;
            var w = p.Witting;
            string split = p.Tender.Choice switch
            {
                Supplier.Dolin => "交铎林", Supplier.Witting => "交维廷根", _ => "平分"
            };
            object[] values =
            [
                t.Weather == Story.Autumn ? "歉收断煤" : "平年扩产",
                b.Freight,b.Sales,b.Relief,t.September,t.OctoberRelief,t.NovemberRelief,t.Unused,
                t.OctoberDays,t.OctoberUnmet,t.Shortage,t.DecemberDays,t.MayDays,t.RealThroughApril,
                t.UnmetThroughApril,t.NextFebruary,split,d.MoreOrders,w.MoreOrders,d.Days,w.Days,d.Short,w.Short,
                d.Payroll,w.Payroll,p.CentralExpense,p.HouseholdGap,d.Receipts,w.Receipts,d.NextDue,w.NextDue,
                d.NextPaid,w.NextPaid,d.NextBorrowed,d.NextInterest,d.FinalCash,w.FinalCash,p.NextCentralReceipts,
                p.NextCentralFree
            ];
            budget.WriteLine(string.Join(",",values.Select(x=>x is decimal amount ?
                amount.ToString("0.00",CultureInfo.InvariantCulture) : x.ToString())));
        }
    }
}
