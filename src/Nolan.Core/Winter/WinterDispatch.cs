using Nolan.Core.Decisions;
using static Nolan.Core.Winter.WinterTime;
using static Nolan.Core.Winter.HistoryRules;

namespace Nolan.Core.Winter;

public sealed record CourierView(Resolution Status, bool ByProxy, bool CanOrder, int? Signed, int? Paid,
    int? Delivered, bool Accepted, DecisionOutcome? Result, int Started, int Copies, int Clerks, int? NextShift,
    string Travel);

public sealed partial class WinterSession
{
    public CourierView? Dispatch()
    {
        var c=Active??_save.Finished.SingleOrDefault(c=>c.Role==Role.Ilena);
        if(c?.Role!=Role.Ilena || c.Minute<At(1101,8))return null;
        return Facts(c).Courier;
    }
}

internal static class WinterDispatch
{
    private static readonly DecisionKey Request=new("writ","elm-records"), Copy=new("transcribe","elm-records");
    private static readonly DecisionDefinition[] Jobs=[
        new("writ",At(1118,9)-At(1101,9),DecisionOutcome.Failure,[new("trace",7*Day)],DecisionKind.Deadline),
        new("transcribe",Day,DecisionOutcome.Success,[],DecisionKind.Routine, AllowAutomatic:true,
            Cooldown:new(Day),Limit:new("clerks",1))
    ];
    // 11 月可以先备文。出车的授权须看原件当天的效力，另有明确限制时沿用原决定。
    internal static CourierView Project(int now,string original,string petition,string requested,string mode,
        bool chair, bool deposited)
    {
        bool accepted=petition=="send" && now>=At(1101,9);
        bool available=chair && now>=At(1101);
        var status=now<At(1106,10)?Resolution.Unseen:original switch
        {
            "yes"=>Resolution.Approved,"later"=>Resolution.Deferred,"no"=>Resolution.Denied,
            "open"=>Resolution.Discussed,_=>Resolution.Unseen
        };
        var prior=new Authority(status,At(1101),status==Resolution.Approved?At(1106,10):null,null,null);
        bool proxy=available && accepted && now>=At(1112,10) && Inspect(prior,now,At(108)).ProxyMayDecide;
        if(proxy)prior=prior with{Decision=Resolution.Approved,SignedAt=At(1112,10)};
        bool can=available && Inspect(prior,now,At(108)).Pay;
        string travel=can && now>=At(1117,15) && requested is "post" or "rush" or "loan"?requested:"";
        int? paid=travel!="" && deposited && now>=At(1118)?At(1118):null;
        int arrival=At(travel=="post"?1120:1119,9);
        int? opened=paid!=null && now>=arrival ? arrival:null;
        int started=0;
        DecisionOutcome? result=null;
        int copies=0;
        int? next=null;
        if(accepted || mode is "once" or "repeat")
        {
            var jobs=new DecisionSession(Jobs,(key,minute)=>new("ilena",true,
                available && (key==Request || paid!=null && minute>=arrival && minute<At(1201) && started<4)),At(1101,9));
            if(accepted)
            {
                Ensure(jobs.Start(Request,"pet-1",DecisionStart.AcceptTask));
                if(paid is {} time)
                {
                    jobs.AdvanceTo(time);
                    Ensure(jobs.FinishEarly("pet-1",DecisionOutcome.Success));
                }
            }
            // 每天九时重新检查，不在尚未到件、正在抄写、冷却或用完四个班次时记账。
            if(opened!=null && mode is "once" or "repeat")
            {
                for(int tick=arrival;tick<=now && tick<At(1201);tick+=Day)
                {
                    jobs.AdvanceTo(tick);
                    if(jobs.Query(Copy)?.Block!=DecisionBlock.None)continue;
                    var op=jobs.Start(Copy,"copy-"+started,started==0 ? DecisionStart.Manual:DecisionStart.Automatic);
                    Ensure(op);started++;
                    if(mode=="once")break;
                }
                if(mode=="repeat" && started<4 && arrival+started*2*Day<At(1201))next=arrival+started*2*Day;
            }
            jobs.AdvanceTo(now);
            var items=jobs.Capture().Instances;
            copies=items.Values.Count(p=>p.Key==Copy && p.Outcome==DecisionOutcome.Success);
            if(accepted)result=items["pet-1"].Outcome;
        }
        return new(prior.Decision,proxy,can && now<At(1118) && requested=="",prior.SignedAt,paid,opened,accepted,
            result,started,copies,copies>=3?1:0,next,travel);
    }

