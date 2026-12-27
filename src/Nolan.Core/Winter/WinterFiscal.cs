using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

public sealed record FiscalSheet(string Plan,int Changes,bool CanChange,bool Final,string Terms,string Status,TaxReview Data)
{
    public TaxReview? Unadopted {get; init;}
}

internal static partial class WinterReading
{
    // 决定前的报价和归档都引用该次送审的试算，不能随着阅读年份改变。
    internal static string Quote(WinterFacts f,SceneSpec scene,ReplySpec answer)
    {
        if(scene.Id=="tax" && f.Part.DraftRevision!=0 && answer.Id==f.Part.DraftPlan)
        {
            string name=answer.Id=="a"?"甲":"乙";
            var totals=WinterMarket.TaxBook(answer.Id,false,false,f.Part.DraftRevision).October;
            return $"{name}案修订稿 {totals.Proposed/10000m:0.####} 万，民生缺口 {totals.Gap/10000m:0.####} 万";
        }
        if(scene.Id=="budgetPlan" && answer.Id=="divide")
            return $"安置 {f.Part.ReliefThousands*1000:#,##0}，修缮 {(20-f.Part.ReliefThousands)*1000:#,##0} 洛朗。可先拖动分项表";
        if(scene.Id=="coal")
        {
            var terms=WinterMarket.Evaluate(f.Trade with {Coal=answer.Id});
            int late=terms.ArrivalDay-f.Market.ArrivalDay;
            if(answer.Id=="rail")return "政治点 −4。改拨原有订单，"+(late==0?"余热节煤，煤运不误期":$"煤晚约 {late} 日");
            if(answer.Id=="wait")
            {
                // 九月只预告。按十月应急检查日的同一套供煤规则判断，不能用九月的活动状态。
                var check=WinterMarket.Evaluate(f.Trade with {Coal=answer.Id,Day=Days(1001),DayMinute=0});
                return $"不花政治点。煤晚约 {late} 日"+(check.Emergency?"，十月可能接管国策":"，余热节煤");
            }
        }
        return Text(answer.Note,f);
    }
    internal static string Receipt(WinterFacts f,SceneSpec scene,ReplySpec chosen)
    {
        var note=Text(chosen.Receipt,f);
        if(scene.Id=="budgetPlan" && chosen.Id=="divide")
            return $"安置 {f.Payments.NextRelief:#,##0}，邮运修缮 {f.Payments.NextWorks:#,##0} 洛朗。"+note;
        if(scene.Id!="tax" || f.Tax is not { Revision:>0 } terms)return note;
        return $"修订稿预计上缴 {terms.October.Proposed/10000m:0.####} 万。"+note;
    }
}

public sealed partial class WinterSession
{
    // 拟稿也进入精确存档。核定前不披露年底实收，草案修改本身不签批也不收款。
    public bool Amend(string plan,int changes)
    {
        if(Active is not {Role:Role.Oswin,Pending:"tax"} ch || plan is not ("old" or "a" or "b") ||
            changes is <0 or >15 || plan=="old" && changes!=0)return false;
        Set(ch with { DraftPlan=plan,DraftRevision=changes });
        return true;
    }
    public bool AllocateWinterBudget(int thousands)
    {
        if(Active is not {Role:Role.Oswin,Pending:"budgetPlan"} ch || thousands is <1 or >19 ||
            Facts(ch).Mode!="full")return false;
        if(ch.ReliefThousands!=thousands)Set(ch with {ReliefThousands=thousands});
        return true;
    }
    public PaymentView? Ledger()
    {
        var c=Active??_save.Finished.FirstOrDefault(x=>x.Role==Role.Oswin);
        if(c?.Role!=Role.Oswin)return null;
        var facts=Facts(c);
        return facts.Crown.Bank ? facts.Payments:null;
    }
    public FiscalSheet? Fiscal(bool closing=false)
    {
        var ch=Active ?? _save.Finished.FirstOrDefault(c=>c.Role==Role.Oswin);
        if(ch==null || ch.Role!=Role.Oswin || ch.Minute<At(1001,10))return null;
        var f=Facts(ch);
        bool final=closing && ch.Minute>=At(10101);
        var table=f.Tax??WinterMarket.TaxBook(ch.DraftPlan,false,false,ch.DraftRevision);
        var data=final?table.Closing:table.October;
        var additional=f.Payments.NextRelief+f.Payments.NextWorks;
        var text=table.Terms;
        TaxReview? reference=null;
        if(final && table.Plan!="old" && !table.Effective)
        {
            reference=data;
            data=WinterMarket.TaxBook("old",false,false).Closing;
            text="送审条款仅供对照    /    "+table.Terms;
        }
        if(additional>0)text+="   1029 年度机动 2 万"+(!f.Payments.BudgetApproved?"，拟列。":ch.Minute>=At(10101)?"，已生效。":"，已获批。");
        return new(table.Plan,table.Revision,ch.Pending=="tax",final,text,f.Crown.TaxStage,
            data with { BudgetExpense=data.BudgetExpense+additional }){Unadopted=reference};
    }
}
