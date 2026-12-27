using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

internal static partial class WinterReading
{
    internal static IEnumerable<Dispatch> CloseMonth(WinterFacts f)
    {
        var d = Date(f.Part.Minute);
        var p = f.Pack.Person(f.Part.Role);
        string month = d.ToString("yyyy 年 M 月");
        string summary = f.Part.Role switch
        {
            Role.Oswin => MonthlyGovernment(f,d.Month),
            Role.Ilena => MonthlyOffice(f,d.Month),
            Role.Karla => f.Has("print") ? Text("{organise}",f) + (f.Workers ? "具名转交获准。" : "") : Work(f),
            Role.Celestin => Receipts(f) + (f.Is("return","door") ? "已当面回访。" : "回信交邮。"),
            _ => Text("{purse}\n{yearEnd}",f)
        };
        yield return new Dispatch(f.Part.Minute, $"{month}  ·  {p.Paper}", summary){Details=[..Attachments(f,d.Month,false)]};
        if (d.Month == 12)
        {
            string yearly = f.Part.Role switch
            {
                Role.Oswin => $"地方上缴实收 {Unit(f.Market.PaidTax)}。研究支出 {Unit(f.Market.ResearchCost)}。" +
                    (f.Working ? "白榆仓场中央承担两万，市库一万。" : "仓场未扩建。") + "新年核定另报。\n" + Approval(f)+"\n全年"+ProductionReport(f,0,true),
                Role.Ilena => $"负责中央政务会议，办理十日指令一次。市库收追加款 {Unit(f.Office.Transfer)}，其中实际补发 {Unit(f.Office.Reissued)}。\n{Relief(f)}",
                Role.Karla => $"自接手至年底，新印 {f.Copies} 份，印刷和联络支出 {Unit(22-f.PressFund)}。署名是否送审，依当事人意愿。",
                Role.Celestin => "本年度节录一件咨询。" + (f.Client ? "收件一次，有据可查。" : "未代交材料。") + Field("career",f),
                _ => "本年度节录两周。" + Art(f) + $"年末留款 {Unit(f.Personal)}，和家用另记。"
            };
            yield return new Dispatch(f.Part.Minute,$"{d.Year} 年度  ·  {p.Paper.Replace("月报","年报")}",yearly, Annual:true){Details=[..Attachments(f,12,true)]};
        }
    }
    private static string MonthlyGovernment(WinterFacts f, int month)
    {
        string topic = month switch
        {
            1 => "主持敕令已送达，第二槽开放。旧账照办。",
            2 => "工务部、帝国银行陆续设立。经济办理方式为" + Managed(f) + "。",
            3 => f.Crown.Inspector ? "监察机关取得基础职权。扩权仍待另行立法。" : "主管部门保有例行核查职权。",
            4 => "研究院已经开办，正在收集冬季试验题目。"+f.Franchise.Description,
            5 or 6 or 7 => $"本期课题实际支出 1,200 洛朗。累计 {Unit(f.Market.ResearchCost)}。",
            8 => "课题结题，仓场提案仍待决定。研究经费不再计取。",
            9 => f.Working ? $"仓场开工，中央支出 20,000，白榆 10,000，新增借款 {Unit(f.Yard.Debt)}。" : "白榆维持原有仓场。",
            10 => $"木作百人样本平均工钱 {Unit(f.Market.Wages / 100)}。原始班簿未随报附送。",
            11 => ProductionReport(f,11,true)+"白榆清册 800 户，签收 800 户。\n" + Ballot(f),
            _ => Ballot(f) + " 决算另待核定。"
        };
        return topic + $"\n截至本月地方累计上缴 {Unit(f.Market.PaidTax)}。" +
            (month!=11 && f.Crown.Bank ? ProductionReport(f,month,true) : "");
    }
    private static string MonthlyOffice(WinterFacts f, int month)
    {
        if (month == 11) return "白榆名单 800 户，均有签收。另两城迟报，十八城材料已齐。\n" + Approval(f)+DispatchRecord(f);
        if (month == 12) return Text("{orderDone}\n{delivered}\n{finding}",f);
        if (month == 1) return "本月收到主持敕令。各部不同意见依例随呈。";
        if (month == 10 && f.Office.MonthlyRecognition) return "白榆仓场交由公主督办，验收后运量恢复。十月底御前月评上调一点。";
        if (month >= 9) return f.Working ? (month == 9 ? "白榆仓场正在办理。" : Field("yardOffice",f)) : "白榆仍按原有货站办理。";
        return $"常务会议办理例行呈件。内务部{f.Office.Interior}。未收到新的白榆冬赈清册。";
    }
    internal static string Amendment(WinterFacts f) => f.Part.Role == Role.Oswin
        ? RevisionNote(f)
        : "迟交的两城均已交回收件目录。十八城补至二十城。补报不能代替对白榆应领范围的独立复核。";

