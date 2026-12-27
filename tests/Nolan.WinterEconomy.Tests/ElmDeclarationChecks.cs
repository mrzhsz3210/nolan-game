using System.Runtime.CompilerServices;
using System.Text.Json;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.ElmDeclarations;
using static Nolan.Core.Winter.Economy.ElmStance;
using static Nolan.Core.Winter.Economy.WinterCalibration;

public static class ElmDeclarationChecks
{
    public static void Run()
    {
        Visibility();
        TwentyCities();
        WhiteElm();
        CityHistory();
        SeparateProcedures();
    }

    private static ElmDeclaration City(ElmDeclarationView view, string name) => view.Cities.Single(c => c.Name == name);
    private static string[] Focus(ElmDeclarationView view) => [.. view.Cities.Where(c => c.Focus && !c.Core).Select(c => c.Name)];

    private static void Visibility()
    {
        // 接管前、两令俱收、法院受理、已公开但视角未收到，序列化后均不能暴露表态或交涉历史。
        var waiting = Read(0);
        Check(!waiting.Published && waiting.Cities.Length == 20);
        Check(waiting.Cities.All(c => !c.Published && c.Focus == c.Core && c.Text == "未公开" &&
            c.Source == "" && c.Reason == "" && c.Inspect == Hidden && c.Direct == Hidden &&
            c.Transfer == Hidden && c.Authority == Hidden && c.Funds == Hidden));
        foreach (var item in new[]
        {
            Read(0, true, transferred: true, publicFindings: true),
            Read(1, true, transferred: true, settled: true),
            Read(2, true, courtAccepted: true),
            Read(3, true, "honor", true, true, true, true, visible: false, cityDelivered: true),
            Read(4, false, "pledge", true, true, true, false, visible: false, cityBroken: true)
        }) Check(JsonSerializer.Serialize(item) == JsonSerializer.Serialize(waiting));
        Check(Enum.GetValues<ElmStance>().Select(Label).SequenceEqual(["未公开", "待议", "反对", "有条件", "支持"]));
        Reject(() => Read(-1));
        Reject(() => Read(5));
    }

    private static void TwentyCities()
    {
        var initial = Read(3, courtAccepted: true);
        Check(initial.Published && initial.Cities.Select(x => x.Name).SequenceEqual(Cities.Select(x => x.Name)));
        Check(initial.Cities.Select(c => c.Text).Distinct().Count() == 20);
        Check(initial.Cities.Where(c => c.Core).Select(c => c.Name).SequenceEqual(["洛维恩", "铎林"]));
        Check(Focus(initial).SequenceEqual(["维廷根", "席尔夫布赫特"]));
        Check(Focus(Read(4, courtAccepted: true)).SequenceEqual(["维廷根", "艾森格拉特"]));
        Check(City(Read(4, courtAccepted: true), "艾森格拉特").Reason.Contains("对峙"));
        var late = Read(4, courtAccepted: true, transferred: true, publicFindings: true, settled: true);
        Check(Focus(late).SequenceEqual(Focus(initial)));
        Check(City(initial, "洛维恩") is { Inspect: Support, Direct: Oppose });
        Check(City(initial, "铎林").Text.Contains("赔偿拨款另案"));
        Check(City(initial, "维廷根") is { Inspect: Support, Funds: Oppose });
        Check(City(initial, "提登明德").Funds == Oppose);
        Check(City(initial, "基弗瑙").Direct == Conditional && City(initial, "叙德代希").Direct == Support);
        Check(City(initial, "施瓦茨坦") is { Direct: Oppose, Transfer: Oppose, Authority: Support });
        Check(City(initial, "艾森格拉特").Inspect == Conditional && City(late, "艾森格拉特").Inspect == Support);
        Check(City(initial, "科恩费尔德").Inspect == Conditional && City(late, "科恩费尔德").Inspect == Support);
        Check(City(late, "罗滕瓦尔").Inspect == Conditional && City(late, "席尔夫布赫特").Inspect == Conditional);
        Check(City(Read(3), "洛维恩").Inspect == Conditional);
        Check(City(initial, "白榆").Source.Contains("基期留款93.1万"));
        Check(City(initial, "白榆").Source.Contains("工人8.8%"));
        var before = JsonSerializer.Serialize(initial);
        initial.Cities[4] = initial.Cities[1];
        Check(before == JsonSerializer.Serialize(Read(3, courtAccepted: true)));
        foreach (int phase in new[] { 3, 4 })
        for (int mask = 0; mask < 32; mask++)
        {
            var view = Read(phase, (mask & 1) != 0, "", (mask & 2) != 0,
                (mask & 4) != 0, (mask & 8) != 0, (mask & 16) != 0);
            Check(view.Summary.Length <= 65 && view.Cities.Count(c => c.Focus) == 4);
            Check(view.Cities.All(c => c.Published && (!c.Core || c.Focus) &&
                c.Inspect != Hidden && c.Direct != Hidden && c.Transfer != Hidden && c.Authority != Hidden && c.Funds != Hidden &&
                c.Text.Length is > 0 and <= 50 && c.Reason.Length is > 0 and <= 50 && c.Source.Length is > 0 and <= 35));
        }
    }

