namespace Nolan.Core.Focus;

public sealed record Option(string Text, string Grant = "", string Need = "", string Forbid = "",
    decimal Cost = 0, string Result = "");
public sealed record Question(int At, string Body, Option[] Options, int Priority = 0);
public sealed record Node(string Id, string Tree, string Branch, string Title, int Days, string Purpose)
{
    public string Kind { get; init; } = "常规";
    public string[] All { get; init; } = [];
    public string[] Any { get; init; } = [];
    public string[] Exclude { get; init; } = [];
    public string[] Facts { get; init; } = [];
    public string[]? AltAll { get; init; }
    public int? AltDays { get; init; }
    public string Date { get; init; } = "";
    public string Until { get; init; } = "";
    public string Show { get; init; } = "";
    public string Grant { get; init; } = "";
    public string Mutex { get; init; } = "";
    public string Dept { get; init; } = "";
    public string Effect { get; init; } = "";
    public string Source { get; init; } = "";
    public string Copy { get; init; } = "";
    public string Finish { get; init; } = "";
    public bool Prologue { get; init; }
    public bool Income { get; init; }
    public bool Storage { get; init; }
    public bool AutoStart { get; init; }
    public bool Fixed { get; init; }
    public decimal Cost { get; init; }
    public decimal Reward { get; init; }
    public decimal? Upkeep { get; init; }
    public Question[] Groups { get; init; } = [];
    public static string[] Words(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}

public record Issue(string Id, string Reason, bool Error = true);

public static class Review
{
    public static List<Issue> Check(Node[] nodes)
    {
        var issues = new List<Issue>();
        var map = new Dictionary<string, Node>();
        foreach (var n in nodes)
        {
            if (string.IsNullOrWhiteSpace(n.Id) || n.Id.Length > 72 ||
                n.Id.Any(c => !char.IsLetterOrDigit(c) && c is not '-' and not '_') || !map.TryAdd(n.Id, n))
                issues.Add(new(n.Id, "编号为空、重复或包含特殊字符"));
        }
        if (issues.Count > 0) return issues;
        foreach (var n in nodes)
        {
            void Fail(string reason) => issues.Add(new(n.Id, reason));
            if (n.Tree is not ("奥斯温" or "伊蕾娜" or "卡拉") ||
                n.Kind is not ("亲办" or "叙事" or "常规" or "部门" or "危机" or "强制"))
                Fail("角色或类型无效");
            if (string.IsNullOrWhiteSpace(n.Title) || string.IsNullOrWhiteSpace(n.Branch)) Fail("缺少标题或分支");
            if (string.IsNullOrWhiteSpace(n.Purpose)) issues.Add(new(n.Id, "缺少剧情用途", false));
            if (n.Kind == "叙事" ? n.Days != 0 || n.Groups.Length > 0 : n.Days is < 1 or > 3600) Fail("叙事须零日且无提问，办理项须 1 到 3600 日");
            if (n.AltDays is < 1 or > 3600 || n.Cost < 0 || n.Upkeep < 0) Fail("备用工期或消耗无效");
            if (n.Tree == "卡拉" && (n.Upkeep > 0 || n.Cost > 0)) Fail("卡拉国策本身只占时间");
            if (n.AutoStart && (n.Id == "K32" || n.Kind is "亲办" or "叙事")) Fail("亲办和叙事项不能自动接办");
            if (n.Id is "constructor" or "prototype" or "__proto__") Fail("编号为保留名称");
            if (n.Kind == "部门" && string.IsNullOrWhiteSpace(n.Dept)) Fail("未指定承办部门");
            foreach (var date in new[] { n.Date, n.Until })
                if (date != "" && !DateOnly.TryParseExact(date, "yyyy-MM-dd", out _)) Fail("日期格式应为 yyyy-MM-dd");
            if (n.Until != "" && string.CompareOrdinal(n.Date, n.Until) > 0) Fail("最晚启动早于开放");
            var prev = 0;
            foreach (var q in n.Groups)
            {
                if (q.At <= prev || q.At > 100) Fail("事件触发百分比须从 1 到 100 严格递增");
                prev = q.At;
                if (string.IsNullOrWhiteSpace(q.Body) || q.Options.Length < 2 ||
                    q.Options.Any(o => string.IsNullOrWhiteSpace(o.Text) || o.Cost < 0)) Fail("每组请填正文和至少两个有效选项");
                if (!q.Options.Any(o => o.Need == "" && o.Forbid == "" && o.Cost == 0)) issues.Add(new(n.Id, "条件变化时可能无可选答复，请核对", false));
            }
            foreach (var id in n.All.Concat(n.Any).Concat(n.Exclude).Concat(n.AltAll ?? []).Distinct())
                if (!map.TryGetValue(id, out var p)) Fail($"找不到前置 {id}");
                else if (p.Tree != n.Tree) Fail($"跨篇请用实际送达的事实代替 {id}");
                else if (id == n.Id) Fail("不能依赖自身");
            if (n.All.Intersect(n.Any).Any()) Fail("必需与任选重复");
        }
        if (issues.Any(i => i.Error)) return issues;
        // An OR edge can legally escape a cycle. Resolve reachable nodes first.
        foreach (var underground in new[] { false, true })
        {
            var reached = new HashSet<string>();
            var ancestors = new Dictionary<string, HashSet<string>>();
            int count;
            do
            {
                count = reached.Count;
                foreach (var n in nodes)
                {
                    var req = underground ? n.AltAll ?? n.All : n.All;
                    if (reached.Contains(n.Id) || !req.All(reached.Contains) ||
                        (n.Any.Length > 0 && !n.Any.Any(reached.Contains))) continue;
                    reached.Add(n.Id);
                    var must = ancestors[n.Id] = new(req.SelectMany(id => ancestors[id])) { n.Id };
                    if (must.Any(id => map[id].Exclude.Any(must.Contains))) issues.Add(new(n.Id, "必要前置和排除项冲突"));
                    if (must.Select(id => map[id].Mutex).Where(m => m != "").GroupBy(m => m).Any(g => g.Count() > 1))
                        issues.Add(new(n.Id, "必要路径同时要求互斥方案"));
                    if (n.Any.Length > 0 && n.Any.All(id => map[id].Mutex != "" && must.Any(p => map[p].Mutex == map[id].Mutex && p != id)))
                        issues.Add(new(n.Id, "所有任选前置都与必要路径互斥"));
                }
            } while (count != reached.Count);
            foreach (var n in nodes.Where(n => !reached.Contains(n.Id))) issues.Add(new(n.Id, "前置成环或受循环阻塞"));
        }
        return issues.Distinct().ToList();
    }
}
