using Nolan.Core.Chance;
using static Nolan.Core.Winter.Politics.PolicyProgram;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

namespace Nolan.Core.Winter.Politics;

public sealed record EndingMove(string Id, string Label);
public sealed record EndingWorkshop(string Title, string Detail, string[] History, EndingMove[] Choices, bool Closed, string Route)
{
    public BanNode[] CrisisTree { get; init; } = [];
}

public static partial class WinterCabinet
{
    /// <summary>每次从独立的白榆议场重放。只接受屏幕当前列出的动作，终局没有任何治理入口。</summary>
    public static EndingWorkshop Endings(params string[] actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        var run = new EndingRun();
        var history = new List<string>();
        var screen = run.Read();
        foreach (var action in actions)
        {
            var choice = screen.Choices.SingleOrDefault(c => c.Id == action) ??
                throw new ArgumentException("That action is unavailable in this sitting.", nameof(actions));
            history.Add(choice.Label);
            run.Choose(action);
            screen = run.Read();
        }
        return screen with { History = [.. history], CrisisTree = run.Preview() };
    }

    private enum Question { None, Alternate, Defeat, Tie, Ban, Sole }

    private sealed class EndingRun
    {
        private RoyalPolitics court;
        private Question question;
        private long banMinute;

        internal EndingRun()
        {
            // 另一条试排。整顿国策已完成，白榆追加案刚收件，冬运与仓储有十日、五日有效工作量。
            var opening = new DateOnly(Epoch.Year, 11, 10);
            long minute = (opening.DayNumber - Epoch.DayNumber) * Day;
            var plan = new PolicyProgram(Rates).Start(Mandate).AdvanceTo(Mandate.WorkMinutes)
                .CompleteByEvent(new(PolicyIds.BanPowers, "整顿吏治", Day, true))
                .AdvanceTo(minute - 10 * Day).Start(Shipping).Start(Storage).AdvanceTo(minute);
            var book = new Legislature(Opening, opening, 100, ReturnPrices).File(Relief, "winter-register", Motion.Supplement);
            court = new RoyalPolitics(plan, book, new ChanceSession(1).Capture(), CityCouncils);
        }

        private Act Bill => court.Parliament.Bills[Relief];
        private long CrisisDays => (court.Program.Minute - banMinute) / Day;
        private string Route => court.Dissolved ? "one" : court.Ending == PoliticalEnding.None ? "open" : "ban";
        private string Delivery => Bill.Signed.HasValue ? "追加案已经签署，尚无到户回报。" : "追加案没有签署，支出仍无依据。";

        internal BanNode[] Preview() => Route == "ban" ? BanTree.Read(court) : [];

        private EndingWorkshop Page(string title, string detail, params EndingMove[] choices) =>
            new(title, detail, [], choices, court.ChapterClosed, Route);

        internal EndingWorkshop Read()
        {
            var house = court.Parliament.House;
            switch (question)
            {
                case Question.Alternate:
                    return Page("换一组建党票向", "同一份建党提案，改变交涉结果再交给在任议员。也可以就此搁置，继续审理白榆冬赈。",
                        new("loss", "交涉未成，提交议案"), new("tie", "多争取一票再提交"),
                        new("decline", "搁置建党"), new("cancel", "回到议场"));
                case Question.Defeat:
                    return Page("建党案遭到否决", FoundVote() + "公开提案已使党团警惕。若强行建党，今后的交涉代价还会增加。",
                        new("accept", "接受议会否决"), new("force", "强行建党"));
                case Question.Tie:
                    if (court.FoundingAdviceReceived)
                        return Page("伊蕾娜把表决单推了回来", FoundVote() +
                            "“哥哥，敕令让我主持政务会议，这一票我不能代投。今天若是旁人要建党，你会准他给自己投票吗？我劝你回避。”",
                            new("recuse", "听从劝告，回避决胜"), new("insist", "仍由皇帝投决胜赞成票"));
                    return Page("皇帝能为自己投票吗？", FoundVote() + "此处试演回避后暂不建党，以及皇帝坚持投赞成票两种结果。也可以先听听伊蕾娜的意见。",
                        new("recuse", "回避这次决胜"), new("insist", "坚持投决胜赞成票"), new("advice", "听听伊蕾娜的意见"));
                case Question.Ban:
                    var offer = court.PreviewBan(Reform);
                    return Page("取缔令尚未签发",
                        $"议政党占 {house.CountParty(Reform)} 席，签令将消耗 {offer.Cost} 威望，冻结在办国策。{offer.Warning}现在仍可放下这份敕令。",
                        new("cancel", "暂不签发"), new("confirm", "确认取缔，进入不可逆终局"));
                case Question.Sole:
                    return Page("最后一次征询",
                        "白榆又送来一份请愿，要求绕开议会办理冬赈。若采纳一党专政主张，尚未建党时将先完成改组，随后只留新党，解散中央议会。确认后不可撤回，议事录只供查阅。",
                        new("cancel", "维持议会"), new("confirm", "确认一党专政，解散议会"));
            }

            if (court.Dissolved)
                return Page("议会解散 · 只读尾声",
                    $"政体改为威权君主专制，皇帝所建的新党成为唯一合法政党。御前派改组时有 {court.Retained} 人留任。议事录封存，不能再排议程。{Delivery}");
            if (Route == "ban")
                return BanPage();
            if (court.FoundingChoice == null)
                return Page("白榆的追加案刚送到",
                    $"这一场演练中，{house.Roster.IncumbentCount} 名议员在任，御前派占 {house.CountParty(Crown)} 席。皇帝已有整顿权限。御前有人提议建党，也有人递上一份取缔议政党的敕令。",
                    new("found", "公开建党，交议会表决"), new("plan", "先私下筹划建党"),
                    new("other", "改试另一组建党票向"), new("ban", "查看取缔令"));
            return SittingPage();
        }

