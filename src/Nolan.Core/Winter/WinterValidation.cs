using System.Collections.Immutable;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

public sealed partial class WinterSession
{
    // 对每个已经越过的节点核对前置。只使用本篇当时已经确定的东西，不能用加载后的新随机数补写决定。
    private static void CheckJournal(Chapter ch,ImmutableArray<SceneSpec> story)
    {
        var orders=ch.Orders.ToDictionary(x=>x.Scene,x=>x.Choice);
        string Get(string id)=>orders.GetValueOrDefault(id)??"";
        string mode=Get("earlyBank")!=""?Get("earlyBank"):Get("bank");
        bool working=Get("yard") is "deputy" or "self";
        if (ch.ReliefThousands is <1 or >19 || (ch.ReliefThousands!=10 || Get("budgetPlan")=="divide") &&
            (ch.Role!=Role.Oswin || ch.Minute<At(1022,9) || mode!="full" || Get("downgrade")!="keep"))
            throw new InvalidDataException("来年机动款分配与经办权限不符。");
        bool late=Get("agenda")=="budget";
        bool yes=Get("deal") is "open" or "favor" || ch.Orders.Any(x=>x.Scene=="deal" && x.Won);
        for(int i=0;i<ch.Index;i++)
        {
            var id=story[i].Id;
            bool? required=id switch
            {
                "earlyBank"=>Get("priority")=="bank",
                "bank"=>Get("priority")!="bank",
                "budgetPlan"=>(Get("downgrade") is "assisted" or "auto"?Get("downgrade"):mode) is "full" or "assisted",
                "interest"=>mode=="full" && Get("downgrade")=="keep",
                "downgrade"=>mode is "full" or "assisted",
                "route" or "panic" or "refer"=>null,
                "shift"=>working,
                "taxSupport" or "taxVote"=>Get("tax") is "a" or "b",
                "vote"=>yes && !late,
                "vote2"=>yes && late,
                "seal"=>Get("vote")=="yes",
                "seal2"=>Get("vote2")=="yes",
                "reviewVote"=>Get("seal")=="return",
                "reviewSeal"=>Get("reviewVote")=="yes",
                "copies"=>Get("travel") is "post" or "rush" or "loan",
                "testimony"=>Get("visit")=="ledger",
                "proof" or "consent"=>Get("retainer")=="signed",
                "directory" or "directions"=>Get("retainer")=="oral",
                "file"=>Get("retainer")=="signed" && Get("consent")=="private",
                "alternate"=>Get("retainer")!="signed" || Get("consent")!="private",
                "shop"=>Get("errand")=="tailor",
                "records"=>Get("errand")=="records",
                _=>true
            };
            if(required.HasValue && orders.ContainsKey(id)!=required.Value)
                throw new InvalidDataException("已存节点和选择不符。"+id);
        }
        if(Get("invitation")=="yes" && Get("afternoon")=="walk" || Get("release")=="sign" && Get("visit")!="ledger" ||
           Get("refer")!="" && Get("response")!="refer" || Get("route")!="" && (!working || ch.YardRoll==null) ||
           Get("downgrade")=="assisted" && mode!="full")
            throw new InvalidDataException("存在相互冲突的决定。");
        int expected=0;
        for (int m=NextMonth(At(story[0].On));m<=ch.Minute;m=NextMonth(m))
        {
            if(!ch.Reports.Any(x=>x.At==m-1 && !x.Addendum && !x.Annual))throw new InvalidDataException("月报缺失。");
            expected++;
            if(Date(m).Month==1)
            {
                if(!ch.Reports.Any(x=>x.At==m-1 && x.Annual && !x.Addendum))throw new InvalidDataException("年报缺失。");
                expected++;
            }
        }
        foreach(var signed in ch.Orders.Where(o=>o.Scene is "supplement" or "correction"))
        {
            if(!ch.Reports.Any(x=>x.At==signed.At && x.Addendum && !x.Annual))
                throw new InvalidDataException("附报缺失。");
            expected++;
        }
        if(ch.Reports.Length!=expected || ch.DeliveredReports<expected &&
            (ch.Pending!=null || ch.Minute%Day!=0 || Date(ch.Minute).Day!=1 ||
             ch.Reports.Skip(ch.DeliveredReports).Any(r=>r.At!=ch.Minute-1)))
            throw new InvalidDataException("送达记录不符。");
    }
}
