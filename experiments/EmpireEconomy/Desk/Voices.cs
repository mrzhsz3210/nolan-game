using System.Globalization;
using System.Net;

namespace Nolan.EmpireEconomy.Desk;

// 只保留可供次月汇总的最小字段。没有个人、工会授权或公开报道数据，不能由城均推算。
internal sealed record Extract(decimal Revenue, decimal Remitted, decimal ElmTax,
    decimal ElmRelief, decimal ForgeTax, decimal ForgeDays, decimal ForgePay,
    decimal ElmService, decimal ElmFood)
{
    public static Extract From(Book b) => new(b.State.Revenue, b.Cities.Sum(c=>c.Remitted),
        b.Cities[4].Revenue, b.Cities[4].AidPaid, b.Cities[1].Revenue,
        b.Cities[1].Firms[6].JobDays, b.Cities[1].Firms[6].Wages,
        b.Cities[4].Firms[13].JobDays, b.Get("Homes.4.p0"));
}

internal sealed record Letter(string Name, string Date, string Source, string Title, string[] Body, string Limit)
{
    private static string Cash(decimal d) => d.ToString("N2",CultureInfo.InvariantCulture) + " 洛朗";
    private static string When(int m) => $"{1028+(m-1)/12} 年 {(m-1)%12+1} 月";

    public static Letter Read(IReadOnlyList<Extract> extracts, int m, int who)
    {
        if (m < 1 || m > 118 || m > extracts.Count || who is < 0 or > 4)
            throw new ArgumentOutOfRangeException(nameof(m));
        var date = When(m);
        var prior = m>1 ? extracts[m-2] : null;
        string name = who switch { 0=>"奥斯温",1=>"伊蕾娜",2=>"卡拉",3=>"温特",_=>"没药" };
        Letter Note(string source,string title,string[] body,string limit) => new(name,date,source,title,body,limit);
        if (who is 0 or 1 && m>=103)
            return Note("交接边界","仅供回看",
                ["常规交接在 1036 年下半年，生效取决于文书与手续。这次经济推演没有模拟亲署与生效时刻。"],
                "自交接窗口起，暂停生成兄妹的在任材料。不能按日历替任何人交权或下令。");
        if (who==0)
        {
            if (prior==null) return Note("御前 · 期初","首份月报尚未形成",
                ["推演从本月开始。上年收入与今年预算不能充当本月实收。"],"首个结账月从次月起才有汇总可查。");
            return Note("御前 · 财政月报试排",When(m-1)+"的中央收入",
                [$"中央实收 {Cash(prior.Revenue)}，其中各地上缴 {Cash(prior.Remitted)}。",
                "地方上缴已经算进中央收入。审看本月能否另拨一笔钱，还需查授权和到期承诺。"],
                "摘自上月总账，按汇总可供御前查阅的范围试排。未模拟文书送达。");
        }
        if (who==1)
        {
            if (m==1) return Note("受托查访","敕令以前",
                ["受托调查铎林与维廷根的义务教育试办，可依既有职务呈报意见。"],"此时尚不能主持中央政务会议。");
            if (m==2) return Note("月底回看","从受托查访到主持会议",
                ["首次敕令的生效窗口为 2 月 5 日至 19 日。至月底已取得主持权，月初不能倒用这项授权。"],
                "本局按月结账，不指定敕令的确切日期，也不补造此前的清册。");
            return Note("政务会议 · 地方汇总试排",When(m-1)+"的地方收付",
                [$"白榆本地实收 {Cash(prior!.ElmTax)}，铎林实收 {Cash(prior.ForgeTax)}。",
                 $"白榆救济实付合计 {Cash(prior.ElmRelief)}。按城汇总只能核对总额，不能指认某户领过钱。"],
                 "摘自上月城账，按主持会议后的核查范围试排。未模拟清册送达或逐户核验。");
        }
        if (who==2)
        {
            if (prior==null) return Note("工人运动 · 核班","从一张班条开始",
                ["本局还没有上月工场汇总。工友本人的班条只能说明本人排了几班。"],"不能代工会表决或签约。");
            return Note("研究假设 · 上月工场汇总可公开",When(m-1)+"的铎林机械工场",
                [$"重工业与机械制造业共做了 {prior.ForgeDays:N2} 工日，实发工资合计 {Cash(prior.ForgePay)}。",
                 "实发可能含旧欠。要查哪一班少领了钱，还得逐张核对班条和收据，不能将总数摊给个人。"],
                (m==118 ? "10 月 16 日为常规操作终点。" : "")+
                "只演示若这两项可公开时能核对什么。没有模拟发稿、实际送达或工会委托，不能代工会表决。");
        }
        if (m<7) return Note("前史 · 只读","尚未接手这一篇",
            [who==3 && m>=4 ? "4 月 5 日到事务所任职属于前史。" :
             who==4 && m>=2 ? "2 月 12 日在旧宅接任女仆长属于前史。" : "此时尚无可供操作的白榆新家记录。"],
            "第四篇从 1028 年 7 月 18 日的上门登记开始。");
        string end = m==118 ? "最后一个行动日为 10 月 22 日。不追加月末经历。" :
            m==7 ? "7 月 18 日上门登记，20 日才是第一个完整行动日。" : "只读材料，不生成篇末评分。";
        if (who==3) return Note("研究假设 · 上月公共服务摘要可查",When(m-1)+"的白榆服务用工",
            [$"教育、医疗与社会工作三项合计 {prior!.ElmService:N2} 工日。数字包含三类工作，无法单独推断事务所接待了多少人。",
             "有人来访、愿意核对和同意代办是三件事。本局不据此生成私人委托。"],
             end+" 本页不代表机构已经发布公告。");
        if (prior!.ElmFood<=0) return Note("柜前试算","缺少上月的食品报价",["缺报不能当作免费。"],end);
        decimal basket=Book.Round(9m*prior.ElmFood);
        string result=basket>9 ? $"还差 {Cash(basket-9)}。" : $"若有现货，买齐后可余 {Cash(9-basket)}。";
        return Note("柜前试算 · 不进家庭账","带九洛朗去买食物",
            [$"假设只带 9 洛朗，照白榆 {When(m-1)}的食品价格试买。基期值 9 洛朗的一篮食物，按这个价要 {Cash(basket)}。{result}",
             "只比标价和手里的钱。有没有现货、实际买了什么，得看当日柜台与自己的收据。"],
             end+" 独立试买不扣钱、不占货，也不代表本人的实际消费。");
    }

    // 这份文书可以单独打开；不带主应用地址、脚本、种子、选择器或其他人的材料。
    public string Page(string css)
    {
        static string H(string s) => WebUtility.HtmlEncode(s);
        var paras = string.Concat(Body.Select(x=>"<p>"+H(x)+"</p>"));
        return $"""
            <!doctype html><html lang="zh-Hans"><meta charset="utf-8">
            <meta name="viewport" content="width=device-width,initial-scale=1">
            <title>{H(Name)} · {H(Date)}</title><style>{css}</style>
            <article><header>{H(Source)}<time>{H(Date)}</time></header>
            <small>{H(Name)}　／　只读研究样张</small>
            <h1>{H(Title)}</h1>{paras}<aside>{H(Limit)}</aside>
            <footer>诺岚　◆　独立试算　　非正篇档案</footer></article></html>
            """;
    }
}
