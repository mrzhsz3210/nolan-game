using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public sealed record ChancellorView(string Title, string Detail, string[] History, ReformChoice[] Choices, bool Closed)
{
    public ChancellorProgress? Progress { get; init; }
}

public static partial class WinterOffice
{
    /// <summary>按选项编号重放单份试案。根节点的四个起点互相独立，不向正篇保存任何进度。</summary>
    public static ChancellorView Chancellor(params string[] actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        var trial = new ChancellorTrial();
        foreach (string id in actions) trial.Take(id);
        return trial.Read();
    }

    private sealed partial class ChancellorTrial
    {
        private readonly Dictionary<string, (string Label, Action Run)> _options = [];
        private readonly List<string> _history = [];
        private string _page = "start";
        private string _title = "", _text = "";
        private ChancellorDraft? _draft;
        private ChancellorAmendment _vote = null!;
        private bool _seven;
        private ChancellorTenure _post = null!;
        private DecreeSession _court = null!;
        private ChancellorDocument _file = null!;
        private DocumentInheritance _archive = null!;
        private bool _personal;

        private void Offer(string id, string text, string page, Action? change = null)
        {
            _options.Add(id, (text, () =>
            {
                _page = page;
                change?.Invoke();
            }));
        }

        private void Conclude(string id, string label, Func<string> detail) =>
            Offer(id, label, "closed", () => Show("冬赈试案 · 本次记录", detail()));

        private void Show(string title, string text) => (_title, _text) = (title, text);

        public void Take(string id)
        {
            Read();
            if (string.IsNullOrWhiteSpace(id) || !_options.TryGetValue(id, out var item))
                throw new ArgumentException("这项选择在本份历史中没有开放。", nameof(id));
            item.Run();
            _history.Add(item.Label);
        }

        public ChancellorView Read()
        {
            _options.Clear();
            if (_page == "start")
            {
                Offer("draft", "从一项设相国策起草", "draft");
                Offer("votes", "白榆的最后一票", "cities", () => _vote = Passed());
                Offer("document", "同一份冬赈复核令", "origin", () => _post = Seated());
                Offer("power", "撤令、罢免与继位", "roles");
                Show("十四城与冬赈令", "1034 年试议设相。次年冬赈，财政部想从白榆收回缓征复核的终审权。可从头办案，也可选一份已有经过的记录，从中途开始。每次试演的日期、金额和条款组合只供比较。");
            }
            else if (_page != "closed" && !Amend() && !Tenure() && !Document())
                throw new InvalidOperationException("尚无本步试案。");
            bool closed = _page == "closed";
            if ((_options.Count == 0) != closed || _options.Count > 4 || _text.Length > 160 || _title.Length > 20)
                throw new InvalidOperationException($"试案页面超出约定范围 {_page}。");
            return new(_title, _text, [.. _history],
                _options.Select(p => new ReformChoice(p.Key, p.Value.Label)).ToArray(), closed)
                { Progress = _draft?.Read() };
        }

        private static string When(long at) => $"{DecreeSession.DateAt(at):yyyy 年 M 月 d 日} {at % Day / 60:00} 时";

        private void EnterCities()
        {
            Cities(_vote, _seven);
            _page = _seven ? "suspended" : "elm";
        }

        private void VoteCentral(int present, int yes, int no, string page)
        {
            Require(_vote.Vote(Present(present), yes, no));
            _page = page;
        }