    private static void Ensure(DecisionResult r)
    {
        if(r.Block!=DecisionBlock.None)throw new InvalidOperationException($"誊本委托受阻。{r.Block}");
    }
}

internal static partial class WinterReading
{
    private static string Warrant(WinterFacts f)
    {
        var c=f.Courier;
        return c.Status switch
        {
            HistoryRules.Resolution.Approved when c.ByProxy=>"补呈已于十一月十二日获准。奥斯温核过用途、限期与现款，签准至多二百四十洛朗。",
            HistoryRules.Resolution.Approved=>"十一月六日有御前原批，准用至多二百四十洛朗。价目和车次由内务部选定。",
            HistoryRules.Resolution.Denied=>"御前原件明示不准出车。这笔机动款不能动用。",
            HistoryRules.Resolution.Deferred=>"御前已定十二月十八日以前不办。十一月车次不在期限内。",
            _=>c.Accepted?"已具呈件，等待批复。":"还没有可据以动支的批复。"
        };
    }

    private static string DispatchRecord(WinterFacts f)
    {
        var c=f.Courier;
        var task=!c.Accepted ? "未接限期委托。" : c.Result switch
        {
            DecisionOutcome.Success=>"限期委托如期办妥。",
            DecisionOutcome.Failure=>"十八日未能出车，委托到期。",
            _=>"十八日九时前安排出车。"
        };
        if(c.Paid is null || c.Delivered is null)return task+(c.Paid!=null?"卷宗在途。":"");
        return task+$"誊本交回 {c.Copies} 册，耗 {c.Started} 点。"+
            (c.Clerks==1?"可多设一席，每日多核三户。":c.NextShift is {} tick?$"{Short(tick)}再核派工条件。":"");
    }

    private static string TransferRecord(WinterFacts f)
    {
        var money=f.Payments;
        return money.Transfer>0 ? $"市库实收 {Unit(money.Transfer)}。"+
            (money.Due>0?$"中央尚欠 {Unit(money.Due)}。不足一份的尾款暂留市库。":"") :
            money.Authorized>0 ? "已有额度，尚未收到追加款。" : "尚未收到追加款。";
    }

    private static IEnumerable<PanelLine> Accounts(WinterFacts f)
    {
        var pay=f.Payments;
        yield return new("白榆专项收支",$"中央期初 {Unit(pay.Opening)}，新借 {Unit(pay.Debt)}，已付 {Unit(pay.Paid)}，现款 {Unit(pay.Cash)}。","专项");
        yield return new("机动款",$"可用 {Unit(pay.Reserve)}，应付未付 {Unit(pay.Payable)}。科研、建设另有用途。");
        foreach(var row in pay.Entries.Reverse())
        {
            string party=row.Payer=="central"?"中央":row.Payer=="city"?"市库":"商行";
            yield return new(row.Title,row.Id=="grant-approval"?"支出限额两千洛朗。转款另记。":
                $"{party}实付 {Unit(row.Paid)}。"+(row.Borrowed>0?$"其中新借 {Unit(row.Borrowed)}。":"")+
                (row.Due>0?$"尚欠 {Unit(row.Due)}。":""),Short(row.Day*Day));
        }
        if(pay.Debt>0)yield return new("应计未付利息",$"中央至今应计 {Unit(pay.AccruedInterest)}。新贷利率只用于新合同，旧债照约计息。");
        if(pay.NextRelief+pay.NextWorks>0)
            yield return new("1029 年度机动安排",$"临时安置 {pay.NextRelief:#,##0}，邮运修缮 {pay.NextWorks:#,##0} 洛朗，"+
                (!pay.BudgetApproved?"尚待议决。":f.AtLeast(10101)?"已于本年元旦生效。":"已批，1029 年元旦生效。"));
    }
}
