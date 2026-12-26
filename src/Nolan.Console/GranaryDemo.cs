using Nolan.Core.Decisions;
using Nolan.Core.Operations;
using static Nolan.Content.Examples.GranaryExample;
using static Nolan.Core.Decisions.DecisionBlock;

internal static class GranaryDemo
{
    public static void Run()
    {
        var session = new OperationSession(Scenario, DemoSeed);
        IPlayerOperations player = session;
        var city = new DecisionKey(Expansion, City);
        var overview = Project;
        var initial = session.Capture();
        var plan = player.Query(city)!;
        decimal normal = player.Account(Freight)!.Growth!.Value;
        Console.WriteLine("【扩建白榆粮食仓场】合成试算，时间、数值和文字均非定稿。");
        Console.WriteLine($"【提案】工期 {plan.DurationMinutes / Day} 日，每日 {Day} 分钟。施工中出现重大情况的可能性{plan.AssessmentKey}。");
        Console.WriteLine($"【拨款】一次支付 {PoliticalCost} 政治点。中央支出 {CentralCost} 洛朗，同笔占用等额预算和现金。" +
                          $"白榆出资 {LocalCost} 洛朗，双方均已足额到款，无须举债。");

        Expect(player.Start(city, FirstRequest), None);
        Expect(player.Start(overview, "duplicate"), InProgress);
        Console.WriteLine("【城市入口】已受理。决议总览显示同一工程正在办理，重复申请已拒绝，没有再次扣款。");
        Console.WriteLine($"【余额】政治点 {player.Account(Points)!.Balance}，中央预算额度 {player.Account(Budget)!.Balance} 洛朗，" +
                          $"可支配现金 {player.Account(Cash)!.Balance} 洛朗，白榆地方款 {player.Account(Local)!.Balance} 洛朗。");
        IPlayerOperations reverse = OperationSession.RestoreForReplay(initial);
        Expect(reverse.Start(overview, FirstRequest), None);
        Expect(reverse.Start(city, "duplicate"), InProgress);
        Console.WriteLine("【独立复核】从相同的开工前快照改由总览先办，城市入口同样拒绝重复申请。");

        var active = player.Query(overview)!.Active!;
        Console.WriteLine($"【施工】{Trait(player)}生效，每日货运量由 {normal} 降至 {player.Account(Freight)!.Growth!.Value:0.##} 单位。");
        Expect(session.AdvanceTo(active.DueAt), None);
        var prompt = player.Pending ?? throw new InvalidOperationException("试算未停在待答事件。");
        Console.WriteLine($"【第 {player.CurrentMinute / Day} 日】已运送 {player.Account(Freight)!.Balance:0.##} 单位。" +
                          "仓场入口堵塞，运粮车队滞留。快进暂停，等候答复。");
        Console.WriteLine($"【选择】{string.Join(" 或 ", prompt.Options.Select(Option))}。");
        Expect(player.Answer(prompt.InstanceId, prompt.StageId, Reroute), None);
        Console.WriteLine($"【已答复】{Option(Reroute)}，已登记绕行令。继续施工。");

        Expect(session.AdvanceTo(active.DueAt), None);
        Expect(player.Query(FollowUp)!.Block, None);
        Console.WriteLine($"【第 {player.CurrentMinute / Day} 日】完工。施工限制已解除，获得{Trait(player)}。" +
                          $"累计货运 {player.Account(Freight)!.Balance:0.##} 单位，今后每日 {player.Account(Freight)!.Growth!.Value:0.##} 单位。");
        Console.WriteLine("【后续】工程已登记，可以办理「检查白榆粮仓」。");
        Expect(player.Start(overview, "repeat"), CoolingDown);
        var until = player.Query(overview)!.CooldownUntil!.Value;
        Console.WriteLine($"【冷却】暂不能再次扩建。推进至第 {until / Day} 日。");
        Expect(session.AdvanceTo(until), None);
        Expect(player.Query(overview)!.Block, None);
        Expect(player.Query(city)!.Block, None);
        Console.WriteLine($"【第 {player.CurrentMinute / Day} 日】冷却结束，两个入口均可再次申请。");
    }

    private static string Trait(IPlayerOperations player) => player.Statuses(City).Single().StatusId switch
    {
        Restricted => "「仓场施工限行」",
        Expanded => "「粮仓扩建完工」",
        _ => throw new InvalidOperationException("未识别的白榆特质。")
    };

    private static string Option(string id) => id switch
    {
        Reroute => "「安排车队绕行」",
        Stagger => "「分时放行车队」",
        _ => throw new InvalidOperationException("未识别的调度选项。")
    };

    private static void Expect(DecisionBlock actual, DecisionBlock expected)
    {
        if (actual != expected)
            throw new InvalidOperationException($"仓场试算未得到预期办理结果（{actual}）。");
    }
}