        private void Question()
        {
            var draft = _draft!;
            var state = draft.Read();
            var scene = state.Question switch
            {
                1 => ("一 · 此后怎样产生宰相", "「第一任的名字，倒不用印这么大。」伊蕾娜点着第二页。首任由她担任。此后直接任命由皇帝掌握，选举依赖议会，提名确认须两方同意。"),
                2 => ("二 · 谁掌行政实权", "救济部想知道，冬赈复核令要谁签字。有限版保留御前主导，实权版须为重大事项副署，责任内阁还须维持议会信任。直接任命配责任内阁要先取得党团支持。"),
                3 => ("三 · 如何解除职务", "议长读到「免职」，把眼镜摘了。「我能知道理由，还是能说不同意？」直接罢免无须议会同意，呈告案须说明并交接，确认案允许议会拒绝。"),
                4 => ("四 · 宰相继位以后", "「总不能叫她捧着两颗印，自己给自己签字。」起草员又添了一页。新君依法执政，兼不兼任宰相另行规定。过渡暂取三十日，交接只写入尾声。"),
                _ => throw new InvalidOperationException("尚未到达设相事件。")
            };
            Show(scene.Item1, $"国策 {state.WorkDays}／{state.TotalDays} 日。{scene.Item2}");
            string instance = draft.Waiting!.InstanceId;
            foreach (var choice in draft.Options)
                Offer(choice.Id, choice.Label, "working", () => Require(draft.Answer(Executive.Emperor, instance, choice.Id)));
        }

