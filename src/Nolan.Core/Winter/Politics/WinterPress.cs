using System.Collections.Immutable;

namespace Nolan.Core.Winter.Politics;

/// <summary>只处理截至当前时刻已选定的行动。入口先按分钟排除未发生的选择，本层再核对日期及前置。</summary>
internal sealed record WinterPress(bool Writer, string Visit, string Argument, string Printing, string Network, string Release, string Postcard="")
{
    internal sealed record Reply(DateOnly Date, string Medium, int Time, int Pay);
    internal static WinterPress Read(DateOnly date, string visit, string print, string network, string release,
        string argument, string viewer)
    {
        bool writer = string.Equals(viewer, "Karla", StringComparison.OrdinalIgnoreCase);
        bool visited = date >= new DateOnly(1028, 10, 17) && visit is "ledger" or "mill";
        bool issued = visited && date >= new DateOnly(1028, 11, 6) && (print == "issue" || writer && print == "circle");
        bool organized = writer && issued && date >= new DateOnly(1028, 12, 6) && network is "meeting" or "pairs";
        bool permission = organized && date >= new DateOnly(1028, 12, 12) &&
            (release == "quiet" || release == "sign" && visit == "ledger");
        bool written = visited && (writer || issued) && date >= new DateOnly(1028, 11, 2) &&
            argument is "time" or "wage" or "both";
        return new(writer, writer && visited ? visit : "", written ? argument : "", issued ? print : "",
            organized ? network : "", permission ? release : "");
    }

    internal ImmutableArray<Reply> Feedback(string city, DateOnly today)
    {
        if (Printing.Length == 0 || city is not ("白榆" or "铎林"))
            return [];
        var replies = ImmutableArray.CreateBuilder<Reply>();
        if (city == "白榆")
        {
            Add(11, 6, Printing == "issue" ? "报纸" : "小册传阅", Printing == "issue" ? 4 : 1);
            if (Network.Length > 0)
                Add(12, 6, Network == "meeting" ? "会后回信" : "上门回信", Network == "meeting" ? 3 : 1);
        }
        else
        {
            if (Printing == "issue")
                Add(11, 14, "外埠报纸", 2);
            if (Network.Length > 0)
                Add(12, Network == "meeting" ? 10 : 16, "工友转述", Network == "meeting" ? 2 : 1);
            if (Writer && Network.Length > 0 && Postcard is "hours" or "bread" && today >= new DateOnly(1028,12,20))
                replies.Add(new(new DateOnly(1028,12,20),"夜校明信片",Postcard=="hours"?4:0,Postcard=="bread"?4:0));
        }
        return replies.ToImmutable();

        void Add(int month, int day, string channel, int weight)
        {
            var date = new DateOnly(1028, month, day);
            if (today < date)
                return;
            // 读者回信中的问题数。不换算为工会会员、受访人数或选票。
            var (hours, pay) = Argument switch
            {
                "time" => (3, 1), "wage" => (1, 3), "both" => (2, 2), _ => (1, 1)
            };
            replies.Add(new(date, channel, hours * weight, pay * weight));
        }
    }

    private string Topic => Argument switch
    {
        "time" => "把没领到活那天等候的工时也记下", "wage" => "拿一周的工钱对照买菜钱",
        "both" => "请读者分两栏记下工时和工钱", _ => "工场走访摘记"
    };

    internal (int? Contacts, int? Copies, string Risk, string Note) Account(string city, ImmutableArray<Reply> replies)
    {
        if (!Writer)
        {
            string published = replies.IsEmpty ? "" : $"报上刊有匿名报道，讨论「{Topic}」。";
            return (null, null, "", published);
        }
        if (city != "白榆")
        {
            if (replies.IsEmpty)
                return (null, null, "", "尚无本篇可核实的工友来信。");
            return (0, 0, Printing == "issue" ? "渐受注意" : "平静", Letters() + "这里只收回音，未添联络人，也未另印。");
        }
        int contacts = 2 + (Visit == "ledger" ? 8 : Visit == "mill" ? 15 : 0) +
            (Network == "meeting" ? 10 : Network == "pairs" ? 4 : 0);
        int copies = Printing == "issue" ? 320 : Printing == "circle" ? 60 : 0;
        int exposure = 1 + (Visit == "mill" ? 1 : 0) + (Printing == "issue" ? 2 : 0) +
            (Network == "meeting" ? 2 : 0) - (Release == "quiet" ? 1 : 0);
        string risk = exposure >= 4 ? "偏高" : exposure >= 2 ? "渐受注意" : "平静";
        string note = Visit switch
        {
            "ledger" when Release.Length > 0 => "已核班簿。",
            "ledger" => "已核班簿，留有引语校样。", "mill" => "磨坊走访只留匿名笔记。", _ => "联络簿有两位旧识。"
        };
        if (Argument.Length != 0 || Printing.Length != 0)
            note += $"立论「{Topic}」。";
        if (!replies.IsEmpty)
            note += Letters();
        note += Release switch
        {
            "sign" => "经本人同意，仅交核查组。", "quiet" => "材料留在工会。", _ => ""
        };
        return (contacts, copies, risk, note);

        string Letters() => $"{string.Join("、", replies.Select(r => r.Medium))}收到的追问中，" +
            $"工时 {replies.Sum(r => r.Time)} 条，工钱 {replies.Sum(r => r.Pay)} 条。";
    }
}
