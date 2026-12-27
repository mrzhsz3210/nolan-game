namespace Nolan.Core.Winter.Office;

public sealed record ReformChoice(string Id, string Label);
public sealed record ReformView(string Title, string Detail, string[] History, ReformChoice[] Choices);

public static partial class WinterOffice
{
    /// <summary>
    /// 独立对照。按顺序重放当前支线的选项编号，空数组回到起点。
    /// 前篇已决的支线只给伊蕾娜安排行动，永远不让她替奥斯温签字或更改撤令。
    /// </summary>
    public static ReformView Reform(params string[] actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        var workshop = new ReformWorkshop();
        foreach (string action in actions) workshop.Choose(action);
        return workshop.View();
    }

    private sealed partial class ReformWorkshop
    {
        private readonly Dictionary<string, (string Text, Func<bool> Run)> _options = [];
        private readonly List<string> _history = [];
        private string _route = "";
        private string? _result;
        private CivilService? _clerks;
        private CivilRoll? _poll;
        private DecreeSession? _court;

        public void Choose(string action)
        {
            View();
            if (string.IsNullOrWhiteSpace(action) || !_options.TryGetValue(action, out var option))
                throw new ArgumentException("这条选择在当前经历中未开放。", nameof(action));
            if (!option.Run()) throw new InvalidOperationException("演练所需的条件已经变化。");
            _history.Add(option.Text);
        }

        private void Add(string id, string label, Func<bool> run) => _options.Add(id, (label, run));
        private bool Finish(string result)
        {
            _result = result;
            return true;
        }

        public ReformView View()
        {
            _options.Clear();
            string title = _route switch
            {
                "civil" => "维廷根 · 港务岗位",
                "rail" => _bridge?.Waiting == true ? "谷桥算在哪一份预算里？" : "三城铁路会谈",
                "crown" => "奥斯温 · 御前呈件",
                "speaker" or "citizen" => "伊蕾娜 · 签收撤令",
                _ => "行政改革 · 独立演练"
            };
            string detail = _result ?? (_route switch
            {
                "civil" => Examine(_clerks!),
                "rail" => Railway(),
                "crown" => Decide(_court!),
                "speaker" or "citizen" => Receive(_court!),
                _ => Enter()
            });
            return new(title, detail, [.. _history],
                _options.Select(p => new ReformChoice(p.Key, p.Value.Text)).ToArray());
        }

        private string Enter()
        {
            void Route(string id, string label) => Add(id, label, () =>
            {
                _route = id;
                if (id == "civil") _clerks = PortExam();
                else _court = TrialCourt(id != "crown", speaker: id == "speaker");
                return true;
            });
            Route("civil", "维廷根 · 从考试到换届");
            Route("crown", "奥斯温 · 决定是否收权");
            Route("speaker", "伊蕾娜 · 仍任洛维恩议长");
            Route("citizen", "伊蕾娜 · 已卸任议长");
            Add("rail", "伊蕾娜 · 三城铁路会谈", () => { _route = "rail"; return true; });
            return "选一份独立的试演记录。两份伊蕾娜记录沿用同一张已签的撤令，只改变她是否仍担任地方议长。这里的安排不写入白榆冬赈。";
        }

        private string Examine(CivilService city)
        {
            if (_poll == null)
            {
                Add("appoint", "依法任用，半月后到岗", () => (_poll = PollPort(city, true)) != null);
                Add("private", "保留合格记录，继续在货栈工作", () => (_poll = PollPort(city, false)) != null);
                return "维廷根试行承认实务经历的任职资格。货栈工人考试合格，一名学生仍在读书。两人都没有在本城任职。两个月后举行官员互选。";
            }
            Add("next", "查看四年后扩权施行的一届", () =>
            {
                city.AdvanceTo(_poll.NextElection);
                var next = city.RegisterElection(Port)!;
                return Finish($"新法已经施行。两人中有 {next.Electors.Length} 人可投票，具备在职官员资格的有 {next.Officials.Length} 人。上届仍按旧资格登记，未追补选票。");
            });
            return $"换届日到了。两人中有 {_poll.Officials.Length} 人在本城任职且具备互选资格。已自动支付 {city.AdministrativeExpense} 洛朗薪俸，等额计入公职人员的家庭收入。";
        }

