using System.Text.Json;
using Nolan.Core.Winter;
using static Nolan.Core.Winter.WinterNegotiation;
using static Nolan.Core.Winter.Role;

internal static class WinterNegotiationChecks
{
    public static void Run()
    {
        Dates();
        Cities();
        Work();
        Counter();
        Authority();
        Dismiss();
        Final();
        Linked();
        RestoreChecks();
    }

    private static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }
    private static bool May(NegotiationView v, string id) => v.Moves.Any(m => m.Id == id && m.Enabled);
    private static NegotiationView Act(NegotiationView v, string ids)
    {
        foreach (string id in ids.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            Check(May(v, id), $"第 {v.Day} 日不可办 {id}，当前 {v.Stage}，已办 {string.Join(' ', v.Save.Actions)}。");
            v = Apply(v.Save, id);
        }
        return v;
    }
    private static void Deny(NegotiationView v, string id)
    {
        Check(!May(v, id), "此刻不该有 " + id);
        try { Apply(v.Save, id); }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("核心仍接受越权动作 " + id);
    }
    private static void Invalid(NegotiationSave save)
    {
        try { Restore(save); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("错误存档通过了检查。");
    }
    private static NegotiationView RoundTrip(NegotiationView v)
    {
        var json = JsonSerializer.Serialize(v.Save);
        var restored = Restore(JsonSerializer.Deserialize<NegotiationSave>(json)!);
        Check(JsonSerializer.Serialize(restored) == JsonSerializer.Serialize(v), "重演与留档前不同。");
        return restored;
    }

    private static void Dates()
    {
        var start = Act(Start(), "offer next");
        Check(start is { Day: 14, Sent: 12, Answered: null, EventKey: "negJosef" }, "未在第 14 日停钟。");
        foreach (var id in new[] { "day", "next", "view", "offer", "refuse", "authorize" }) Deny(start, id);
        var again = RoundTrip(start);
        Deny(again, "next");
        var early = Act(again, "reserve refuse view visit next");
        Check(early is { Day: 15, Answered: 14, Answer: "拒绝", ElmLead: "公主", Josef: "reserve" } &&
            early.AnswerSource.Contains("拒函") && early.History.Count(s => s.Contains("拒函")) == 1, "答复在换城后重判。");
        Deny(Act(early, "view"), "offer");
        var no = Act(early, "next");
        Check(no.Inspected == 18 && !no.Ending.Closed && !no.Ending.BrokenPromise, "拒绝导致查验延期或虚构承诺。");
        var yes = Act(again, "study next");
        Check(yes is { Day: 15, Answered: 15, Answer: "接受", Promised: null, Signed: null, Delivered: null } &&
            yes.AnswerSource.Contains("到期") && yes.Josef == "study", "接受担保不应自动签署、交卷。");
        var breach = Act(yes, "promise next");
        Check(breach.OriginalBroken && breach.Ending.BrokenPromise && breach.Optional == "" && breach.Inspected == 18,
            "交卷承诺逾期与未接受的任务混在一起。");
        var late = Act(breach, "authorize deliver");
        Check(late.Ending.BrokenPromise && late.Delivered == 18 && late.Answered == 15, "迟交抹去了失约。");
        var sign = Act(yes, "promise authorize");
        Check(sign is { Signed: 15, Delivered: null, Ending: { Ruptured: true, Settled: true } }, "签名直接生成收讫。");
        Check(Act(sign, "deliver optional next") is { OriginalBroken: false, Optional: "Broken" }, "只交原件不能代发通知。");
        Check(Act(sign, "deliver optional notify next") is { Optional: "Kept", Ending.BrokenPromise: false },
            "已经单独履行的通知再次误期。");
        var none = Act(Start(), "next reserve next next");
        Check(none is { Sent: null, Answered: null, Inspected: 18, Answer: "", Ending.Closed: false },
            "没有提案也生成了答复或按时自动结束。");
        var absent = Act(Start("empty"), "next");
        Check(absent.Josef == "away" && !absent.Locked, "缺席者不能代表别人作答。");
    }

    private static void Cities()
    {
        var nine = Start();
        var few = Start("few");
        var more = Start("advantage");
        Check((nine.Oswin, nine.Ilena, nine.Neutral) == (9, 7, 4) &&
            (few.Oswin, few.Ilena, few.Neutral) == (7, 5, 8) &&
            (more.Oswin, more.Ilena, more.Neutral) == (9, 5, 6) &&
            nine.Lead == few.Lead && more.Lead == 4, "试排城市名册有误。");
        Check(May(nine, "delegate") && May(more, "delegate"), "8 城门槛未按总数检查。");
        Deny(few, "delegate");
        const string plain = "offer next study next";
        Check(Act(few, plain).Answer == "拒绝" && Act(nine, plain).Answer == "接受", "只按净领先判定。");
        const string objected = "offer view oppose next study next";
        Check(Act(more, objected).Answer == "接受" && Act(nine, objected).Answer == "拒绝", "只按绝对数量计议价。");
        Check(Act(nine, "delegate " + objected).Answer == "接受", "联署没有实际影响。");
        var altered = Act(nine, "offer next study view visit next");
        Check(altered is { Day: 15, Answer: "拒绝", Answered: 15, Oswin: 8, Ilena: 8 },
            "第 15 日应先计已到访再答复。");
    }

    private static void Work()
    {
        var start = Act(Start(), "offer fund view dispatch ledger wagons");
        Check(start.Tasks.Length == 4 && start.Tasks.Select(t => t.Owner).Distinct().Count() == 4 &&
            start.Tasks.All(t => t.Remaining > 0) && start is { PrimaryDays: 11, SecondaryDays: 5.5m },
            "危机接管或并行槽数有误。");
        Deny(start, "visit");
        var other = Act(start, "view");
        Deny(other, "recall");
        Check(other.Tasks.SequenceEqual(start.Tasks), "同一历史的对面进度不同。");
        var middle = Act(start, "day");
        Check(middle.Tasks.Length == 2 && middle.Tasks.All(t => t.Progress == 1 && t.Remaining == 1) &&
            middle.Cash == 1200 && !middle.Ending.Cooperated, "只备齐部门条件就付款。");
        var paid = Act(middle, "next study oppose next");
        Check(paid is { Cash: 1080, Budget: 120, Disagreed: true, Answer: "拒绝",
            Ending: { Ruptured: true, Cooperated: true } }, "合办、决裂、反对意见不能互相抵消。");
        var later = RoundTrip(Act(paid, "visit next next day day"));
        Check(later.History.Count(x => x.Contains("承运人收讫")) == 1 && later.Cash == paid.Cash &&
            later.PrimaryDays == start.PrimaryDays && later.SecondaryDays == start.SecondaryDays, "跨日或读档重复收益。");
        Deny(later, "dispatch");
        Check(!Act(Start(), "fund view dispatch wagons next next").Ending.Cooperated, "少财政清单仍付款。");
        Deny(Start("empty"), "fund");
        Deny(Start("short"), "fund");
        Deny(Act(Start("lost"), "view"), "ledger");
    }

    private static void Counter()
    {
        var old = Act(Start(), "view");
        foreach (var id in new[] { "receipt", "inquire", "refer", "fire", "guard", "confess" }) Deny(old, id);
        var payment = Act(Start("corrupt"), "view receipt");
        Check(payment.HasReceipt && !payment.Proven && payment.Points == 16, "回单只能证明收款人。");
        Deny(payment, "trace");
        var work = Act(payment, "inquire");
        Deny(work, "dispatch");
        var opposite = Act(work, "view");
        Check(opposite.Tasks.SequenceEqual(work.Tasks) && !opposite.HasReceipt && !opposite.Proven &&
            !opposite.Tabs[1].Detail.Contains("回单"), "在办进度不能送达证据。");
        var missing = Act(Start("missing"), "view receipt inquire next trace");
        Check(!missing.Proven && missing.HasReceipt, "未留存的交换原件不能恢复。");
        Deny(missing, "refer");
        var found = RoundTrip(Act(work, "next trace"));
        Check(found.Proven && found.HasReceipt && found.Points == 14, "两份真实凭据与专项调查应能印证。");
        var sealedFile = Act(found, "refer");
        Check(sealedFile.Referred && !sealedFile.HasReceipt && !Act(sealedFile, "view").Proven,
            "密呈不能把原件留在案头或公开。");
        var atRisk = Act(Start("corrupt"), "recall next study next next sign view inquire next");
        Check(atRisk.Ending.LostPower && !atRisk.Proven && !May(atRisk, "trace"), "失权后不能代公主查完专项。");
    }

    private static void Authority()
    {
        var last = Start("withdraw");
        Check(last.WithdrawalWork == 99 && last.Points == 17 && !last.Ending.LostPower, "99 点试案起点不对。");
        foreach (var id in new[] { "phase", "prestige", "trust", "depend" })
        {
            var cancel = Act(last, id);
            Check(cancel.WithdrawalWork == 0 && cancel.Tasks.Length == 0 && cancel.Points == 17 &&
                cancel.CanChair && !cancel.Ending.LostPower, "少一项必须立即清零且不退成本。" + id);
            Deny(cancel, "recall");
            var valid = Act(cancel, "restore");
            Check(valid.WithdrawalWork == 0 && valid.Tasks.Length == 0 && May(valid, "recall"), "恢复门槛不复工。");
            var restart = Act(valid, "recall");
            Check(restart.WithdrawalWork == 0 && restart.Tasks.Single().Remaining == 4 && restart.Points == 13 &&
                restart.History.Any(h => h.Contains("归零")), "重新开案不应续上原进度或忘记已发事件。");
        }
        var changed = Act(last, "view shift");
        var stopped = Act(last, "view counter");
        Check(stopped.WithdrawalWork == 0 && stopped.CanChair && stopped.Points == 18 &&
            !May(Act(stopped, "view"), "recall"), "公主主动反制未改变御前的成立条件。");
        Check(changed.WithdrawalWork == 99 && changed.Oswin == 8 && changed.Ilena == 8 &&
            changed.Tasks.Single().Remaining == 2, "只有一城易手不能取消撤令。");
        var delay = Act(last, "view stay next");
        Check(delay is { Day: 13, WithdrawalWork: 99, Ending.LostPower: false }, "筹备反制未延缓。");
        var prompt = RoundTrip(Act(last, "next"));
        Check(prompt is { WithdrawalWork: 100, EventKey: "negWithdraw", CanChair: true, WithdrawalSigned: null },
            "100 点自动签署。");
        Deny(prompt, "next");
        var shelf = Act(prompt, "shelve");
        Check(shelf.WithdrawalWork == 0 && shelf.CanChair && !shelf.Ending.LostPower, "搁置竟已失权。");
        var order = Act(prompt, "sign");
        Check(order is { WithdrawalSigned: 13, WithdrawalDue: 14, CanChair: true, Ending.LostPower: false },
            "签发当日提前失权。");
        var lost = Act(order, "next reserve view stay");
        Check(lost is { Day: 14, CanChair: false, Ending.LostPower: true } && May(lost, "council"),
            "生效后同一反制不能倒卷。");
        Deny(lost, "dispatch");
        var speaker = Act(lost, "council statement");
        Deny(speaker, "council");
        var alone = Act(Start("alone"), "view");
        Deny(alone, "council");
        Check(May(alone, "contact") && May(alone, "visit"), "卸任后仍可依个人关系办事。");
    }

    private static void Dismiss()
    {
        foreach (string mode in new[] { "direct", "report", "confirm" })
        {
            foreach (string condition in new[] { "phase", "prestige", "trust", "depend" })
                Deny(Act(Start(mode), condition), "recall");
            var prompt = Act(Start(mode), "recall next study next next");
            Check(prompt.EventKey == "negDismiss" && prompt.CanChair, "宰相不能靠撤销原敕令免职。");
            var request = Act(prompt, "sign");
            Check(request.WithdrawalDue == null && request.CanChair, "提出即免职。");
            if (mode != "direct") Deny(request, "order");
            if (mode == "report")
            {
                request = Act(request, "explain");
                Deny(request, "order");
                request = Act(request, "handover");
            }
            if (mode == "confirm")
            {
                var refused = Act(request, "vote");
                Deny(refused, "order");
                Deny(refused, "vote");
                Check(refused.CanChair && refused.History.Any(x => x.Contains("22 赞成")), "唱票结果未保存。");
                request = Act(request, "canvass vote");
                Check(request.History.Any(x => x.Contains("24 赞成")), "议员支持与城数混淆。");
            }
            var signed = Act(request, "order");
            Check(signed.CanChair && !signed.Ending.LostPower, "罢免令未生效即失权。");
            Check(Act(signed, "next").Ending.LostPower, "手续齐备并生效后仍在任。");
        }
    }

    private static void Final()
    {
        var future = Act(Start(), "offer next study next promise authorize deliver next");
        var standing = Act(Start(), "next study next next");
        Check(future.Day == standing.Day && future.Stage != standing.Stage && !standing.Ending.Settled,
            "同日不应强制处于同一阶段。");
        var still = Act(standing, "next next next next next next");
        Check(!still.Ending.Closed && May(still, "record"), "到了试排日数就强制结束。");
        var fixedPath = Act(future, "settle");
        Deny(fixedPath, "record");
        Deny(fixedPath, "recall");
        var must = RoundTrip(Act(fixedPath, "next"));
        Check(must.EventKey == "negLast", "最后接续少了必答。");
        Deny(must, "day");
        var end = Act(must, "meet next");
        Check(end.Moves.Length == 0 && end.Ending is { Closed: true, RealPower: true, Settled: true,
            Ruptured: true, Direction: "settle" } && end.Success == true, "强制接续不应代办退位。");
        var fail = Act(standing, "compact next letter next");
        Check(fail.Success == false && fail.Ending is { Closed: true, Settled: false }, "不能凭城数担保行动必成。");
        var outOfOffice = Act(Start("lost"), "next reserve next next record next letter next");
        Check(outOfOffice.Ending is { LostPower: true, RealPower: true }, "此前失权不能让下一任君主丧失实权。");
    }

    private static HearingPath Path(int mandate = 0, bool promised = false)
    {
        var run = new HearingPath(new(Mandate: mandate, Promised: promised), Oswin).Prepare(true, false);
        while (run.Phase < 14) run = run.CanSign ? run.Sign("house") : run.Step();
        return run.Act("seal").Act("sign").Act("first");
    }

    private static void Linked()
    {
        var first = Path();
        Invalid(new(1, "linked", first, []));
        var second = first.Act("second").LocalAct("白榆:envoy", 17);
        var native = second.CityTable().Board;
        var now = RoundTrip(Start(source: second));
        Check(now.Points == second.Cabinet().Points && now.PrimaryDays == second.Cabinet().PrimaryDays &&
            now.SecondaryDays == second.Cabinet().SecondaryDays &&
            (now.Oswin, now.Ilena, now.Neutral) == (native.Oswin, native.Ilena, native.Neutral),
            "起案另算地方倾向、费用或冻结进度。");
        var settled = second.Act("accord").Act("list").Act("finish").LocalAct("terms").Act("report");
        var agreed = Start(source: settled);
        Check(agreed.Ending.Settled && agreed.Tabs[0].Detail.Contains("中央议会") && agreed.Delivered == null,
            "按原卷和解以后仍不能冒作已经送达。");
        Deny(agreed, "offer");
        Deny(agreed, "visit");
        var submitted = RoundTrip(Start(source: settled.Act("transfer")));
        Deny(submitted, "deliver");
        var finished = RoundTrip(Start(source: settled.Act("transfer").Act("investigate")));
        Check(finished.Inspected == 12 && Act(finished, "next study next next").Inspected == 12, "已经查验的旧案重复查验。");
        Check(submitted.Ending.Ruptured && submitted.Points == settled.Act("transfer").Cabinet().Points,
            "已交卷的历史不能撤销政治决裂或重复扣费。");
        var old = Act(Start(source: Path(2).Act("second")), "view");
        Check(old.Ending.LostPower && May(old, "council"), "原卷失权与议长身份未继承。");
        Check(Act(Start(source: Path(1).Act("second")), "recall next next study next next").EventKey == "negDismiss",
            "未采用实际相位。");
        var due = Path(promised: true).Act("second").Act("contest").Act("guard").Act("finish").Act("reserve")
            .Entrust(Ilena).Act("keep").Act("finish").Entrust(Oswin).Act("consult");
        var existing = Start(source: due);
        Check(Act(existing, "old").Points == existing.Points, "给白榆送旧表不再收一笔费用。");
        Check(Act(existing, "next study next next day").Ending.BrokenPromise, "旧表超期被遗忘。");
        Check(second.Cabinet().Points == now.Points && !second.Cabinet().Settled, "演练回写了听证卷。");
    }

    private static void RestoreChecks()
    {
        var initial = Start().Save;
        Invalid(initial with { Version = 2 });
        Invalid(initial with { Scenario = "linked" });
        Invalid(initial with { Actions = [null!] });
        Invalid(initial with { Actions = ["sign"] });
        Invalid(initial with { Actions = ["next", "next"] });
        Invalid(initial with { Actions = ["offer", "offer"] });
        Invalid(initial with { Actions = ["view", "inquire"] });
        Invalid(initial with { Actions = ["next", "study", "next", "next", "record", "next", "letter", "next", "next"] });
        Invalid(new(1, "linked", Path().Act("second") with { Phase = 13 }, []));
        foreach (var item in Cases) RoundTrip(Start(item.Id));
    }
}