    internal static string Section(SceneSpec e) => e.Role switch
    {
        Role.Oswin when e.Id is "decree" or "priority" or "reform" or "franchise" or "panic" => "tree",
        Role.Oswin when e.Id is "study" => "science",
        Role.Oswin when e.Id is "yard" or "route" => "works",
        Role.Oswin when e.Id is "agenda" or "deal" or "vote" or "vote2" or "seal" or "seal2"
            or "reviewVote" or "reviewSeal" => "vote",
        Role.Oswin => "money",
        Role.Ilena when e.Id is "waitSeal" or "chair" or "prepare" => "tree",
        Role.Ilena when e.Id is "plan" or "correction" or "petition" or "travel" or "copies" => "meeting",
        Role.Ilena => "probe", Role.Karla => "press", Role.Celestin => "client", _ => "purse"
    };

    private static IEnumerable<PanelLine> Entries(WinterFacts f)
    {
        foreach (var r in f.Part.Orders.Reverse())
        {
            if (r.Scene.StartsWith('_') || Offstage(r.Scene)) continue;
            if (r.Record is {} record)
                yield return new(record.Title,record.Decision + "　" + record.Receipt,Short(r.At),record);
            else
            {
                var e = f.Pack[r.Scene];
                var answer = e.Choices.Single(v => v.Id == r.Choice);
                yield return new(e.Title, Text(answer.Label,f) + "　"+Text(answer.Receipt,f), Short(r.At));
            }
        }
        if (Received(f) is {} note)
            yield return new(note.Headline,note.Account,Short(note.Arrived));
        if (f.Part.Role == Role.Oswin && f.Is("deal","open"))
            yield return new("第 22 席的约定",f.Crown.PromiseInfo,"履约");
        if (f.Part.Role == Role.Ilena)
            foreach (var doc in f.Office.Documents.Reverse()) yield return new("已取得材料",doc,"政务");
        yield return new("接手以前", f.Pack.Person(f.Part.Role).Past,"前史");
    }
    private static string DefaultNext(WinterFacts f)
    {
        if (f.Part.FinalTitle.Length > 0) return "本篇已经封存";
        if (f.Part.Pending != null) return "有一项决定待答";
        return f.Part.Role switch
        {
            Role.Oswin when !f.Has("decree") => "翻开去年留下的信",
            Role.Oswin when !f.Has("priority") => "等候敕令生效",
            Role.Oswin when !f.Has("reform") => "安排开局国策",
            Role.Oswin when !f.Has("study") => "选定研究方向",
            Role.Oswin when !f.Has("yard") => "等候工务部提案",
            Role.Oswin when !f.Has("coal") => "关注白榆冬运",
            Role.Oswin when !f.Has("agenda") => "筹备本冬的预算",
            Role.Oswin when !f.Has("deal") => "会见一名独立议员",
            Role.Oswin when !f.Has("letter") => "等候表决与市府来信",
            Role.Ilena when !f.Has("plan") => "准备政务会议",
            Role.Ilena when !f.Has("response") => "查清补登记请求",
            Role.Karla when !f.Has("release") => "跟进一封工友来信",
            Role.Celestin when !f.Has("return") => "安排本周查访",
            Role.Mathilde when !f.Has("dance") => "安排一点自己的时间",
            _ => "查看下一份记录"
        };
    }

