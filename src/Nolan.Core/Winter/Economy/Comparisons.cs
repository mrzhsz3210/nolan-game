using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

/// <summary>开发对照演练，与进行中的人物存档和知情材料隔离。文中的结果全部通过同一组规则计算。</summary>
public static partial class WinterMarket
{
    public static string[] Comparisons() =>
    [
        CompareWorkshop(), CompareBridge(), CompareFunding(), CompareBanks(), CompareCoal(), CompareTaxes(),
        CompareCrops(), CompareHousing(), CompareTrade(), CompareMoney()
    ];

    private static string CompareMoney()
    {
        var office = new CurrencyOffice(CurrencyRegime.Coin, 6000, 0)
            .Reform(CurrencyRegime.Convertible, true, 6).Authorize(8000, 12, true, true);
        var treasury = new PublicPurse(12000, 20000, 0, 8000);
        var (_, supported) = office.BuyNewBond(treasury, 8000, 10);
        supported.TryStart(20000, out var paid);
        return $"发行银行券能否补上缺口\n获准认购国债以前，仓场启动款还差 {treasury.Quote(20000).Shortfall} 洛朗。" +
            $"在储备和债限允许下，帝国银行依法认购新债，国库可用款增至 {supported.Cash} 洛朗。" +
            $"付完工程款，仍有 {paid.Principal} 洛朗本金要还。";
    }

    private static string CompareCrops()
    {
        var normal = new CropYear(1080000);
        var bad = normal.Affect("flood", .10m);
        for (int month = 1; month <= 10; month++)
        {
            normal = normal.CloseNext();
            bad = bad.CloseNext();
        }
        var harvest = FoodCover.Allocate(1020000, normal.Available, 0);
        var shortfall = FoodCover.Allocate(1020000, bad.Available, 0);
        var restored = FoodCover.Allocate(1020000, bad.Available, 30000);
        return $"平年够吃，歉收还差多少\n按全国原有用途，平年谷物可供 {harvest.Supplied / 10000:0.##} 万吨。" +
            $"减产一成，实收 {bad.Available / 10000:0.##} 万吨，缺 {shortfall.Shortage / 10000:0.##} 万吨。" +
            $"用掉三万吨缓冲后，仍要另筹 {restored.Shortage / 10000:0.##} 万吨，白榆还得等货运到。";
    }

    private static string CompareHousing()
    {
        var current = Migration.Quarter(20000, 185000, 50, 50, 60, 3, 64, 70);
        var opened = Migration.Quarter(20000, 185000, 50, 50, 150, 3, 64, 70);
        return $"白榆有五十个空缺\n每名工人带两名家属。眼下六十个床位只能容纳 {current.Workers} 名工人和 {current.Relatives} 名家属。" +
            $"住宅验收后再添九十个床位，可迁入 {opened.Workers} 名工人和 {opened.Relatives} 名家属。" +
            "迁出地同时减记人数。";
    }

    private static string CompareTrade()
    {
        var signed = ImportContract.Sign(100, 100, 100000, .6m, 60000);
        var landed = signed.Land(100, 40000, .05m);
        var delayed = landed.Carry(60);
        var cleared = delayed.Carry(100);
        return $"船进港了，工场收到多少\n十万洛朗的进口合同，定金 {signed.Deposit / 10000:0.##} 万，到港再付 {landed.BalancePaid / 10000:0.##} 万。" +
            $"内陆运力只够六成时，工场收到 {delayed.Inland} 批。补足运力后收到 {cleared.Inland} 批，" +
            $"中央合计收关税 {cleared.Duty:0.##} 洛朗。";
    }

    private static string CompareWorkshop()
    {
        Production Run(decimal order, decimal productivity) =>
            Production.Supply(order, WoodInputs, productivity, DailyPay, 500, 2000, 2000, 2000, 2000, WoodOrder);
        var productivity = OutputPerDay * (1 + Research["tools"][^1].Result.Productivity);
        var original = Run(WoodOrder, OutputPerDay);
        var improved = Run(WoodOrder, productivity);
        var extra = Run(1250, productivity);
        return $"多接一张木作订单\n引进工具后，同一批木作从 {original.Workdays} 个工日减到 {improved.Workdays} 个。" +
            $"另有商号订货 {extra.Amount - original.Amount} 洛朗，工场就能再排到 {extra.Workdays} 个工日。" +
            $"交货时商号若尚未付款，账上还挂着 {extra.Receivable} 洛朗应收款。";
    }

