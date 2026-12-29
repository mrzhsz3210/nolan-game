using System.Globalization;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Linked.Desk;

internal sealed record Dispatch(string Person, string Office, string Stamp, string Source,
    string Heading, string[] Paragraphs, string Next, string Boundary, bool Attached = false);

/// <summary>每份来报都从截至当月的记录生成。只给文本，不附带整张研究账。</summary>
internal static class Voices
{
    private static string Cash(decimal money) => money.ToString("N2", CultureInfo.InvariantCulture) + " 洛朗";
    private static string Qty(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string C(int t) => $"{1028+(t-1)/12} 年 {(t-1)%12+1} 月";

    public static Dispatch Read(History run, int month, int role, bool evidence)
    {
        var now = run.At(month);
        string date = C(month);
        var c = now.Civic;
        bool winter = month is 11 or 12;
        bool autumn = month is >= 20 and <= 22;
        var lines = new List<string>();
        switch (role)
        {
            case 1:
            {
                string heading = "两地市库呈报";
                if (month == 11)
                {
                    heading = "白榆的冬赈批复";
                    lines.Add(c.Approved == 0 ? "本月未批冬赈现金，保留这笔专款。" :
                        $"冬赈批准 {Cash(c.Approved)}，财政已拨 {Cash(c.AidSent)}。收款人的签收簿尚未送抵御前。");
                    lines.Add(c.FreightCost > 0 ? $"另批磨坊临工组备用粮路。本月运费实付 {Cash(c.FreightCost)}。" :
                        "本月照常路调粮，没有动用备用运费。");
                }
                if (month > 1)
                {
                    var prior = run.At(month-1);
                    lines.Add($"上月实际征收入库，白榆 {Cash(prior.Elm.Settlement.LocalRevenue)}，铎林 {Cash(prior.Forge.Settlement.LocalRevenue)}。地方留存与中央实收分列。");
                    if (month == 21)
                    {
                        heading = "铎林上月的产出";
                        lines.Add($"据工商部汇总，铎林机械业临工上月人均做了 {Qty(prior.Forge.Output.Input.Workdays/prior.Forge.Output.Input.Roster.Workers)} 班。减班和停工重合的部分已扣除。");
                    }
                }
                else lines.Add("新预算已经生效。两地依各自税源开账，首份月报下月送达。");
                if (month is 12 or 13)
                {
                    var prev = run.At(month-1).Civic;
                    lines.Add($"上月财政送达白榆的冬赈现金为 {Cash(prev.AidArrived)}。具体领取进展须另行查报。");
                }
                return new("奥斯温","御前",date, "财政部来报 · 当月批款与上月汇总", heading, [..lines],
                    winter ? "可要求财政部核对收讫日期。追加支出仍需合法的预算来源。" : "可要求工商部核对产出与用工变化，再决定是否需要政策干预。",
                    "来报没有家庭购物小票、工会内账或未公开的个人名单。");
            }
            case 2:
            {
                string title = "地方报表的去向";
                if (winter || month==13)
                {
                    title = "白榆冬赈的拨款与签领";
                    lines.Add($"本月拨出 {Cash(c.AidSent)}，白榆收到 {Cash(c.AidArrived)}。月底仍在途 {Cash(c.End.AidTransit)}。");
                    if (c.AidArrived>0)
                        lines.Add("市府已确认收到这笔款。领款清册尚未附来，暂不能断定谁已领到。");
                    else if (c.End.AidTransit>0)
                        lines.Add("款项仍在路上，尚未收到市府的到站凭据。");
                    else if (month == 11)
                        lines.Add("本月没有拨出冬赈现金，地方无须就这笔款交回签领凭据。");
                    else
                        lines.Add("本月没有新增的到站款项。");
                    if (month>11)
                    {
                        var delivered = run.At(month-1).Civic;
                        if (delivered.AidArrived>0 || delivered.End.Unclaimed>0)
                            lines.Add($"上月的清册现已送到。上月实领 {Cash(delivered.Elm.Relief.Total)}，上月底到站待领 {Cash(delivered.End.Unclaimed)}。具体个案须另核凭据。");
                        else if (delivered.End.AidTransit>0)
                            lines.Add("上月末款项还未到站，当月没有可供签领的现金。");
                    }
                }
                else if (month is 21 or 22)
                {
                    title = "请把应付和实付分开";
                    var last = run.At(month-1).Forge;
                    lines.Add($"铎林上月工资汇总已送达。机械业临工当期应付 {Cash(last.Output.Earned)}，实际支付含补旧欠共 {Cash(last.Output.Input.CashPay)}。");
                    lines.Add(last.Settlement.End.Payable>0
                        ? $"上月末仍欠工钱 {Cash(last.Settlement.End.Payable)}。是否已经补发，要等下一份收讫凭据。"
                        : last.Output.ArrearsPaid>0
                        ? $"上月补发旧欠 {Cash(last.Output.ArrearsPaid)}，截至上月底已结清。"
                        : "上月工钱已经付清，月底没有未付的工资。");
                }
                else if (month==1)
                    return new("伊蕾娜","受托查访",date,"两城试办的委托","敕令以前",
                        ["先查访铎林与维廷根的义务教育试办，依既有职务呈报意见。"],
                        "可以向陛下呈报调查所见。","此时尚未取得主持中央政务会议的权限。");
                else if (month==2)
                    lines.Add("本月末回看，首次敕令已经生效。自生效时起，方可主持中央政务会议，接续两城试办。");
                else lines.Add("照常汇总各部门送来的月报。受托事项依授权执行，各地名册按收到的材料核对。");
                return new("伊蕾娜","政务会议",date, "地方行政来文 · 清册迟一期",title,[..lines],
                    autumn ? "可要求核对班簿和发薪凭证。工资协议仍由当事各方履行。" : "可退回缺件的清册，要求补报。追加预算另行呈请。",
                    "这里只提供收讫和核查汇总，未移交逐户资料，也没有工会内部表决。");
            }
            case 3:
            {
                string heading = "工友来信";
                if (autumn)
                {
                    var stop = run.At(20);
                    var f = stop.Forge;
                    var p = run.Scenario.Policy;
                    heading = month==20 ? "机械工场送来的班簿" : "铎林的追款回信";
                    lines.Add($"八月班簿记载，原来减排 {p.Cut} 班，另有 {p.Strike} 班停工，其中 {stop.Civic.OverlapDays} 班重合。每人实际少上 {stop.Civic.Forge.OffDays} 班。");
                    lines.Add($"铎林工会自行安排的本地互助已发 {Cash(stop.Civic.Forge.Mutual.Total)}。"+
                        (stop.Civic.UnionSent > 0 ? $"白榆工会同意并汇出 {Cash(stop.Civic.UnionSent)}。" :
                        p.Strike==0 ? "未发生本次停工，不动用跨城援助。" : "本次没有白榆工会的实际汇款。"));
                    if (month==20)
                    {
                        lines.Add($"工资簿记有延发款 {Cash(f.Output.Deferred)}。"+
                            (p.Pact ? "双方签订了新约，从九月起调整班价。" : "双方没有另签班价调整协议。"));
                    }
                    else
                    {
                        var sept = run.At(21);
                        lines.Add(sept.Civic.UnionArrived>0
                            ? $"九月收到白榆汇款 {Cash(sept.Civic.UnionArrived)}，转给家庭 {Cash(sept.Civic.Forge.Mutual.Total)}。"
                            : "九月没有白榆的援款到账。");
                        lines.Add($"九月起适用的班价为原标准的 {Qty(100 * sept.Civic.Forge.WageFactor)}%。"+
                            (sept.Forge.Output.ArrearsPaid>0 ? $"企业另按原额补发旧欠 {Cash(sept.Forge.Output.ArrearsPaid)}。" : "八月的工钱当月已经结清。"));
                    }
                }
                else if (winter)
                    lines.Add("白榆寄来的信说，有人排到了铺门口，轮到自己时粮食却已售尽。没有领款簿，不能把来信人数写成全城的短缺人数。");
                else lines.Add("这一期没有新的专项委托。地方工会按自己的会章办理日常事务。");
                return new("卡拉","工人组织",date, autumn ? "已获授权的班簿与工会回执" : "通信与地方报告",
                    heading,[..lines],"可以建议协调援助、询问执行进度。地方工会自行决定是否出资。",
                    "参加行动、少上工班与实际受援分别核对。没有家庭消费凭证，不能推断个人积蓄。");
            }
            case 4:
            {
                if (month<7)
                    return new("温特","前史",date,"经历回看","尚未接手这一篇",
                        [month<4 ? "这个月尚未赴任，没有本职收件可供查阅。" : "四月五日赴事务所任职。这段经历留在前史，本月没有开放案件办理。"],
                        "七月十八日从新家登记开始。", "登记前沿用姓氏。回看不产生委托。");
                bool attached = evidence && month >= 11 && month <= 13;
                if (attached)
                {
                    var mill=run.At(11).Elm;
                    var t=mill.Homes.Heavy.Bill;
                    lines.Add("一户磨坊临工自愿出示十一月的班条，只同意私下核对。当事人没有授权向报社或其他家庭转述。");
                    lines.Add("按班条核对，十一月原定的工班中撤去了四班。"+(t.Credit>0 ?
                        "当事人另出示赊购字据，欠的是货钱，还要另查后来怎样偿还。" :
                        t.Gap>0 ? "当事人说明有些东西当月没有买齐。还差多少工钱，须另查凭据。" :
                        "现有材料不能据此认定拖欠工资或需要代为追索。"));
                    lines.Add("这是另设的匿名查访情境，只有陈述和所示凭据，不从整组均值推算这一户的金额。");
                }
                else lines.Add("当前没有收到相关的私人委托。即使这一带有生活困难，也不能仅凭市内统计知道哪些人愿意求助。");
                return new("温特","事务所",date,attached?"当事人自述 · 仅准私下核对":"事务所收件簿",
                    attached?"一张班条的授权范围":"来访与委托",[..lines],
                    attached?"可以询问本人是否愿意补交材料。代办、公开和代理交涉仍需分别取得同意。":"可以了解公开办事办法。案卷须由当事人实际提供。",
                    "没有逐户名册，私下核对不自动生成正式个案，也不产生第二笔援助。",attached);
            }
            case 5:
            {
                if (month<7)
                    return new("没药","前史",date,"经历回看","尚未接手这一篇",
                        ["此时尚未搬入白榆新家，没有这家铺子的购物记录。"],
                        "七月十八日从上门登记开始。", "回看不产生额外开支。");
                // 独立的柜前观察试题。只消费价格与可得率，不把示例购买追加进全城。
                var i=now.Elm.Output.Input;
                decimal desired=Post(9*i.Indices[0]/100);
                // 没药按普通柜台试买，磨坊专项增加的现货不进入这户。
                decimal shelf=Post(desired*(1-now.Elm.City.FoodLoss));
                decimal buy=Math.Min(9,shelf);
                lines.Add($"假设带着 9 洛朗去白榆常去的铺子，按今天标价，原来的一篮食物需 {Cash(desired)}。");
                lines.Add($"柜台能分到这户的食物只值 {Cash(shelf)}。最多能用掉 {Cash(buy)}，还剩 {Cash(9-buy)}。"+
                    (shelf<desired?"剩下的钱买不到已经售空的部分。":"当日供应足够，买多少还得看手里的钱。"));
                return new("没药","温特家",date,"自带的钱与柜前见闻 · 独立试买","这一篮食物",[..lines],
                    "可以把短缺的一项记下来，改天再问。试买只用来比较柜台处境，不在全城重复入账。",
                    "看不到事务所来访者、工人赊账、政府清册或其他家庭的存款。");
            }
            default: throw new ArgumentOutOfRangeException(nameof(role));
        }
    }
}