        private string Decide(DecreeSession court)
        {
            var desk = court.Desk;
            bool eligible = court.Inspect(true) == WithdrawalBlock.None;
            if (!eligible) Add("review", "亲阅专项呈件，花 4 点政治点数", () => ReviewAtCourt(court));
            if (!desk.Mandate.RestrictedRecords)
                Add("military", "另敕限制军需材料调阅", () => court.Limit(DecreeLimit.MilitaryRecords, true));
            if (desk.Mandate.CanSign("winter"))
                Add("signature", "收回冬赈专项署发权", () => court.Limit(DecreeLimit.Signature, true, "winter"));
            if (eligible) Add("withdraw", "签发撤令，两日后交接", () =>
            {
                if (!court.Sign(true, Handover)) return false;
                court.AdvanceTo(Handover);
                var orders = court.AdvanceTo(OrderDue);
                return Finish($"撤令按时生效，次要国策槽暂时关闭。伊蕾娜失去中央执政地位，失权结局已锁定，仍可进入危机树。封存底册的拟稿留待御前签字，已签冬赈指令到期执行 {orders.Length} 次。财政部核查照旧完成。");
            });
            Add("keep", "保留主持权，查看待签件", () => Finish(
                $"主持权及次要国策槽仍在。封存冬赈底册的拟稿交{(desk.Mandate.CanSign("winter") ? "伊蕾娜" : "御前")}署发，原承办部门仍是财政部。"));
            return (eligible ? "收权条件已满足，尚未签字。" : "御前威望足够，双方已决裂，但冬赈专项仍离不开伊蕾娜。") +
                (desk.Mandate.RestrictedRecords ? "军需调阅受限。" : "军需调阅照旧。") +
                (desk.Mandate.CanSign("winter") ? "专项仍由公主署发。" : "专项待签件已转御前。") +
                $"政治点数剩 {desk.PoliticalPoints}，本次额外压力 {desk.AddedCrownPressure}。";
        }

        private string Receive(DecreeSession court)
        {
            if (!court.InCrisis)
            {
                if (!court.Links.ParliamentaryFriends)
                    Add("prepare", "托旧识引见议员", court.PrepareSupport);
                Add("handover", "按期交接并交还原册", () =>
                {
                    court.AdvanceTo(Handover);
                    return court.Papers.ReturnOriginal("register");
                });
                return "前篇撤令已经签发，定于 11 月 25 日上午九时生效。今天还有两日。封存底册的拟稿尚未签发，临时救助的政务指令已在执行。";
            }
            void Branch(CrisisPath path, string id, string text)
            {
                if (court.Can(path)) Add(id, text, () => court.Take(path));
            }
            Branch(CrisisPath.ConveneCouncil, "council", "以议长身份召集洛维恩市议会");
            Branch(CrisisPath.CityStatement, "statement", "请城市代表陈述交接经过");
            Branch(CrisisPath.ParliamentaryAppeal, "appeal", "向议会陈情");
            Branch(CrisisPath.ContactColleague, "contact", "联系曾经共事的同僚");
            Branch(CrisisPath.ReconstructFile, "remember", "根据记忆写下清册内容");
            Branch(CrisisPath.SendTestimony, "testimony", "转交个人证言");
            if (_options.Count < 4)
                Add("later", "回看指令到期时的记录", () =>
                {
                    int count = court.AdvanceTo(OrderDue).Length;
                    return Finish($"12 月 3 日，原指令按期执行 {count} 次。未签的拟稿仍在御前。伊蕾娜保留所知事实，无法再凭旧敕调取新材料。失权结局在交接时已锁定。");
                });
            return (court.Links.CouncilSpeaker ? "仍保有洛维恩市议会议长职务。" : "洛维恩市议会议长职务已卸任。") +
                "中央主持权已移交，原册已退还，失权结局已锁定。" +
                (court.History.Contains(CrisisPath.SendTestimony) ? "议会收到个人证词，未收到原件。" :
                court.History.Contains(CrisisPath.ReconstructFile) ? "回忆已写好，可经同僚或议员转送。" : "可按现有身份和关系联络各方。");
        }
    }
}