    private static string CompareBridge()
    {
        const int day = Academy.DayMinutes;
        var office = new WorksOffice([BridgeCrew], new(new(20000, 20000), new(5000, 5000)))
            .Award(BridgeBid, true, true);
        var inputs = new SiteInputs(100, 100, 100);
        var half = office.Work(BridgeBid.Id, 50 * day, inputs);
        var academy = new Academy([BridgeStudy], Patron.Emperor).Assign(0, BridgeStudy.Id).AdvanceTo(50 * day);
        var regular = half.Work(BridgeBid.Id, 40 * day, inputs).Sections[BridgeBid.Id];
        var improved = half.Work(BridgeBid.Id, 40 * day, inputs, academy.Benefits).Sections[BridgeBid.Id];
        return $"同一座桥，第九十天\n前五十天已完成 {half.Sections[BridgeBid.Id].Completed:0.##} 单位。" +
            $"沿用旧工法还剩 {regular.Remaining:0.##} 单位。当天取得标准化成果，余段提速 {academy.Benefits.Construction * 100:0}%，" +
            $"此时完成 {improved.Completed:0.##} 单位，等候验收。全线通车仍要等其他工段。";
    }

    private static string CompareFunding()
    {
        var cash = new PublicPurse(12000, 20000, 0, 8000, 5000, 3000);
        var less = cash with { Placements = 2000 };
        cash.TryStart(20000, out var funded);
        less.TryStart(20000, out var rejected);
        var payable = less.Due(20000);
        return $"市面少认购一千洛朗\n同一座仓场，国库原可借足 {funded.Principal} 洛朗。" +
            $"认购少一千，新项目整笔退回，国库仍有 {rejected.Cash} 洛朗，新增借款 {rejected.Principal}。" +
            $"若须支付已到期的合同，仍有 {payable.Payable} 洛朗欠款要办。";
    }

    private static string CompareBanks()
    {
        var sound = new BankPosition(100000, 900000, 900000);
        var impaired = new BankPosition(100000, 650000, 900000);
        sound.TryPay(250000, 150000, out var paid);
        impaired.TryPay(250000, 150000, out var distressed);
        return $"两家银行都开了门\n储户各取走二十五万洛朗，两家银行各借 {paid.EmergencyDebt / 10000} 万应急。" +
            $"甲行贷款预计能收回，净资产 {paid.NetAssets / 10000} 万。乙行预计少收二十五万，净资产 {distressed.NetAssets / 10000} 万，" +
            "还得确认损失、筹集资本。";
    }

    private static string CompareCoal()
    {
        var caseFile = new MarketInput(Day(10, 2), "full", "audit", true, "stagger", "share", false, "wait", "old", false);
        var full = Evaluate(caseFile);
        var managed = Evaluate(caseFile with { Mode = "auto" });
        return $"把银行交出去，煤船仍未到\n煤运延误遇上挤兑。全面管理、尚未干预时，产出下降 {-full.OutputChange:0.##}%，物价上涨 {full.PriceChange:0.##}%。" +
            $"完全托管抑制恐慌后，产出仍下降 {-managed.OutputChange:0.##}%，物价仍上涨 {managed.PriceChange:0.##}%。" +
            "短缺还要靠运煤解决。";
    }

    private static string CompareTaxes()
    {
        var caseFile = new MarketInput(Day(12, 31), "auto", "", false, "", "", false, "rail", "old", false);
        var old = Evaluate(caseFile);
        var revised = Evaluate(caseFile with { Tax = "b", TaxEffective = true });
        var forecast = WelfareOffset.Calculate(old.ForecastTax, revised.ForecastTax, 600000, 300000, 40000, 30000, 30000);
        var actual = WelfareOffset.Calculate(old.NewTax, revised.NewTax, 600000, 300000, 40000, 30000, 30000);
        return $"冬赈由谁出钱\n乙案下，邮运净余先划 {forecast.PostSurplus / 10000:0.##} 万洛朗。十月估计四城还须承接 " +
            $"{forecast.LocalCover.Sum() / 10000:0.##} 万，年终按实收重算为 {actual.LocalCover.Sum() / 10000:0.##} 万。" +
            "地方代发多少，中央就少拨多少，家庭只领一份。";
    }
}