        private bool Amend()
        {
            switch (_page)
            {
                case "draft":
                    Offer("start", "奥斯温启动设相国策", "question", () =>
                    {
                        _draft = new();
                        _draft.AdvanceTo(_draft.EndAt);
                    });
                    Offer("old", "保留旧制，继续凭敕令主持", "old");
                    Show("御前的一份空稿", "「我若把印交给你，往后谁把印交给下一任？」奥斯温问。伊蕾娜推过一份空纸。「那就从第一行写起。」设相国策试需七十日，首槽中途四次停笔。也可继续沿用主持敕令。");
                    break;
                case "question":
                    Question();
                    break;
                case "working":
                    var state = _draft!.Read();
                    if (state.Answered == 4)
                    {
                        Offer("finish", "继续原国策，办完剩余工作", "submit", () => _draft.AdvanceTo(_draft.EndAt));
                        Show("草案已经定稿", $"原国策 {state.WorkDays}／{state.TotalDays} 日，仍占一个槽。四条已齐，不再改选。余下的誊录和送审准备仍须办理。此刻没有表决，也没有成立相位。");
                    }
                    else
                    {
                        Offer("advance", "从原进度继续设相国策", "question", () => _draft.AdvanceTo(_draft.EndAt));
                        Show("回到设相国策", $"第 {state.Answered} 条已写入原稿。已办 {state.WorkDays}／{state.TotalDays} 日，仍占原槽，累计日耗 {state.DailyCosts} 点。继续推进才会遇到下一道问题。");
                    }
                    break;
                case "submit":
                    void Propose(bool emperor)
                    {
                        _vote = _draft!.Submit(emperor, !emperor) ?? throw new InvalidOperationException("原稿尚未备齐。");
                    }
                    Offer("propose", "由奥斯温提出", "central", () => Propose(true));
                    Offer("permit", "将御前书面许可附在建议后", "central", () => Propose(false));
                    Conclude("missing", "议员只转呈口头意见", () =>
                    {
                        Require(_draft!.Submit(false) == null);
                        return "缺少御前书面许可，无法启动中央正式审议。未开始三个月等待期，主持敕令仍有效。";
                    });
                    var version = WinterConstitutions.Versions.Single(v => v.Terms == _draft!.Final);
                    Show("国策办结，仍待送审", $"国策槽已释放，主持敕令仍在。议员须先取得御前书面许可。中央与二十城只表决这一版。试算生效后一项制度效果，协调效率加 {version.Coordination} 个百分点，御前干预耗 {version.Intervention} 点，交办减压 {version.Relief} 点。");
                    break;
                case "central":
                    Offer("pass", "24 人到会，12 赞成、11 反对", "cities", () => VoteCentral(24, 12, 11, "cities"));
                    Offer("tie", "24 人到会，各 12 票", "tie", () => VoteCentral(24, 12, 12, "tie"));
                    Offer("reject", "24 人到会，11 赞成、12 反对", "retry", () => VoteCentral(24, 11, 12, "retry"));
                    Offer("invalid", "对照未开议与全体弃权", "invalid");
                    Show("中央议会开议", "法定总席数 46，至少 24 人出席。请选择一份出席记录作对照。赞成多于反对即通过。双方有票且相等，决胜票交给皇帝。");
                    break;
                case "invalid":
                    Conclude("short", "23 人出席，全数赞成", () =>
                    {
                        Require(_vote.Vote(Present(23), 23, 0));
                        return "只来了 23 人，未能开议。没有正式否决记录，也未送地方。";
                    });
                    Conclude("blank", "24 人出席，全体弃权", () =>
                    {
                        Require(_vote.Vote(Present(24), 0, 0));
                        return "会议达到法定人数，双方均无票。皇帝没有决胜票，不开始地方批准期。";
                    });
                    Show("两份未通过的记录", "分别试算出席人数不足与全体弃权。两种情况均不编排尚待决定的补议程序。");
                    break;
                case "tie":
                    Offer("yes", "皇帝投赞成票", "cities", () => Require(_vote.BreakTie(true)));
                    Offer("no", "皇帝投反对票", "retry", () => Require(_vote.BreakTie(false)));
                    Show("各十二票", "只有这场平票需要皇帝亲自决定。反对将产生正式否决记录。");
                    break;
                case "retry":
                    Offer("retry", "三个月后重提，12 比 11 通过", "cities", () =>
                    {
                        _vote.AdvanceTo(_vote.RetryAt!.Value);
                        Require(_vote.Submit(true) && _vote.Vote(Present(24), 12, 11));
                    });
                    Offer("old", "暂缓修宪，照旧主持", "old");
                    Show("中央否决", $"同案须等到{When(_vote.RetryAt!.Value)}方可重提。地方批准期尚未开始。既有授权有效。");
                    break;
                case "cities":
                    Offer("normal", "各城先后开会", "conflict");
                    Offer("suspended", "让七城在投票前停会", "conflict", () => _seven = true);
                    Offer("former", "对照伊蕾娜已卸任议长", "elm", () => { Require(_vote.LeaveCouncil()); EnterCities(); });
                    Show("二十城尚未投票", $"中央通过同一版设相修正案。城市批准 {_vote.Approvals} 票，须取得十四票。试算期限到{When(_vote.Until!.Value)}。联合选区的城市各有一票。");
                    break;
                case "conflict":
                    void Conflict(SpeakerAction act)
                    {
                        Require(_vote.AddressConflict(act));
                        EnterCities();
                    }
                    Offer("chair", "以洛维恩议长身份主持", "elm", () => Conflict(SpeakerAction.Preside));
                    Offer("withdraw", "申请回避", "elm", () => Conflict(SpeakerAction.Withdraw));
                    Offer("speak", "先陈述安排，再离席", "elm", () => Conflict(SpeakerAction.SpeakAndLeave));
                    Show("自己的任命案", "伊蕾娜仍是洛维恩议长，条款指定她为首任宰相。亲自主持会招致议会质疑。陈述后离席有助解释立场。城市议会仍须自行作出决定。");
                    break;
                case "suspended":
                    Offer("resume", "恢复白榆市议会，行政接管继续", "elm", () => Require(_vote.SetCity(4, true, false)));
                    Offer("expire", "七城均未复会，等到期限届满", "expired", Expire);
                    Show("还有七城停会", $"已有 {_vote.Approvals} 城批准。停会时接管机关无权代投。先前投过票才停会的一城，原票仍有效。纯行政接管也不妨碍议会表决。");
                    break;
                case "elm":
                    Offer("abstain", "不再交涉，余席弃权", "telegram", LocalVote);
                    Offer("two", "花 2 点争取 2% 议席", "local", () => Require(_vote.Negotiate(CityApproach.Consult, true)));
                    Offer("promise", "立书保留白榆终审权", "local", () => Require(_vote.Negotiate(CityApproach.Promise, true)));
                    Offer("lobby", "花 4 点游说地方派系", "sample");
                    Show("还差白榆一票", $"已知 {_vote.KnownApprovals} 城赞成，{_vote.Votes.Count - _vote.KnownApprovals} 城否决，白榆有 48% 支持、42% 反对，余下 10% 未表态。超过全体议席一半才通过。承诺可争取 4% 议席，次年冬赈必须核对。");
                    break;
                case "sample":
                    Offer("a", "读回游说前，取样甲", "local", () => _vote = LobbySample(_vote, true));
                    Offer("b", "读回游说前，取样乙", "local", () => _vote = LobbySample(_vote, false));
                    Show("两天游说时间", "该派系占 4% 的议席，结果难料。两份固定演练样本都从判定前出发。确定结果以后走回投票前，支持率不再抽取。");
                    break;
                case "local":
                    Offer("vote", "举行白榆正式表决", "telegram", LocalVote);
                    Offer("reload", "读回判定后，再表决", "telegram", () => { _vote = _vote.Fork(817); LocalVote(); });
                    Show("白榆开会前", $"支持率 {_vote.WhiteElmYes}%，余下未表态者决定弃权。政治点数余 {_vote.Points}。" +
                        (_vote.PromiseAt != null ? "御前留有白榆终审权承诺书。" : "未作出保留终审权的书面承诺。"));
                    break;
                case "telegram":
                    void Telegram()
                    {
                        _vote.AdvanceTo(_vote.Votes[4].NoticeAt);
                        _page = _vote.KnownApprovals >= 14 ? "sign" : "miss";
                    }
                    Offer("open", "等到六小时后拆阅来电", "sign", Telegram);
                    Offer("reload", "读回投票后、来电前", "sign", () => { _vote = _vote.Fork(718); Telegram(); });
                    Show("白榆已散会", $"正式票已经记入历史。御前收到 {_vote.KnownApprovals} 份批准书。来电尚在路上，不能重投。");
                    break;
                case "miss":
                    Offer("expire", "等批准期届满", "expired", Expire);
                    Show("白榆未通过", $"白榆支持 {_vote.Votes[4].Yes}%，反对 42%，其余弃权。赞成未超过全体议席的一半。没有其他可新增的正式票。");
                    break;
                case "expired":
                    Conclude("inherit", "换到伊蕾娜篇查批准簿", () =>
                    {
                        var copy = _vote.Fork(841);
                        Require(copy.RouteClosed && !copy.Submit(true));
                        return $"仅 {copy.Approvals} 城批准。这条设相路线在本历史中永久关闭，换人也不能补投。主持敕令继续有效，伊蕾娜仍可主政。";
                    });
                    Show("批准期已过", "地方批准不足十四城，修宪路线关闭。三个月后重提只适用于中央正式否决。");
                    break;
                case "sign":
                    Offer("sign", "奥斯温签署", "seal", () => Require(_vote.Sign()));
                    Show("第十四城", $"白榆 {_vote.Votes[4].Yes}% 赞成，成为第十四城。中央和地方条件均已满足，仍须签署、盖玺、颁布。伊蕾娜现在只凭旧敕主持。");
                    break;
                case "seal":
                    Offer("seal", "加盖国玺", "publish", () => Require(_vote.Seal()));
                    Show("签名已经落下", "御前原件仍缺国玺。宰相的副署无法代替修宪程序。");
                    break;
                case "publish":
                    Offer("publish", "颁布，另订三日后施行", "legal", () => Require(_vote.Promulgate(_vote.Minute + 3L * Day)));
                    Show("国玺已齐", "批准文本未变，准备颁布。宰相任命以法律施行日为准。");
                    break;
                case "legal":
                    Offer("effective", "到施行日，出任宰相", "seated", () =>
                    {
                        _vote.AdvanceTo(_vote.Effective!.Value);
                        _post = Government(_vote);
                    });
                    Show("已经颁布，尚未生效", $"仍按主持敕令办理。到{When(_vote.Effective!.Value)}，伊蕾娜依法出任帝国第一任宰相，不再抽取选举结果。");
                    break;
                default: return false;
            }
            return true;
        }

        private void LocalVote() => Require(_vote.DecideWhiteElm());
        private void Expire()
        {
            _vote.AdvanceTo(_vote.Until!.Value);
            Require(_vote.RouteClosed);
        }
    }
}
