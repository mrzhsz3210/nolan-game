using Nolan.Core.Decisions;
using Nolan.Core.Finance;
using Nolan.Core.Operations;
using static Nolan.Content.Examples.FinanceExample;
using static Nolan.Content.Examples.GranaryExample;

internal static class FinanceDemo
{
    public static void Run()
    {
        Console.WriteLine("【金融试算】以下三组独立例子使用合成数据，金额以洛朗计。");
        var opened = new OperationSession(Granary(), DemoSeed);
        var cash = opened.Account(Cash)!.Balance;
        if (opened.Start(Project, FirstRequest) != DecisionBlock.None)
            throw new InvalidOperationException("仓场未能取得已落实的资金。");
        var signed = opened.Capture();
        if (opened.Start(Project, "retry") != DecisionBlock.InProgress || !ReferenceEquals(signed, opened.Capture()))
            throw new InvalidOperationException("重复拨款未被拦截。");
        Console.WriteLine($"【白榆仓场】中央要付 {CentralCost}，国库有 {cash}。借入 {opened.Account(Debt)!.Balance} 后开工。" +
                          $"再申请一次也只扣一笔，政治点还剩 {opened.Account(Points)!.Balance}。");

        var refused = new OperationSession(Granary(placements: 2000), DemoSeed);
        var before = refused.Capture();
        if (refused.Start(Project, FirstRequest) != DecisionBlock.Conditions || !ReferenceEquals(before, refused.Capture()))
            throw new InvalidOperationException("缺款时未保留原账。");
        Console.WriteLine($"【再试一次】少落实 1000。工程暂缓，国库仍有 {refused.Account(Cash)!.Balance}，" +
                          $"新增债务为零，白榆的 {refused.Account(Local)!.Balance} 也没扣。");

        foreach (var (name, bank) in new[] { ("甲", Illiquid), ("乙", Impaired) })
        {
            if (!bank.TryPay(Withdrawal, Approved, out var paid) || paid.NetAssets != bank.NetAssets)
                throw new InvalidOperationException("银行兑付没有守住原账。");
            string outcome = paid.NetAssets < 0
                ? $"即使收回所有可收的贷款，仍欠 {-paid.NetAssets}。"
                : $"待贷款收回，清偿全部欠款后预计还剩 {paid.NetAssets}。";
            Console.WriteLine($"【银行{name}】借到 {paid.EmergencyDebt} 后付清了今天的取款。{outcome}");
        }

        var manual = FinanceParticipation.Unopened.Select(FinanceMode.Manual);
        var managed = manual.Select(FinanceMode.Managed);
        if (manual.RespondTo(FinanceOrigin.Market, FinanceSeverity.Major) != FinanceResponse.Takeover ||
            managed.RespondTo(FinanceOrigin.Market, FinanceSeverity.Major) != FinanceResponse.Background ||
            managed.RespondTo(FinanceOrigin.RequiredStory, FinanceSeverity.Major) != FinanceResponse.Takeover)
            throw new InvalidOperationException("危机处理方式与当前选择不符。");
        Console.WriteLine("【移交托管】普通银行风波交给系统。必经的剧情危机仍会接管国策树，留给玩家作决定。");
        var combined = Guard.Combine(managed, [BankPanic], CoalDelay);
        Console.WriteLine($"【煤船晚到】缺煤使产出下降 {-CoalDelay.OutputPercent}%。托管后，银行恐慌只额外拖累 " +
                          $"{CoalDelay.OutputPercent - combined.OutputPercent}%，合计下降 {-combined.OutputPercent}%。");
    }
}
