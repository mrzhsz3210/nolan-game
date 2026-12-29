using Nolan.Core.Focus;
using System.Text.Json;
static class Checks
{
    public static void Run(Node[] nodes)
    {
        int count = 0;
        void Assert(bool ok, string name)
        {
            if (!ok) throw new Exception("未通过 " + name);
            count++;
        }
        void Reject(Action a, string label)
        {
            try { a(); } catch (InvalidOperationException) { count++; return; }
            throw new Exception("错误放行 " + label);
        }
        Assert(nodes.All(n => !string.IsNullOrWhiteSpace(n.Copy) && !string.IsNullOrWhiteSpace(n.Finish) && !string.IsNullOrWhiteSpace(n.Purpose)), "三段文案齐全");
        foreach (var g in nodes.GroupBy(n => n.Tree)) Console.WriteLine($"{g.Key} {g.Count()} · {g.Sum(n => n.Groups.Length)} 组");
        var issues = Review.Check(nodes);
        foreach (var i in issues.Take(25)) Console.WriteLine($"{i.Id} {i.Reason}");
        Assert(!issues.Any(i => i.Error), "内容检查");
        Node Test(string id, int days = 4) => new(id, "奥斯温", "验证", id, days, "检查");
        var a = Test("A") with { Mutex = "施工", Cost = 20 };
        var b = Test("B") with { Mutex = "施工" };
        var c = Test("C") with { Cost = 20 };
        var w = Test("Writ", 0) with { Kind = "叙事" };
        var s = new FocusSession([a, b, c, w], "奥斯温");
        s.Apply(new("start", "A"));
        Reject(() => s.Apply(new("start", "B")), "互斥");
        Reject(() => s.Apply(new("start", "C")), "资源复核");
        s.Apply(new("queue", "C"));
        Assert(s.Points == 10 && s.Queue.Contains("C"), "候办不扣费");
        s.Apply(new("days", "", 11));
        Assert(s.Jobs.Single().Id == "C", "恢复资格后补位");
        Assert(Review.Check([a, b, c with { All = ["A", "B"] }]).Any(i => i.Error), "互斥路径");
        Assert(Review.Check([a with { All = ["C"] }, c with { All = ["A"] }]).Any(i => i.Error), "循环");
        var q = Test("Q") with { Groups = [new(50, "答复", [new("甲", "左"), new("乙")])] };
        var r = Test("R", 2) with { Groups = [new(50, "复核", [new("丙", Forbid: "左"), new("丁")])] };
        s = new([q, r, w], "奥斯温");
        s.Apply(new("start", "Q")); s.Apply(new("start", "R")); s.Apply(new("days", "", 20));
        Assert(s.Pending?.Id == "Q" && s.Day == "1028-01-03", "同刻先受理先问");
        s.Apply(new("answer", "Q", 0)); Assert(s.Pending!.Allowed.SequenceEqual([1]), "答后复核");
        s.Apply(new("answer", "R", 1)); s.Apply(new("swap")); Reject(() => s.Apply(new("swap")), "冷却");
        s.Apply(new("crisis", "", 1)); var old = s.Points; s.Apply(new("days", "", 2));
        Assert(s.Points == old + 2 && s.Jobs[0].HalfDays == 4, "冻结不收费");
        s.Apply(new("crisis", "", 0)); s.Apply(new("days", "", 1));
        Assert(s.Done.Contains("R") && s.Jobs.Single().Slot == 0 && s.Jobs.Single().HalfDays == 5, "换位升位");
        s = new([w, Test("X", 2), Test("Y", 6), Test("Z", 2) with { Kind = "强制" }], "奥斯温");
        s.Apply(new("start", "X")); s.Apply(new("start", "Y")); s.Apply(new("insert", "Z", 0, "X")); s.Apply(new("days", "", 2));
        Assert(s.Jobs[0].Slot == 0 && s.Jobs[0].HalfDays == 0 && s.Jobs[1].HalfDays == 2, "强制插入恢复");
        s.Apply(new("fact", "完全收权", 1)); s.Apply(new("days", "", 2));
        Assert(s.Jobs.Single().Slot == 0 && s.Jobs.Single().HalfDays == 2, "收权冻结后升位");
        foreach (var tree in nodes.Select(n => n.Tree).Distinct())
            foreach (var route in tree == "卡拉" ? new[] { "成立", "受限", "地下", "再议", "终局", "大会" } : tree == "伊蕾娜" ? new[] { "开局", "交接" } : new[] { "开局", "北进", "两令", "修宪", "取缔" })
            {
                var orders = Examples.Build(nodes, tree, route);
                var sim = new FocusSession(nodes, tree);
                foreach (var o in orders) sim.Apply(o);
                Console.WriteLine($"{tree} {route} · {sim.Day} · {sim.Done.Count} 已办");
                var replay = new FocusSession(nodes, tree);
                foreach (var o in JsonSerializer.Deserialize<Order[]>(JsonSerializer.Serialize(orders))!) replay.Apply(o);
                Assert(JsonSerializer.Serialize(sim.Snapshot()) == JsonSerializer.Serialize(replay.Snapshot()), "重放 " + route);
                if (route == "取缔")
                {
                    foreach (var first in new[] { "WB11", "WB21", "WB31" })
                    {
                        var attempt = new FocusSession(nodes, tree);
                        foreach (var cmd in orders) attempt.Apply(cmd);
                        attempt.Apply(new("start", first));
                        attempt.Apply(new("days", "", 161));
                        Assert(attempt.Done.Contains("WBanEnd") && attempt.Ended &&
                            attempt.Done.Count(id => id is "WB11" or "WB21" or "WB31") == 1, "取缔互斥终局 " + first);
                    }
                }
                if (route == "修宪") Assert(sim.Pending?.Id == "WCabinet", "修正案等待本人作答");
                if (route is "两令" or "北进")
                {
                    Assert(sim.Ended && sim.Day == "1036-11-19" && sim.Done.Contains("WClash") == (route == "两令") &&
                        sim.Done.Contains("WNorth") == (route == "北进"), "交接 " + route);
                }
                if (tree == "奥斯温" && route == "开局") Assert(sim.Done.IsSupersetOf(["WT01", "WG01"]) && sim.Day == "1028-08-13", "双槽同日");
                if (tree == "伊蕾娜" && route == "开局") Assert(sim.Done.Contains("IHomeVisit") && sim.Slots == 2, "户籍");
                if (route == "交接") Assert(sim.Done.Contains("IThird") && sim.Slots == 3, "实绩第三槽");
                if (route == "再议")
                {
                    Assert(sim.CanReconsider, "暂缓后允许再议");
                    sim.Apply(new("reconsider", "", 1));
                    Assert(sim.Inspect(nodes.Single(n => n.Id == "K32")).CanStart, "只开放不强行执行");
                    sim.Apply(new("fact", "退位交接", 1));
                    Reject(() => sim.Apply(new("execute", "K32")), "窗口已关闭");
                }
                if (route == "成立")
                {
                    Assert(sim.Pending?.Id == "K14" && sim.Slots == 1, "六问");
                    while (!sim.Done.Contains("K14"))
                    {
                        if (sim.Pending != null) sim.Apply(new("answer", "K14", 0));
                        else sim.Apply(new("days", "", 1));
                    }
                    Assert(sim.Day == "1031-09-01" && sim.Slots == 2 && sim.Cap == 80, "正式成立");
                    Assert(nodes.Count(n => "著报组会助".Contains(n.Id[0]) && n.Tree == "卡拉" && sim.Inspect(n).CanStart) == 10, "十个入口");
                }
                if (route is "受限" or "地下")
                    Assert(sim.Day == "1035-03-07" && sim.Done.Contains("K23") && sim.Done.Contains("K25") == (route == "地下"), "冬季126日");
                if (route == "终局")
                {
                    Reject(() => sim.Apply(new("queue", "K32")), "终局不能排队");
                    Reject(() => sim.Apply(new("start", "K32")), "终局二次确认");
                    sim.Apply(new("execute", "K32")); Reject(() => sim.Apply(new("cancel", "K32")), "不可撤销");
                    sim.Apply(new("days", "", 35)); Assert(sim.Done.Contains("末4") && sim.Ended, "五段终局");
                }
                if (route == "大会") Assert(sim.Ended && sim.Done.Contains("大会") && sim.Day == "1037-10-16", "开幕");
            }
        if (nodes.Any(n => n.Tree == "伊蕾娜"))
        {
            var ir = new FocusSession(nodes, "伊蕾娜");
            void To(string date)
            {
                while (ir.Day != date)
                    ir.Apply(new("days", "", DateOnly.ParseExact(date, "yyyy-MM-dd").DayNumber - DateOnly.ParseExact(ir.Day, "yyyy-MM-dd").DayNumber));
            }
            void Facts(params string[] ids) { foreach (var id in ids) ir.Apply(new("fact", id, 1)); }
            To("1035-11-06"); Facts("议会案胜出", "封存令送达");
            To("1036-02-01"); Facts("未发生两令冲突", "北进正式决裂");
            Assert(ir.Done.Contains("IH14") && !ir.Done.Contains("IH10"), "一令未达仍可北进决裂");
            Facts("调卷决议送达"); Assert(!ir.Done.Contains("IH10"), "不能再次决裂");
            To("1036-07-02"); ir.Apply(new("start", "IC01")); Facts("退位书亲署");
            var frozen = ir.Jobs.Single().HalfDays;
            ir.Apply(new("days", "", 45));
            Assert(ir.Done.Contains("IInk") && ir.Pending == null && ir.Jobs.Single().HalfDays == frozen, "亲署后停止政务");
            Facts("用玺载时", "法院核验", "议会登记", "所载时刻已到"); Assert(ir.Ended, "亲署后可以交接");
            ir = new(nodes, "伊蕾娜"); To("1035-11-06"); Facts("议会案胜出", "封存令送达", "调卷决议送达");
            To("1036-02-01"); Facts("未发生两令冲突", "北进正式决裂");
            Assert(ir.Done.Contains("IH10") && !ir.Done.Contains("IH14"), "两令俱收后排除北进");
        }
        if (nodes.Any(n => n.Tree == "奥斯温"))
        {
            var os = new FocusSession(nodes, "奥斯温");
            Status Look(string id) => os.Inspect(nodes.Single(n => n.Id == id));
            Assert(Look("WFuture").Visible && Look("WJ01").Visible && !Look("WJ03").Visible && !Look("WClash").Visible, "常规预展与秘密分支");
            os.Apply(new("days", "", 45));
            Assert(os.Day == "1028-01-08", "敕令预留");
            os.Apply(new("start", "Writ")); os.Apply(new("days", "", 42));
            Assert(os.Day == "1028-02-19" && os.Slots == 2, "最迟敕令");
            os.Apply(new("days", "", 120 - 28));
            os.Apply(new("start", "Works")); os.Apply(new("start", "Bank"));
            os.Apply(new("days", "", 28));
            Assert(os.Day == "1028-06-18" && os.Done.IsSupersetOf(["Gold", "Works", "Bank", "Academy"]) &&
                os.Log.Any(e => e.Id == "Works" && e.Text.StartsWith("完成")) && os.Log.Count(e => e.Text.StartsWith("保障开放")) == 2, "转段同日先结清再保障");
            os.Apply(new("start", "WG01")); os.Apply(new("fact", "首年核查", 1));
            Assert(os.Done.Contains("WG01") && os.Jobs.Count == 0, "接续在办监察");
            foreach (var key in nodes.Single(n => n.Id == "WRecall").Facts) os.Apply(new("fact", key, 1));
            os.Apply(new("crisis", "", 1)); os.Apply(new("start", "WRecall")); os.Apply(new("days", "", 3));
            os.Apply(new("fact", "威望足额", 0)); os.Apply(new("fact", "威望足额", 1));
            Assert(os.Jobs.Count == 0 && !os.Done.Contains("WRecall"), "持续资格丢失不恢复进度");
        }
        if (nodes.Any(n => n.Tree == "卡拉"))
        {
            var k = new FocusSession(nodes, "卡拉");
            var cards = nodes.Where(n => n.Tree == "卡拉" && n.Kind != "叙事" && k.Inspect(n).Visible).ToArray();
            Assert(cards.Length == 8 && !cards.Any(n => n.Id == "K32"), "开局三项历史与五项自由发展");
            var post = nodes.Where(n => n.Tree == "卡拉" && n.Id.Length == 3 && "著报组会助".Contains(n.Id[0])).ToArray();
            Assert(post.Length == 80 && post.Sum(n => n.Days) == 5040, "建党后工期");
            var bonuses = post.Where(n => n.Income || n.Storage).Select(n => n with { All = [], Any = [], Facts = [], Date = "", Show = "", Days = 1 }).ToArray();
            k = new([.. bonuses, new Node("K14", "卡拉", "成立", "成立", 56, "试算") { Kind = "亲办" }], "卡拉");
            k.Apply(new("days", "", 1283)); k.Apply(new("start", "K14")); k.Apply(new("days", "", 56));
            foreach (var n in bonuses) { k.Apply(new("start", n.Id)); k.Apply(new("days", "", 1)); }
            Assert(k.Cap == 100 && k.Income == 1.2m && k.Done.Count == 11, "收入和储量分别封顶");
        }
        foreach (var chapter in nodes.Select(n => n.Tree).Distinct())
            Console.WriteLine(chapter + JsonSerializer.Serialize(Pacing.Compare(nodes, chapter, new())));
        Console.WriteLine($"通过 {count} 项检查");
    }
}