        private string FoundVote()
        {
            var vote = court.FoundingVote!;
            return $"{vote.Yes} 票赞成，{vote.No} 票反对。";
        }

        private EndingWorkshop SittingPage()
        {
            string title = court.CrownReorganized ? "新党成立，议会照常开会" :
                court.FoundingChoice == FoundingPlan.Consider ? "筹划留在御前" : "议会仍在";
            string detail = court.FoundingChoice == FoundingPlan.Public ? FoundVote() : "没有公开表决。";
            if (court.ClaimedCastingVote is bool insisted)
            {
                detail += insisted ? "皇帝投了决胜赞成票。" : "皇帝回避，提案暂搁。";
                if (court.FoundingAdviceReceived)
                    detail += (insisted ? "伊蕾娜没再开口。" : "伊蕾娜向哥哥点了点头。") +
                        $"兄妹信任 {court.SiblingTrustChange:+0;−0;0}（试值）。";
            }
            if (court.CrownReorganized)
                detail += $"原御前派 {Opening.CountParty(Crown)} 人中 {court.Retained} 人留任。";
            detail += $"在任 {court.Parliament.House.Roster.IncumbentCount} 人，原价 100 的交涉现需 {court.PriceOfTalk(100):0}。";

            var moves = new List<EndingMove>();
            if (Bill.Stage == ActStage.Filed)
            {
                detail += "白榆追加案仍可审议。";
                moves.Add(new("debate", "照常审议白榆追加案"));
            }
            else
            {
                var division = Bill.Record.Single().Division;
                detail += $"冬赈案 {division.Yes} 票赞成、{division.No} 票反对。";
                if (Bill.Stage == ActStage.Assent)
                    moves.Add(new("sign", "签署追加案"));
                else
                    detail += Delivery;
            }
            if (court.AutocracyPrecondition)
                moves.Add(new("one", "听取一党专政主张"));
            if (court.PreviewBan(Reform).Available)
                moves.Add(new("ban", "查看取缔令"));
            if (court.ActiveConsequences.Length > 0 && Bill.Stage == ActStage.Filed)
                moves.Add(court.ActiveConsequences[0].StageId == "fading" ?
                    new("wait", "再看三十日后的议场") : new("wait", "再看六十日后的议场"));
            return Page(title, detail, [.. moves]);
        }

        private string LeaderNote() => court.Disposition switch
        {
            LeaderDisposition.Free => "何塞尔仍可自由活动，亲自接下了白榆的来信。",
            LeaderDisposition.Retire => "何塞尔退出政坛，署名栏里只留下一道墨线。",
            LeaderDisposition.Arrest => "何塞尔被捕，寄给他的那份回函无人签收。",
            _ => throw new InvalidOperationException("Leader's position is undecided.")
        };