    internal static SceneView Question(WinterFacts f,SceneSpec e) =>
        new(e.Id,e.Channel,e.Title,Text(e.Text,f),e.Painting,e.Choices.Select(x=>{
            var reason=f.Block(e.Id,x.Id);
            return new DecisionLine(x.Id,Text(x.Label,f),Quote(f,e,x),reason.Length==0,reason);
        }).ToArray());

    internal static PlayerView View(WinterFacts f)
    {
        var c = f.Part;
        var person = f.Pack.Person(c.Role);
        var e = c.Pending == null ? null : f.Pack[c.Pending];
        var m = f.Market;
        var n = f.Crown;
        var o = f.Office;
        bool acted = Offstage(e?.Id);
        var scene = e == null ? null : Question(f,e);
        string caption = c.Role switch
        {
            Role.Oswin => $"政治点  {n.Points:0.##}     威望  {n.Prestige:0}     压力  {n.Stress}",
            Role.Ilena => $"政治点  {(f.Is("expedite","yes") ? 22 : 25)-f.Courier.Started}     御前  {o.Crown}     议会  {o.House}     各部  {o.Ministries}",
            Role.Karla => $"经费  {Amount(f.PressFund)}     联系  {f.Contacts} 人     处境  {Risk(f)}",
            Role.Celestin => f.Has("retainer") ? (f.Is("retainer","signed") && !f.Is("consent","withdraw") ? "具名委托   /   限住址补登" : "当事人自行办理") : "洛维恩大学事务所   /   白榆",
            _ => $"本人留款  {Unit(f.Personal)}     家用另记"
        };
        var status = c.Role switch
        {
            Role.Oswin => n.Spirit,
            Role.Ilena => o.Chair ? "主持中央政务" : "尚待敕令",
            Role.Karla => Docket(f),
            Role.Celestin => "回访手记",
            _ => "温特家"
        };
        var receipt = c.Orders.LastOrDefault(x => !x.Scene.StartsWith('_'));
        string message = receipt == null ? person.Motto  : Offstage(receipt.Scene)
            ? c.Role==Role.Oswin?"已回到御前。工场内的谈话不会收入御前档案。":$"已回到{person.Name}身边。此前的场外谈话只留给读者。"
            : receipt.Record?.Receipt ?? Text(f.Pack[receipt.Scene].Choices.Single(x => x.Id == receipt.Choice).Receipt,f);
        bool national = c.Role == Role.Oswin && n.Bank;
        var cities = m.Cities.Select((x,i) => new CityView(x.Name,x.Population,x.Trade,
            !national ? "" : !f.AtLeast(201) ? "二月核定，尚未送达" :
            f.AtLeast(10101) ? $"{Unit(x.Due)}  ·  1028 已缴" : $"{Unit(x.Due)}  ·  1028 核定",
            c.Role == Role.Karla ? (i == 4 ? $"联系 {f.Contacts} 人，{Risk(f)}" : "工友来信与发行记录见市情") :
            national && f.AtLeast(10101) ? $"1029 年二月拟核 {Unit(x.Settled)}" :
            national && c.Minute>=At(1001,10) ? $"十月预计实收 {Unit(x.Estimate)}，拟缴 {Unit(x.Proposed)}" :
            i == 4 && f.AtLeast(1101) ? "十一月原报  800 户，原册全领"+
                (c.Role==Role.Ilena && o.Verified ? $"\n今日名册 {o.Listed:N0} 户，实领 {o.Delivered:N0} 户" : "") : "辖区人口为早年统计参照")).ToArray();
        return new(c.Role,c.Minute,c.Speed,c.Playing,caption,status,message,DefaultNext(f),person.Painting,scene,
            cities, Sections(f).ToArray(), Entries(f).ToArray(), c.Reports.Take(c.DeliveredReports).ToArray(),
            acted,c.Role is Role.Celestin or Role.Mathilde,
            c.Role == Role.Oswin && n.Yes+n.No+n.Abstain>0 ? new(n.Yes,n.No,n.Abstain) : null)
        {
            Stress=c.Role==Role.Oswin?n.Stress:0,
            Limit=c.Role==Role.Oswin?WinterPressure.Opening(n.Authorized,f.Is("yard","deputy")?1:0):null
        };
    }
}
