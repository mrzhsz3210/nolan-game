namespace Nolan.Linked;

public static partial class CivicEngine
{
    /// <summary>合成百户、每月 24 班、每班 1 洛朗。无需启动企业、家庭或演示程序。</summary>
    public static void Check()
    {
        Roster elm = new(Sites.ElmCity, 100, 20, 2400);
        Roster forge = new(Sites.ForgeCity, 100, 20, 2400);
        var plan = new Choices();
        var beforeWinter = Open() with { Month = 10 };
        var beforeStrike = Open() with { Month = 19 };
        CivicMonth Step(CivicState state, Choices choices) => Close(state, choices, elm, forge);

        foreach (var mode in Enum.GetValues<ReliefMode>())
        foreach (bool freight in new[] { false, true })
        {
            var scenario = plan with { Relief = mode, Freight = freight };
            var nov = Step(beforeWinter, scenario);
            var dec = Step(nov.End, scenario);
            var jan = Step(dec.End, scenario);
            decimal sent = mode == ReliefMode.None ? 0 : 80;
            decimal late = mode == ReliefMode.Late ? 80 : 0;
            decimal waiting = mode == ReliefMode.Unclaimed ? 80 : 0;
            var grant = mode == ReliefMode.Equal ? new SplitMoney(16, 64) : new SplitMoney(sent - late - waiting);
            Require(nov.Approved == sent && nov.AidSent == sent && nov.AidArrived == sent - late &&
                nov.End.AidTransit == late && nov.End.Unclaimed == waiting && nov.Elm.Relief == grant,
                "冬赈预算与领款分组");
            Require(dec.Approved == 0 && dec.AidSent == 0 && dec.AidArrived == late &&
                dec.End.AidTransit == 0 && dec.End.Unclaimed == waiting && dec.Elm.Relief == new SplitMoney(late),
                "在途款次月到达，待领款不自动发放");
            Require(nov.Elm.OffDays == 4 && dec.Elm.OffDays == 0 &&
                nov.Elm.FoodLoss == (freight ? .10m : .20m) && dec.Elm.FoodLoss == (freight ? .05m : .15m) &&
                nov.FreightCost == (freight ? 10 : 0) && dec.FreightCost == nov.FreightCost &&
                dec.End.PublicCash == beforeWinter.PublicCash - sent - 2 * nov.FreightCost, "粮源与专款");
            Require(jan.End == (dec.End with { Month = 13 }) && jan.Elm.Relief.Total == 0 &&
                jan.FreightCost == 0 && jan.Elm.FoodLoss == 0, "跨年不重拨");
        }

        foreach (int cut in new[] { 0, 2, 4 })
        foreach (int strike in new[] { 0, 4, 8 })
        foreach (int level in new[] { 0, 1, 2 })
        foreach (bool transfer in new[] { false, true })
        {
            var scenario = plan with { Cut = cut, Strike = strike, Mutual = level, Transfer = transfer };
            var aug = Step(beforeStrike, scenario);
            var sep = Step(aug.End, scenario);
            var oct = Step(sep.End, scenario);
            // 枚举原班表，独立核对实际停掉的班次。
            int off = Enumerable.Range(1, 24).Count(day =>
                (day - 1) % 12 >= 12 - cut / 2 || day >= 11 && day < 11 + strike);
            decimal local = (off - cut) * 25m * level;
            decimal fromElm = transfer ? (off - cut) * 10m : 0;
            Require(aug.Forge.OffDays == off && aug.OverlapDays == cut + strike - off &&
                aug.Forge.Mutual == new SplitMoney(local / 5, local * 4 / 5) &&
                aug.End.ForgeFund == beforeStrike.ForgeFund - local, "停工重合与本会实付");
            Require(aug.UnionSent == fromElm && aug.End.UnionTransit == fromElm &&
                aug.End.ElmFund == beforeStrike.ElmFund - fromElm && aug.UnionArrived == 0 &&
                sep.UnionSent == 0 && sep.UnionArrived == fromElm && sep.End.UnionTransit == 0 &&
                sep.Forge.Mutual.Total == fromElm && sep.End.ForgeFund == aug.End.ForgeFund &&
                oct.Forge.Mutual.Total == 0, "汇出、到账、实领各一次");
            Require(aug.Forge.Defer == .25m && aug.Forge.WageFactor == 1 &&
                sep.Forge.Defer == 0 && sep.Forge.OffDays == 0 && sep.Forge.WageFactor == 1.05m &&
                oct.Forge.WageFactor == 1.05m, "新约不补旧班，停工和延付不跨月重复");
        }

        var large = Close(beforeStrike, plan with { Strike = 8, Cut = 0 }, elm,
            forge with { Workers = 50_000, Heavy = 10_000, StandardPay = 1_200_000 });
        Require(large.End.ForgeFund == 0 && large.End.ElmFund == 0 &&
            large.Forge.Mutual.Total == beforeStrike.ForgeFund && large.UnionSent == beforeStrike.ElmFund,
            "储备耗尽，不能透支");
        var split = Close(beforeWinter, plan with { Relief = ReliefMode.Equal },
            elm with { Workers = 3, Heavy = 1, StandardPay = 72 }, forge);
        Require(split.Elm.Relief == new SplitMoney(1.33m, 2.67m), "均发有余数仍守恒");
        var rounded = Close(beforeStrike, plan, elm, forge with { StandardPay = 2400.22m });
        Require(rounded.Forge.Mutual.Total == 150.01m, "不得先舍入未上班次参考工钱再算补助");
        var lateOrder = Step(beforeWinter, plan with { Relief = ReliefMode.Late });
        var received = Step(lateOrder.End, plan with { Relief = ReliefMode.None });
        Require(received.Elm.Relief == new SplitMoney(80) && received.AidSent == 0, "停拨不取消在途款");
        var wired = Step(beforeStrike, plan);
        var handed = Step(wired.End, plan with { Transfer = false });
        Require(handed.Forge.Mutual.Total == wired.UnionSent && handed.UnionSent == 0, "已汇款不重作决定");

        var ledger = Open();
        var twoYears = plan with { Relief = ReliefMode.Late, Freight = true, Delay = false, Pact = false };
        for (int month = 1; month <= 24; month++)
        {
            var row = Step(ledger, twoYears);
            var replay = Step(ledger, twoYears);
            Require(row == (replay with { Notices = row.Notices }) && row.Notices.SequenceEqual(replay.Notices),
                "重放不得另起一笔收付");
            Require(row.End.Month == month && row.Elm.Month == month && row.Forge.Month == month &&
                row.Forge.WageFactor == 1 && row.Forge.Defer == 0 &&
                row.Elm.Mutual.Total == 0 && row.Forge.Relief.Total == 0, "月份、城市与未签约对照");
            ledger = row.End;
        }
        Require(ledger == new CivicState(24, 1100, 0, 0, 2970, 14850, 0), "两年余额");

        Reject(() => Step(ledger, plan));
        Reject(() => Step(Open() with { Month = -1 }, plan));
        Reject(() => Step(beforeStrike, plan with { Cut = 3 }));
        Reject(() => Step(beforeStrike, plan with { Strike = 9 }));
        Reject(() => Step(beforeStrike, plan with { Mutual = -1 }));
        Reject(() => Step(beforeWinter, plan with { Relief = (ReliefMode)99 }));
        Reject(() => Step(beforeWinter, plan with { Priority = (PaymentOrder)99 }));
        Reject(() => Close(beforeWinter, plan, forge, elm));
        Reject(() => Close(beforeWinter, plan, elm with { Heavy = 101 }, forge));
        Reject(() => Close(beforeWinter, plan, elm with { StandardPay = .005m }, forge));
        Reject(() => Close(beforeStrike, plan, elm, forge with { StandardPay = decimal.MaxValue }));
        Reject(() => Step(Open() with { PublicCash = -1 }, plan));
        Reject(() => Step(beforeWinter with { Month = 11, AidTransit = 80 }, plan));
        Reject(() => Step(beforeStrike with { Month = 20, UnionTransit = 10 }, plan));
        Reject(() => Close(beforeWinter, plan, elm with { Workers = 2000, Heavy = 400 }, forge));
        Reject(() => Close(beforeWinter, plan with { Freight = true },
            elm with { Workers = 1500, Heavy = 300 }, forge));

        static void Require(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException($"Civic 核账失败，{reason}。");
        }

        static void Reject(Action attempt)
        {
            try { attempt(); }
            catch (ArgumentException) { return; }
            catch (InvalidOperationException) { return; }
            throw new InvalidOperationException("Civic 未拒绝非法输入。");
        }
    }
}