    private static void WhiteElm()
    {
        var initial = Read(3, false, "", true);
        var old = Read(3, true, "", true);
        var immediate = Read(3, true, "honor", true);
        var newPromise = Read(3, false, "pledge", true);
        var delivered = Read(3, false, "pledge", true, cityDelivered: true);
        var broken = Read(3, false, "pledge", true, cityBroken: true);
        Check(Focus(old).SequenceEqual(["维廷根", "白榆"]));
        Check(City(initial, "白榆") is { Focus: false, Transfer: Wait });
        Check(City(old, "白榆") is { Focus: true, Transfer: Conditional });
        Check(City(newPromise, "白榆").Transfer == Conditional && City(newPromise, "白榆").Reason.Contains("七日"));
        Check(City(immediate, "白榆") is { Transfer: Support, Authority: Support });
        Check(City(delivered, "白榆") == City(immediate, "白榆"));
        Check(City(broken, "白榆") is { Transfer: Oppose, Authority: Oppose });
        Check(City(Read(3, false, "pledge", true, cityDelivered: true, cityBroken: true), "白榆") == City(broken, "白榆"));
        Check(City(Read(3, true, "decline", true), "白榆") == City(old, "白榆"));
        Check(City(Read(3, false, "decline", true), "白榆") == City(initial, "白榆"));
        foreach (var view in new[] { old, immediate, newPromise, delivered, broken })
        {
            Check(City(view, "白榆") is { Inspect: Conditional, Direct: Wait, Funds: Conditional });
            foreach (var row in view.Cities.Where(c => c.Name != "白榆"))
                Check(row with { Focus = false } == City(initial, row.Name) with { Focus = false });
        }
        Reject(() => Read(3, true, "pledge"));
        Reject(() => Read(3, false, "honor"));
        Reject(() => Read(3, false, "other"));
    }

    private static void CityHistory()
    {
        static ElmDeclarationView With(string city, ElmLocalContext update) =>
            Read(3, courtAccepted: true, local: new Dictionary<string, ElmLocalContext> { [city] = update });
        // 施瓦茨坦 14.5 万人，每人 40 赫勒。仅改现金一赫勒，核对追加军费边界。
        var enough = With("施瓦茨坦", new(Cash: 58000));
        var shortfall = With("施瓦茨坦", new(Cash: 57999.99m));
        Check(City(enough, "施瓦茨坦").Funds == Support && City(shortfall, "施瓦茨坦").Funds == Oppose);
        Check(City(shortfall, "施瓦茨坦").Reason.Contains("余力不足"));
        Check(City(With("施瓦茨坦", new(IdlePercent: 10)), "施瓦茨坦").Funds == Oppose);
        Check(City(With("白榆", new(IdlePercent: 35)), "白榆").Focus);
        Check(City(With("白榆", new(Levy: 490000)), "白榆").Focus);
        Check(City(With("白榆", new(DirectPercent: 50)), "白榆").Direct == Wait);
        Check(City(With("白榆", new(DirectPercent: 50.01m)), "白榆").Direct == Support);
        Check(City(With("白榆", new(WarrantPercent: 50.01m)), "白榆").Direct == Oppose);
        Check(City(With("施瓦茨坦", new(Revenue: 0)), "施瓦茨坦").Funds == Oppose);
        Reject(() => With("无此城", new()));
        Reject(() => With("白榆", new(Cash: -1)));
        Reject(() => With("铎林", new(IdlePercent: 101)));
        Reject(() => With("铎林", new(DirectPercent: 53, WarrantPercent: 48)));
    }

    private static void SeparateProcedures()
    {
        // 让十三城、十四城乃至全部城市支持议会取卷。地方表态没有设置中央席位或交接结果的出口。
        foreach (int n in new[] { 13, 14, 20 })
        {
            var towns = Cities.Select((c, i) => (c.Name, Rule: new ElmLocalContext(
                DirectPercent: i < n ? 51 : 0, WarrantPercent: i < n ? 0 : 51))).ToDictionary(t => t.Name, t => t.Rule);
            var result = Read(3, courtAccepted: true, local: towns);
            Check(result.Cities.Count(c => c.Direct == Support) == n);
            Check(result.Cities.Any(c => c.Transfer != Support) && result.Cities.Any(c => c.Funds != Support));
            Check(result.Cities.Count(c => c.Core) == 2 && result.Summary.Contains("不计入中央议席"));
        }
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("无效的声明输入未被拒绝");
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition) throw new InvalidOperationException($"二十城声明核对失败 {expression}");
    }
}
