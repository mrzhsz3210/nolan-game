using Nolan.Core.Decisions;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

public sealed record PlanTile(string Title,string State,string Detail,int Column,int Row,
    string[] From,string[] Sources,bool Current,Reading? Paper);
public sealed record PlanBoard(PlanTile[] Tiles,string[] Slots,string Caption);

public sealed partial class WinterSession
{
    public PlanBoard? Planning(Role viewer)
    {
        if(viewer>Role.Ilena || Active!=null && viewer!=Active.Role)return null;
        var chapter=Active??_save.Finished.FirstOrDefault(c=>c.Role==viewer);
        return chapter==null?null:WinterReading.Plan(Facts(chapter));
    }
}

internal static partial class WinterReading
{
    internal static PlanBoard Plan(WinterFacts f)
    {
        var part=f.Part;
        var n=f.Crown;
        var o=f.Office;
        var board=new List<PlanTile>();
        var prior=f.Pack.Person(part.Role).Past;
        void Add(int col,int row,string title,string status,string text,string[] from,params string[] links)
        {
            bool pending=part.Pending!=null&&links.Contains(part.Pending);
            var record=part.Orders.LastOrDefault(x=>links.Contains(x.Scene))?.Record;
            var frozen=n.FrozenFirst?.Focus.Name==title?n.FrozenFirst:n.FrozenSecond?.Focus.Name==title?n.FrozenSecond:null;
            if(frozen!=null)
            {
                status="冻结";
                text=$"煤荒应急期间暂停，保留 {frozen.CompletedDays:0.##} / {frozen.Focus.WorkMinutes / Day} 日，未扣日耗。"+text;
            }
            board.Add(new(title,pending?"待答":status,text,col,row,from,links,pending,record));
        }
        if(part.Role==Role.Oswin)
        {
            string Stage(string id,bool done)=>done?"已成":
                n.First.StartsWith(id,StringComparison.Ordinal)?"首槽":n.Second.StartsWith(id,StringComparison.Ordinal)?"次槽":"待办";
            Add(0,0,"初次冬赈","前史",prior,[]);
            Add(1,0,"授权主持政务",n.Authorized?"已成":f.Has("decree")?"办理":"待办",
                "7 日。颁发敕令，伊蕾娜取得主持权。皇帝压力下降 56，此后可并行办理两项国策。",["初次冬赈"],"decree");
            Add(0,1,"成立工务部",Stage("成立工务部",n.Works),
                "28 日。敕令生效后可与帝国银行同时办理。负责将已准工程交给具备材料和人手的承建者。",["授权主持政务"],"priority");
            Add(2,1,"流动的财富",Stage("流动的财富",n.Bank),
                "21 日。开设帝国银行后才可选择金融管理方式。新机构承接旧账，既有本金与利息照约继续。",["授权主持政务"],"priority","earlyBank","bank");
            Add(1,2,"黄金年代",Stage("黄金年代",n.Golden),
                "14 日。工务部和银行均成立后启动。城市开始扩展，新增订单怎样分给工人，由当地用工安排决定。",["成立工务部","流动的财富"],"reform");
            Add(0,3,"设立监察机关",n.Inspector?"已成":f.Is("reform","lab")?"暂缓":Stage("设立监察机关",false),
                "21 日。先设监察，研究院在次槽运行。若集中筹办研究院，今冬案件仍由主管部门依法查处。",["黄金年代"],"reform");
            Add(1,3,"开办研究院",Stage("开办研究院",n.Academy),
                "28 日。自然、社会各一席。两席由兄妹分任主持。白榆派一组试办人员，所选课题三个月结题。",["黄金年代"],"reform","study");
            if(part.Minute>=At(305,9) && f.Has("reform"))
                Add(2,3,"选举权改革",f.Franchise.Effective?"生效":f.Franchise.Passed?"待行":f.Is("franchise","old")?"暂缓":f.Has("franchise")?"呈案":"可议",
                    f.Franchise.Description,["黄金年代"],"franchise");
            Add(0,4,"冬运接济",Stage("冬运接济",f.AtLeast(f.Crisis?1103:1027)),
                "56 日。九月开办，首槽负责协调运煤和调车。经济危机可暂停原排期，恢复后承接已有进度。",["开办研究院"],"yard","route","coal");
            Add(1,4,"来岁仓储",Stage("来岁仓储",f.AtLeast(f.Crisis?1215:1208)),
                "70 日。初在次槽半速办理，冬运接济完成后带着已有进度升位，交工与追加冬赈各走自己的程序。",["开办研究院"],"yard");
            if(f.Crisis && f.AtLeast(1001))
                Add(2,4,"煤荒应急",f.AtLeast(1008)?"已成":"接管",
                    "7 日。由危机事件启用单槽接管，暂存两项常规工作。恢复后仍要等待货车抵达白榆。",[],"panic");
            Add(0,5,"冬季干线","长程","120 日。接续冬运。为二十城增辟全年可通行的干线。测线在先，施工另办。",["冬运接济"]);
            Add(1,5,"沿线储备","长程","90 日。接续仓储。按交通中断时可能滞留的人数备粮。测线在先，施工另办。",["来岁仓储"]);
            Add(1,6,"诺岚的未来","远景","奥斯温陛下，诺岚的未来。干线、储备竣工后再用 365 日，让二十城分享繁荣，缓解御前积案。",
                ["冬季干线","沿线储备"]);
            string primary=!f.Has("priority") && n.Authorized?"待安排":n.First;
            string second=!f.Has("priority") && n.Authorized?"待安排":n.Second;
            if(n.FrozenFirst!=null)return new(board.ToArray(),["临时槽    ·    全速",primary,"原两槽    ·    冻结","保留已有工日"],
                "原两槽暂停日耗。应急结束后从原进度接着办。");
            return new(board.ToArray(),["首槽    ·    全速",primary,"次槽    ·    半速",second],
                "国策依前置推进。完成首项时，次槽保留已有工日。");
        }

        Add(0,0,"铎林救济","前史",prior,[]);
        Add(1,0,"第一次主持",o.Chair?"已成":"待令","等待正式敕令。授权生效后可以主持会议、会商和调卷，新增支出仍须有预算。",["铎林救济"],"waitSeal","chair");
        Add(0,1,"两年清册",f.Has("prepare")?"已调":"待报","十一月收件。常务会议将原册转内务部，遇有缺页可另呈请调取底簿。",["第一次主持"],"prepare");
        var dispatch=f.Courier;
        string travel=dispatch.Delivered!=null?"已到":dispatch.Paid!=null?"已发":dispatch.Result==DecisionOutcome.Failure?"逾期":
            dispatch.Status==HistoryRules.Resolution.Denied?"未准":dispatch.Status==HistoryRules.Resolution.Deferred?"暂缓":
            f.Is("travel","skip")?"未调":dispatch.Accepted?"限期":f.Has("petition")?"未接":"可选";
        Add(1,1,"限期调卷",travel,
            f.Has("petition")?Warrant(f)+DispatchRecord(f):"内务部可以在批复前预备呈件，答应后才计时。车费和补发共用机动现金，各有支出限额。",["第一次主持"],"petition","travel");
        Add(2,1,"誊本交接",dispatch.Copies>0?$"{dispatch.Copies} 册":dispatch.Started>0?"在誊":
                f.Is("copies","none")||f.Is("travel","skip")?"未开":f.Has("travel")?"候件":"在后",
            f.Has("copies")?DispatchRecord(f):"取得原件后可派人誊写。一天一册，交卷后休息一天。三册可使补发时增设核对席。",["限期调卷"],"copies");
        Add(1,2,"中央政务会议",o.Cleared?"办结":o.InstructionDays>=0?$"{o.InstructionDays} 日":"候会",
            o.Cleared?Field("orderDone",f):"十二月一日主持，次日释放主持席。所选指令另行办理十日。未接调卷也照常开会。",["两年清册"],"plan","expedite","correction");
        string Probe(string method)=>!f.Has("probe")?"择一":f.Is("probe",method)?o.Verified?"已核":"在办":"未选";
        Add(0,3,"入户复核",Probe("field"),"内务部办理，基础 14 日。逐户核对清册和签收材料，不能从漏领直接推定有人故意改册。",["中央政务会议"],"probe");
        Add(2,3,"清查款册",Probe("books"),"财政部办理，基础 19 日。对读旧册、补件与书面指令。发放时也须留出人手核对经办款。",["中央政务会议"],"probe");
        Add(1,4,"补正与发放",o.Missing==0?"领齐":f.Has("response")?"已议":"待报",
            f.Has("response")?Relief(f)+TransferRecord(f):"十二月二十五日听取地方意见。追加款、冬货、复核和补正均齐备才可补发。",["入户复核","清查款册"],"response");
        if(f.Is("response","refer"))
        {
            var agency=n.Inspector?"监察移送":"部门复查";
            Add(2,4,agency,o.ResponsibilityReviewed?"已办":"在办",Field("finding",f),
                ["补正与发放"],n.Inspector?["refer"]:Array.Empty<string>());
        }
        Add(1,5,"御座之侧","远景","接续各部协作与地方重建。筹备庆典 180 日，希望陪哥哥一起，把这一年的呈件全都办完。",["补正与发放"]);
        return new(board.ToArray(),["主持席",o.Chair?f.Has("plan") && !f.AtLeast(1202)?"会议占用":"可主持":"候敕令",
            "部门并办",f.Has("probe")?o.Verified?"复核已成":f.Is("probe","field")?"内务部入户":"财政部核册":o.Interior],
            o.InstructionDays>0?$"指令尚余 {o.InstructionDays} 日。部门办理不重复占主持席。":"部门办理不重复占主持席。实际工期取决于承办条件。");
    }
}
