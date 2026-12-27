using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter;

public sealed partial class WinterSession
{
    /// <summary>仅显示此刻此人能查到的状态与依据。原件须已由本篇当事人本人经办。</summary>
    public DetailPage? CurrentConditions() => Active == null ? null : WinterReading.Conditions(Facts(Active));
}

internal static partial class WinterReading
{
    internal static DetailPage Conditions(WinterFacts f)
    {
        var who = f.Part.Role;
        var person = f.Pack.Person(who);
        var rows = new List<PanelLine>();
        void Add(string name, string explanation, string source, params string[] scenes)
        {
            var paper = f.Part.Orders.LastOrDefault(a => !Offstage(a.Scene) && scenes.Contains(a.Scene));
            rows.Add(new(name, explanation, source, paper?.Record));
        }

        var n = f.Crown;
        var o = f.Office;
        string title;
        switch (who)
        {
            case Role.Oswin:
                title = "国家概览";
                var r = WinterPoliticsData.Rates;
                Add(n.Spirit, n.Golden
                    ? "工务部、帝国银行都已成立，两项国策汇合。此后还须看各地的生活。"
                    : n.Authorized ? "伊蕾娜可主持中央政务会议。国策第二槽已开，按一半进度推进。"
                    : "各部政务还要亲自过问。须待七日敕令走完，才能把一部分交给伊蕾娜。", n.Golden ? "两项国策" : n.Authorized ? "开年敕令" : "开局", n.Golden ? "priority" : "decree");
                var pressure=WinterPressure.Opening(n.Authorized,f.Is("yard","deputy")?1:0);
                Add($"政务压力   {n.Stress}   /   责任下限 {pressure.Floor}", $"起点 {r.InitialStress}。" +
                    (n.Authorized ? $"敕令生效已减 {r.MandateRelief}。" : "敕令尚未生效。") +
                    (f.Is("yard","deputy") ? $"仓场交办已减 {r.DelegationRelief}。" : "亲自督办不能减压。")+pressure.Hint,"御前分工","decree","yard");
                Add($"政治点   {Amount(n.Points)}", $"每日增加 {Amount(r.Growth)}，上限 {Amount(r.Cap)}。有任务在办时，主、次槽每日分别扣 {r.PrimaryCost}、{r.SecondaryCost}。","日常收支");
                Add("目前在办", $"主槽　{n.First}。次槽　{n.Second}。" +
                    (n.FrozenFirst != null || n.FrozenSecond != null ? "危机接管，原进度暂存。" : ""), "国策树","coal","priority","decree");
                Add($"皇权威望   {n.Prestige:0}", n.Prestige < 100 ? "退回法案要付威望。重审时保留议案原有的承诺与支持。"
                    : "尚无退回记录。平票裁决和正式签署分开办理。","御前裁决","seal","seal2","reviewSeal");
                if(n.Bank) Add("金融参与   /   "+Managed(f),"帝国银行成立后开放。可以交出更多日常事务，本篇不再调回较高一档。","帝国银行","bank","earlyBank","downgrade");
                if(f.Working) Add("白榆仓场", $"货站每日运量 {Amount(f.Yard.Throughput)} 单位。" +
                    (f.Yard.Complete ? "已验收，解除施工限行。" : "仍在施工，调度令影响每日运量。"), "建设决定","yard","route");
                if(f.Has("study") && f.AtLeast(801))
                    Add("研究院成果",f["study"] switch {
                        "audit" => "交叉核册法使核查提速 20%。个别住户仍须自行取证。",
                        "tools" => "木作生产率增加 25%。同一批订单需要的工日相应减少。",
                        _ => "炉膛余热能节省用煤。冬运延误最多缩短三天。"},"八月结题","study");
                if(f.Is("deal","open")) Add("复核的承诺", n.PromiseInfo,"第二十二席","deal");
                if(n.PenaltyInfo.Length>0)Add("交涉成本",n.PenaltyInfo,"履约记录");
                break;
            case Role.Ilena:
                title = "主持席与职权";
                Add(o.Chair ? "主持中央政务" : "尚待敕令",o.Chair ?
                    "可协调已获授权的事务。会议决议由主持人签发，各部会商不占议会议程。" :
                    "只办理原职和受托事项。御前正式授权后，才可主持中央政务会议。",o.Chair?"御前敕令":"开局");
                Add("三方信任",$"御前 {o.Crown}，议会 {o.House}，各部 {o.Ministries}。" +
                    (o.MonthlyRecognition?"十月交办的工程验收后通行，御前月评增加 1。":"三项分别记录，任何一项都不能代替另一项。"),"逐月评价");
                Add($"行政依赖   {o.Reliance}","由实际分工积累。主持政务、取得议会信任、获准新增支出各有各的依据。","分工记录");
                Add($"政治点   {(f.Is("expedite","yes") ? 22 : 25)-f.Courier.Started}",$"开局 25。誊写已开 {f.Courier.Started} 班，每班扣 1。" +
                    (f.Is("expedite","yes")?"催办已扣 3。":"签发指令本身免费。"),"秘书处","expedite","copies");
                if(f.AtLeast(1101))
                {
                    Add("调卷权限",Warrant(f),"御前批复","petition");
                    Add("承办机关",(n.Inspector?"监察机关已成立，限于基础职权。":"由主管部门负责。")+Field("research",f),"建制与研究","probe");
                }
                break;
            case Role.Karla:
                title = "印务与联络";
                Add($"活动经费   {Unit(f.PressFund)}",$"原有 22 洛朗。已支印费 {Unit(f.Copies*.025m)}，联络开销 {Unit(22-f.PressFund-f.Copies*.025m)}。","印务账","print","network");
                Add($"工友联络   {f.Contacts} 人",$"最初两人。{Docket(f)}，{f.Copies} 份。读者与亲自联系上的人分开计算。","联络簿","visit","network");
                Add("活动处境   /   "+Risk(f),"公开发行、到厂走访、召集工友，都更容易引人注意。收起名字留作私存会平静些。","近期活动","release","print","network","visit");
                Add("工友的信",f.Workers?"本人同意将证词送交核查组，姓名不登报。":"未获许可前，名字留在手头。刊登一封信与把人介绍给核查组，要分别征求同意。","转交许可","testimony","release");
                break;
            case Role.Celestin:
                title = "本周的委托";
                Add("办理范围",Receipts(f),"事务所","retainer","consent","file");
                Add("当事人的意愿",f.Is("consent","private") ? "书面同意仅限于补登住处。回访时本人仍可以收回其他请求。"
                    : "问路、提供材料、同意递交各是一件事。本人随时可以停下来。","转交许可","consent");
                Add("回访约定",f.Has("return") ? f.Is("return","post") ? "本次书信答复。" : "已约在门口见面。":"尚未办到回访。","工作手记","return");
                break;
            default:
                title = "一周的私事";
                Add("留给自己的钱",Field("purse",f)+"家用单列，不能动用。","个人纸封","shop","records","treat","freeHour");
                Add("空闲的午后",f.Tea ? "已答应陪妹妹取包裹，余下的时间还能练一小段。":"裁缝铺、练舞和与人见面都要用自己的时间。","出门的约定","invitation","afternoon");
                Add("娱乐室",f.Has("dance") ? Field("personalEnd",f) : Art(f),"家中","records","dance","errand");
                break;
        }
        Add("接手以前",person.Past,"前史");
        return new("overview",title,rows.ToArray());
    }
}