        private EndingWorkshop BanPage()
        {
            var house = court.Parliament.House;
            if (court.Disposition == null)
                return Page("取缔令生效 · 议席出缺",
                    $"危机第 {CrisisDays} 日，威望余 {court.Parliament.Prestige}。现有法定 {house.Roster.StatutorySeatCount} 席，在任 {house.Roster.IncumbentCount} 人，{house.Vacancies.Count} 席暂缺。诸城已撤去议政党席位。如何处置何塞尔？",
                    new("free", "允许自由活动"), new("retire", "要求退出政坛"), new("arrest", "下令逮捕"));
            if (court.Ending == PoliticalEnding.ChooseDirection)
                return Page("三条路，只能择其一", LeaderNote() + "选定一个方向后，其余方向永久关闭。此后只能阅读记录，无法撤回或改道。",
                    [.. BanRoutes.Select(r => new EndingMove(r.Id, r.Sequence[0].Name))]);
            if (court.Ending == PoliticalEnding.BanEnded)
            {
                string last = court.Direction switch
                {
                    "return" => "会场重新开门，补助案的席签还在桌上。",
                    "local" => "诸城将名单送到。议事员把仍待补齐的席位圈了起来。",
                    "chair" => "公主交回汇总的卷宗，签批栏仍留给有权签字的人。",
                    _ => throw new InvalidOperationException("No selected route.")
                };
                return Page("未完的冬赈案 · 只读尾声", $"第 {CrisisDays} 日。{last}{LeaderNote()}{Delivery}原国策不再恢复。");
            }

            var active = court.Program.RunningFirst!.Focus;
            var choices = new List<EndingMove>();
            if (!court.Program.EndingChain.IsEmpty)
                choices.Add(new("next", "读下一段"));
            choices.Add(new("finish", "读到尾声"));
            return Page($"第 {CrisisDays} 日 · {active.Name}",
                $"当前一段需 {active.WorkMinutes / Day} 日，后续还有 {court.Program.EndingChain.Length} 段。危机国策连续推进。{LeaderNote()}方向已经锁定，常规施政暂停。", [.. choices]);
        }

        internal void Choose(string id)
        {
            var prior = question;
            question = Question.None;
            switch (id)
            {
                case "cancel" or "accept": break;
                case "other": question = Question.Alternate; break;
                case "plan": court = court.Found(FoundingPlan.Consider); break;
                case "decline": court = court.Found(FoundingPlan.Decline); break;
                case "found": court = court.Found(FoundingPlan.Public, RoutineVotes); break;
                case "loss":
                    court = court.Found(FoundingPlan.Public, BaseVotes);
                    question = Question.Defeat;
                    break;
                case "tie":
                    court = court.Found(FoundingPlan.Public, BaseVotes.SetItem(Swing, Ballot.Yes));
                    question = Question.Tie;
                    break;
                case "force": court = court.OverrideDefeat(); break;
                case "advice":
                    court = court.HearFoundingAdvice();
                    question = Question.Tie;
                    break;
                case "recuse" or "insist": court = court.ResolveFoundingTie(id == "insist"); break;
                case "debate": court = court.HearRelief(); break;
                case "sign": court = court.SignRelief(); break;
                case "wait":
                    long days = court.ActiveConsequences[0].StageId == "fading" ? 30 : 60;
                    court = court.AdvanceTo(court.Program.Minute + days * Day);
                    break;
                case "ban": question = Question.Ban; break;
                case "one": question = Question.Sole; break;
                case "confirm" when prior == Question.Sole:
                    // 本演练的后续关键事件是新收到的请愿。只有明确选择才执行政体变更。
                    court = court.DeclareSoleParty(prolongedBreakdown: false, turningPoint: true, confirmed: true);
                    break;
                case "confirm" when prior == Question.Ban:
                    banMinute = court.Program.Minute;
                    court = court.Ban(Reform, true).AdvanceTo(banMinute + BanOpening.WorkMinutes);
                    break;
                case "free" or "retire" or "arrest":
                    court = court.DecideLeader(id switch
                    {
                        "free" => LeaderDisposition.Free, "retire" => LeaderDisposition.Retire, _ => LeaderDisposition.Arrest
                    });
                    break;
                case "return" or "local" or "chair":
                    court = court.ChooseDirection(id, court.Disposition!.Value);
                    break;
                case "next" or "finish":
                    long remaining = court.Program.RunningFirst!.MinutesUntilDone(true);
                    if (id == "finish")
                        remaining += court.Program.EndingChain.Sum(n => n.WorkMinutes);
                    court = court.AdvanceTo(court.Program.Minute + remaining);
                    break;
                default: throw new InvalidOperationException("Unrecognized workshop decision.");
            }
        }
    }
}
