using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

internal static partial class WinterReading
{
    private static IEnumerable<DetailPage> Sections(WinterFacts f)
    {
        var (part, n, m, o) = (f.Part, f.Crown, f.Market, f.Office);
        switch (part.Role)
        {
            case Role.Oswin:
                yield return new("tree","国策树",[
                    new("授权主持政务", "把中央政务会议交由伊蕾娜主持。敕令生效后减压、开启次槽。", n.Authorized ? "已完成" : "开局"),
                    new(n.FrozenFirst!=null?"临时槽  ·  全速":"首要槽  ·  全速",!f.Has("priority") && n.Authorized ? "等候安排" : n.First, "Ⅰ"),
                    new(n.FrozenFirst!=null?"原两槽  ·  冻结":"次要槽  ·  半速", n.FrozenFirst!=null?"停计原槽日耗，危机结束后按原进度恢复。":!f.Has("priority") && n.Authorized ? "等候安排" : n.Second, "Ⅱ"),
                    new("兴建帝国  /  流动的财富", $"工务部{(n.Works ? "已成立" : "待办")}，帝国银行{(n.Bank ? "已成立" : "待办")}。两项必须在黄金年代前办妥。"),
                    new("黄金年代", n.Golden ? f.Franchise.Description : "齐备后进入为期十四日的国策。", n.Golden ? "已完成" : "未完成"),
                    new("监察与研究院", (n.Inspector ? "有常设监察机关。":"由主管部门核查。") + (n.Academy ? "研究院已成立。" : "研究院尚未开放。")),
                    new("奥斯温陛下，诺岚的未来", "使诸城在和平与繁荣中迎接下一个十年。需完成长期发展计划。", "远景")]);
                yield return new("works","决议",[
                    new("白榆粮食仓场", !f.Has("yard") ? "九月一日收取地方提案。已批建设额度两万，仍须确认现金、授信和地方配套。" :
                        !f.Working ? "本冬维持原状。" : f.Yard.Complete ? "工程已经验收。仓场的临时限行解除。" :
                        "已受理，施工中。工程由工务部自动派工。",f.Working ? "地方建设":"白榆"),
                    new("工程专款", $"本笔可用现款 {Unit(f.Yard.Balance)}。已提借款 {Unit(f.Yard.Debt)}。地方余款 {Unit(f.Yard.Local)}。", "单笔"),
                    new("货站", $"每日运量 {Amount(f.Yard.Throughput)} 单位。扩建以来累计 {Amount(f.Yard.Freight)} 单位。"),
                    new("调度记录", f["route"] switch { "reroute" => "车队绕行。", "stagger" => "分时放行。", _ => "未收到临时调度令。" }),
                    new("帝国研究院", !n.Academy ? "须成立研究院。" : !f.Has("study") ? "两科各一专席。白榆只有一组人来试办。" :
                        $"{(f.Is("study","audit") ? "交叉核册法" : f.Is("study","tools") ? "木作夹具" : "炉膛余热")}，累计支出 {Unit(m.ResearchCost)}。",f.AtLeast(801)?"已结题":"科研")]);
                if(n.Academy)
                {
                    string title=f["study"] switch{"tools"=>"木作夹具","audit"=>"交叉核册法","heat"=>"炉膛余热",_=>"待拟订冬季课题"};
                    string effect=f["study"] switch{
                        "tools"=>"木作生产率提高 25%，同额订单能做完得更快，所需工日减少。",
                        "heat"=>"冬运用煤需求减少，延误最多缩短三天。",
                        "audit"=>"交叉核册提速 20%。结题本身不产生一份证词。",
                        _=>"三项备选。批准以后才能开支。"};
                    yield return new("science","研究院",[
                        new("帝国研究院","兄妹各主持一席。自然、社会各一专席。白榆试办组本期跟一个课题，另一席照常研究。","两席"),
                        new(title, f.Has("study") ? $"五月开题，预计八月一日结题。已支 {Unit(m.ResearchCost)}。" : "五月一日择一立项，历时三个月。",f.AtLeast(801)?"已结题":f.Has("study")?"在研":"待选"),
                        new("经费","白榆课题每月一千二百洛朗，按时间计取。不足部分列待补，研究照常推进。"),
                        new("成果",effect,f.AtLeast(801)?"已应用":"预计")]);
                }
                var assembly = new List<PanelLine>{
                    new("中央议会","四十六人在任，本案全体到会时普通开议门槛二十四。", "46 席"),
                    new("常会议程",$"本月剩余 {n.AgendaLeft} / 5 点。年度预算占三点，冬赈追加两点，御前退回案优先占一点。"),
                    new("冬赈追加案",Ballot(f)),
                    new("政治承诺",f["deal"] switch {
                        "open" => n.PromiseInfo,
                        "favor" => "承运便利的许诺只留御前。不可凭一张订单断定私下交换。",
                        "talk" => Field("talk",f), _ => "本案暂无确认承诺。" }),
                    new("国家精神", n.Spirit + "。皇室日常开支依旧制办理，不另扣本案预算。")};
                if(f.Has("reform"))assembly.Add(new("选举资格",f.Franchise.Description));
                if(n.PenaltyInfo.Length>0)assembly.Add(new("交涉成本",n.PenaltyInfo));
                if (n.Prestige < 100) assembly.Add(new("退回记录","邮运账目公开案耗威望五点。" +
                    (f.Is("reviewSeal","return") ? "追加案两次退回另耗十五点。" : f.Seal=="return" ? "追加案另耗五点。重审沿用已谈妥的支持。" : "")));
                yield return new("vote","议会",assembly.ToArray());
                if (n.Bank)
                {
                    var lines = new List<PanelLine>{
                        new("帝国银行",Managed(f) + "。地方上缴累计实收 " + Unit(m.PaidTax) + "。", "国库"),
                        new("首年财政", "原批准经常预算八百万洛朗。仓场使用其中的建设额度，专款可用数与全国财政分列。"),
                        new("地方上缴",f.AtLeast(10101) ? Field("taxClose",f) : part.Minute>=At(1001,10) ?
                            $"当前方案的十月预计应缴合计 {Unit(m.ForecastTax)}。点各城可查。年末尚待决算。" : "各地依上年实收核定，二、五、八、十一月缴付。"),
                        new("预算与利率",f.Has("budgetPlan") ? $"1029 年度安置 {f.Payments.NextRelief:#,##0}，邮运修缮 {f.Payments.NextWorks:#,##0} 洛朗。"  : f.Mode == "auto" ? "年度预算由系统编制并依法送审。" : "来年安排待议。"),
                    };
                    if(part.Minute>=At(1001,10)) lines.Add(new("税案进度",n.TaxStage));
                    if(f.Mode=="full" && f.Has("interest")) lines.Add(new("新贷报价",f.Is("interest","ease")?"政策参考年率 2.5%，一年期中央新贷 3.5%。":"政策参考年率 3%，一年期中央新贷 4%。"));
                    if(f.AtLeast(1001)) lines.Add(new("冬运", Field("impact",f)));
                    if(f.Tax!=null)lines.Add(new("草案的民生承诺",Field("balanceRisk",f)));
                    if(f.AtLeast(1017)) lines.Add(new("工场汇总",Field("wages",f)+"未收到个人班簿。"));
                    if(part.Reports.Take(part.DeliveredReports).Any(r=>Date(r.At).Month==11))
                        lines.Add(new("十一月实际产出",ProductionReport(f,11)));
                    lines.AddRange(Accounts(f));
                    yield return new("money","经济",lines.ToArray());
                }
                break;
            case Role.Ilena:
                yield return new("tree","行政树",o.Nodes.Select(x => new PanelLine(x.Split('·')[^1].Trim(),
                    x.Contains("指令") ? "到期自动办理，签发免费。补正和实际发放分别核对。" :
                    x.Contains("核") || x.Contains("清查") ? "部门独立承办，不重复占用主持槽。" :
                    "主持依据来自敕令，新增支出须有相应预算授权。", x.Split('·')[0].Trim()))
                    .Append(new("御座之侧","陪哥哥把诸城托付给我们的事情办完。", "远景")).ToArray());
                yield return new("meeting","政务会议",[
                    new("主持席",o.Chair?"可以协调已获授权的事务。各部不投票，不扣议会议程。":"待御前敕令。可办理受托事项。"),
                    new("办理进度",$"内务部{o.Interior}，白榆{o.City}。"+Field("research",f)),
                    new("第十日", o.InstructionDays<0?"尚未签发临时安置指令。":o.Cleared ? Field("orderDone",f) : $"尚余 {o.InstructionDays} 日，到期自动办结。"),
                    new("调卷与批复",f.AtLeast(1101)?Warrant(f):"尚无呈件。"),
                    new("限期和日常誊写",f.Has("petition")?DispatchRecord(f):"尚未受理，不起算时限。"),
                    new("信任与分工",$"御前 {o.Crown}，议会 {o.House}，各部 {o.Ministries}。行政依赖 {o.Reliance}，独立记录。"+
                        (o.MonthlyRecognition?"十月交办工程验收后维持通行，御前月评 +1。":""))]);
                yield return new("probe","核查",[
                    new("原始清册",f.AtLeast(1101) ? "上期 950 户领 900 户，本期 800 户全部签收。":"本期清册尚未送到。"),
                    new("独立复核",Relief(f)),
                    new("仓场",f.AtLeast(1101) ? Field("arrival",f) : "尚未收到冬货安排。"),
                    new("款项", TransferRecord(f)+$"补发到户 {Unit(o.Reissued)}。"),
                    new("证据与处置",Field("finding",f)), new("机关", n.Inspector ? "监察建制已生效，查办限于基础职权。" : "由主管部门按现有权限复查。")]);
                break;
            case Role.Karla:
                yield return new("press","印务",[
                    new("工场来信",f.Has("visit") ? Work(f) : "先核实来信，未见过的人不能替他们作证。"),
                    new("印务账", Field("organise",f)),new("证词去向",f.Workers ? "按另行同意交给核查组，不刊姓名。" : "尚无对外转交的具名记录。"),
                    new("白榆联络","能联系到的工友与读者分别计。发行量不直接等于组织人数、选票或中央席位。")]);
                break;
            case Role.Celestin:
                yield return new("client","委托",[
                    new("当事人意愿",!f.Has("retainer") ? "先问来访人，不能提前替人决定。" : Receipts(f)),
                    new("查访",f.Has("directory") ? "只核过公开手续，未向第三人打听。" : f.Has("proof") ? f.Is("proof","union") ? "工会已核实际住处。" : "已与邻居核对。" : "尚未查访。"),
                    new("用途",f.Is("consent","private") ? "仅限住址补登。无权公开身份。" : "未获书面使用同意。"),
                    new("回访",!f.Has("return") ? "等候约定。" : f.Is("return","post") ? "书信回访。" : "按约当面见到。")]);
                break;
            default:
                yield return new("purse","家宅",[
                    new("个人纸封",Field("purse",f)),new("外出",f.Has("shop") || f.Has("records") || f.Is("errand","mend") ? Art(f) : "留意裁缝店与留声匣的唱针。"),
                    new("午后",f.Tea ? "和路易泽约定取包裹。" : "闲暇由自己支配。"),
                    new("娱乐室",f.Has("dance") ? Field("personalEnd",f) : "有一张唱片，想从头听到尾。")]);
                break;
        }
    }
}
