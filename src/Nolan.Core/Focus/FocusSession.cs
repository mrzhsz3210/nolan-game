namespace Nolan.Core.Focus;

public sealed record Order(string Op, string Id = "", int Value = 0, string Target = "");
public sealed record Tuning(decimal Start = 30, decimal Daily = 1, decimal Upkeep = .01m, int Cooldown = 15);
public sealed record Work(string Id, int Sequence, int Duration)
{
    public int Slot { get; set; }
    public int HalfDays { get; set; }
    public List<int> Answers { get; } = [];
    public string ResumeAfter { get; set; } = "";
}
public sealed record Entry(string Day, string Id, string Text);
public sealed record Prompt(string Id, string Body, int Group, int[] Allowed);
public sealed record Status(string Label, string Reason, bool CanStart, bool CanQueue, bool CanCancel, bool Visible);

/// <summary>Single-chapter authoring simulation. Replay uses only definitions, tuning and ordered inputs.</summary>
public sealed class FocusSession
{
    readonly Dictionary<string, Node> map;
    readonly Node[] auto, chains;
    readonly string tree;
    readonly Tuning tuning;
    readonly HashSet<string> facts = [];
    readonly HashSet<string> external = [];
    readonly Dictionary<string, string> locks = [];
    readonly List<Work> jobs = [];
    readonly List<string> queue = [];
    readonly HashSet<string> done = [];
    readonly List<Entry> log = [];
    readonly Dictionary<string, int[]> answers = [];
    int serial;
    DateOnly day = new(1028, 1, 1);
    DateOnly swapAfter;
    decimal points;
    bool crisis;
    public string Day => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    public IReadOnlySet<string> Done => done;
    public IReadOnlyList<Work> Jobs => jobs;
    public IReadOnlyList<string> Queue => queue;
    public IReadOnlyList<Entry> Log => log;
    public decimal Points => points;
    bool Emperor => tree == "奥斯温";
    bool Karla => tree == "卡拉";
    bool Underground => Karla && Has("地下");
    bool Winter => Underground && done.Contains("K18") && !Has("公开恢复") && !Ending;
    bool Ending => Karla && Has("已执行");
    public bool CanReconsider => Karla && done.Contains("K29") && !Ending && !Ended &&
        HasAll("会后谈话 冲突高潮") && !Has("赞成立即行动") && !Has("退位交接") && Pending == null;
    public bool Ended => done.Overlaps(["末4", "大会", "WEpilogue", "IAccession"]) || Has("结束操作");
    bool Has(string key) => facts.Contains(key) || external.Contains(key);
    bool HasAll(string words) => Node.Words(words).All(Has);
    void Grant(string words) => facts.UnionWith(Node.Words(words));
    void Record(string id, string text) => log.Add(new(Day, id, text));
    bool Closed => Has("完全收权") || done.Contains("IX03");
    bool Signed => done.Contains("WSign") || done.Contains("IInk");
    public int Slots => Ending ? 1 : crisis ? (Karla ? 2 : 1) : Emperor ? (done.Contains("Writ") && !Closed ? 2 : 1)
        : Karla ? (done.Contains("K14") ? 2 : 1) : Closed ? 0 : done.Contains("IThird") ? 3 : done.Contains("ITeach") ? 2 : 1;
    public int Cap => !Karla ? 9999 : !done.Contains("K14") ? 60 : 80 + 10 * Math.Min(2, done.Count(id => map[id].Storage));
    public decimal Income => !Karla ? tuning.Daily : Math.Min(2, tuning.Daily + (done.Contains("K14") ? .1m : 0)
        + (done.Count(id => map[id].Income) switch { 0 => 0, 1 => .05m, 2 => .08m, _ => .10m }));
    public FocusSession(Node[] definitions, string chapter, Tuning? settings = null)
    {
        tree = chapter;
        tuning = settings ?? new();
        map = definitions.Where(n => n.Tree == tree).ToDictionary(n => n.Id);
        if (map.Count == 0 || tuning.Cooldown < 0 || tuning.Upkeep < 0 || tuning.Start < 0 || tuning.Daily < 0)
            throw new ArgumentException("篇章或试算参数无效");
        points = Math.Min(Cap, tuning.Start);
        chains = map.Values.Where(n => n.AutoStart).ToArray();
        auto = map.Values.Where(n => n.Kind == "叙事").ToArray();
        Settle();
    }
    bool IsWinter(string id) => id is "K19" or "K20" or "K21" or "K22" or "K23" or "K24" or "K25";
    bool InMode(Node n) => Ending ? n.Id == "K32" || n.Id.StartsWith("末") :
        Winter ? IsWinter(n.Id) : (crisis && n.Kind == "部门" && Has("危机承办授权")) || crisis == (n.Kind == "危机");
    bool Running(Work w) => w.ResumeAfter == "" && InMode(map[w.Id]) && (w.Slot < 0 || w.Slot < Slots) && !Ended && !Signed;
    int Vacancy(Node n)
    {
        if (n.Kind == "部门")
        {
            int cap = n.Dept is "财政部" or "内务部" ? 2 : 1;
            return jobs.Count(j => Running(j) && map[j.Id].Dept == n.Dept && j.Slot < 0) < cap ? -1 : -2;
        }
        for (int i = 0; i < Slots; i++) if (!jobs.Any(j => Running(j) && j.Slot == i)) return i;
        return -2;
    }
    bool Locked(Node n) => n.Exclude.Any(done.Contains) || n.Mutex != "" && locks.TryGetValue(n.Mutex, out var other) && other != n.Id;
    bool Expired(Node n) => (n.Prologue && done.Contains("Gold")) || (n.Until != "" && string.CompareOrdinal(Day, n.Until) > 0)
        || (n.Id == "K32" && Has("退位交接"));
    string Gate(Node n)
    {
        if (n.Id == "IWish") return "远景，仅供回看";
        if (n.Id == "WFuture" && day.AddDays(n.Days) >= new DateOnly(1037, 1, 1)) return "已超过常规交接期";
        if (n.Id == "K14" && (day.AddDays(n.Days) < new DateOnly(1031, 8, 1) || day.AddDays(n.Days) > new DateOnly(1031, 10, 31))) return "完工应在 1031 年 8 至 10 月";
        if (n.Id == "Writ" && n.Kind != "叙事" && (day.AddDays(n.Days) < new DateOnly(1028, 2, 5) || day.AddDays(n.Days) > new DateOnly(1028, 2, 19))) return "须在二月敕令窗口完成";
        if (n.Id == "K26" && Underground && (!done.Contains("K24") || !done.Contains("K25"))) return "地下通信尚未办结";
        if (n.Id == "K32" && !HasAll("会后谈话 冲突高潮 赞成立即行动")) return "决定条件尚未具备";
        if (n.Id == "IHomeVisit" && day > new DateOnly(1028, 7, 18)) return "错过七月十八日，须回退试排";
        if (Locked(n)) return "互斥路线已经受理";
        if (Expired(n)) return "开放期已结束";
        if (n.Date != "" && string.CompareOrdinal(Day, n.Date) < 0) return "尚未到 " + n.Date;
        var req = (Underground ? n.AltAll : null) ?? n.All;
        var missing = req.Where(x => !done.Contains(x)).ToArray();
        if (missing.Length != 0) return "尚需 " + string.Join("、", missing);
        if (n.Any.Length > 0 && !n.Any.Any(done.Contains)) return "任选 " + string.Join("、", n.Any);
        var lack = n.Facts.Where(x => !Has(x)).ToArray();
        if (lack.Length != 0) return "待事实 " + string.Join("、", lack);
        if (!HasAll(n.Show)) return "尚未揭示";
        if (n.Cost > points) return "点数不足";
        return "";
    }
    bool Queueable(Node n) => (n.Kind is "常规" or "部门") && n.Groups.Length == 0 && !n.Fixed;
    public Status Inspect(Node n)
    {
        var inView =
            (tree != "伊蕾娜" || done.Contains("IGrant") || !n.All.Contains("IGrant")) &&
            (!n.Id.StartsWith("末") || done.Contains(n.Id)) &&
            HasAll(n.Show) && (n.Kind != "叙事" || n.Id == "IWish" || n.Id.StartsWith("WGoal")) &&
            (!Karla || (n.Date == "" || string.CompareOrdinal(Day, n.Date) >= 0) &&
                (!n.Id.StartsWith("K") || n.All.All(done.Contains)) &&
                n.All.Where(id => id is "K11" or "初版" or "K14" or "K16" or "K18" or "听毕").All(done.Contains)
                && n.Facts.All(Has));
        bool visible = inView || done.Contains(n.Id) || jobs.Any(w => w.Id == n.Id);
        Status Block(string label, string why) => new(label, why, false, false, false, visible);
        if (done.Contains(n.Id)) return Block("已办", n.Effect);
        var w = jobs.Find(x => x.Id == n.Id);
        if (w != null) return new(Running(w) ? "在办" : "暂停", w.ResumeAfter != "" ? "等待 " + w.ResumeAfter : "", false, false,
            Running(w) && Queueable(n) && Pending == null, true);
        if (Ended || Expired(n) || Locked(n) || (Ending && !InMode(n))) return Block("锁定", Ended ? "本篇结束" : Ending ? "进入终局" : Gate(n));
        if (!HasAll(n.Show)) return Block("隐藏", "尚未揭示");
        if (Signed) return Block("锁定", "亲署后只推进交接");
        string reason = Gate(n);
        if (n.Kind == "叙事") return Block("待记", reason);
        if (n.AutoStart) return Block("接续", reason);
        if (n.Id == "K32" && Gate(n) == "" && Pending == null) return new("可办", "", true, false, false, true);
        if (!InMode(n)) return Block("冻结", "须切换接管状态");
        if (Pending != null) return Block("待答", "先回答事件");
        if (n.Id.StartsWith("末")) return Block("接续", "由剧情自动办理");
        if (reason == "" && Vacancy(n) == -2 && n.Id != "K32") reason = "没有空槽";
        bool queued = queue.Contains(n.Id);
        return new(queued ? "候办" : reason == "" ? "可办" : "待条件", reason, reason == "", !queued && Queueable(n) && visible, false, visible);
    }
    public Prompt? Pending
    {
        get
        {
            var next = jobs.Where(Running).Where(w => w.Answers.Count < map[w.Id].Groups.Length)
                .Select(w => (w, q: map[w.Id].Groups[w.Answers.Count]))
                .Where(p => p.w.HalfDays * 100 >= 2 * p.w.Duration * p.q.At)
                .OrderBy(p => p.q.Priority).ThenBy(p => p.w.Sequence).FirstOrDefault();
            if (next.w == null) return null;
            return new(next.w.Id, next.q.Body, next.w.Answers.Count, Enumerable.Range(0, next.q.Options.Length)
                .Where(i => { var o = next.q.Options[i]; return HasAll(o.Need) && !Node.Words(o.Forbid).Any(Has) && o.Cost <= points; }).ToArray());
        }
    }
    void Start(Node n, int slot)
    {
        if (n.Mutex != "") locks[n.Mutex] = n.Id;
        points -= n.Cost;
        queue.Remove(n.Id);
        jobs.Add(new(n.Id, ++serial, Underground ? n.AltDays ?? n.Days : n.Days) { Slot = slot });
        Record(n.Id, "启动 · " + n.Title);
    }
    void Release(Work w)
    {
        jobs.Remove(w);
        foreach (var other in jobs.Where(x => x.ResumeAfter == w.Id)) other.ResumeAfter = "";
    }
    void Finish(Node n, bool safeguard = false)
    {
        if (!done.Add(n.Id)) return;
        if (safeguard && n.Id == "WG01") Grant("监察建制");
        if (!safeguard)
        {
            Grant(n.Grant);
            points = Math.Clamp(points + n.Reward, 0, Cap);
            if (n.Mutex != "") locks[n.Mutex] = n.Id;
        }
        Record(n.Id, (safeguard ? "保障开放 · " : "完成 · ") + n.Title + (safeguard ? "" : " " + n.Finish));
        if (n.Id == "Gold")
        {
            foreach (var w in jobs.Where(w => map[w.Id].Prologue).ToList())
            {
                Release(w);
                Record(w.Id, "序章收束，未完工");
            }
            foreach (var id in new[] { "Works", "Bank", "Academy" }) if (map.TryGetValue(id, out var agency)) Finish(agency, true);
        }
    }
    void Settle()
    {
        // Resolve simultaneous completions before automatic chapter transitions.
        foreach (var w in jobs.Where(w => Running(w) && w.HalfDays >= 2 * w.Duration && w.Answers.Count == map[w.Id].Groups.Length)
            .OrderBy(w => w.Sequence).ToList())
        {
            answers[w.Id] = w.Answers.ToArray();
            Release(w);
            Finish(map[w.Id]);
        }
        if (Ending && !Ended && !jobs.Any(w => Running(w)))
        {
            var next = map.Values.FirstOrDefault(n => n.Id.StartsWith("末") && !done.Contains(n.Id) && Gate(n) == "");
            if (next != null) Start(next, 0);
        }
        if (!Ended && !Signed && Emperor && Has("首年核查") && done.Contains("Gold") && !done.Contains("WG01") && map.TryGetValue("WG01", out var inspection))
        {
            var prep = jobs.Find(w => w.Id == "WG01");
            if (prep != null) Release(prep);
            Finish(inspection, true);
        }
        if (!Ending && !Ended)
        {
            int count;
            do
            {
                count = done.Count;
                foreach (var n in auto)
                    if (!done.Contains(n.Id) && (!Signed || n.Id.StartsWith("ICrown") || n.Id is "ISeal" or "ICourt" or "IRegister" or "IAccession" or "WSeal" or "WRegister" or "WEpilogue") && Gate(n) == "") Finish(n);
            } while (count != done.Count && !Ended);
        }
        if (Ended || Ending) return;
        if (Karla && crisis && done.Contains("K30") && done.Contains("K31")) crisis = false;
        if (Signed) return;
        if (Emperor && !crisis && !jobs.Any(w => w.Slot == 0 && InMode(map[w.Id])))
        {
            var secondary = jobs.Find(w => w.Slot == 1 && w.ResumeAfter == "" && InMode(map[w.Id]));
            if (secondary != null) { secondary.Slot = 0; Record(secondary.Id, "升入首槽"); }
        }
        queue.RemoveAll(id => Locked(map[id]) || Expired(map[id]) || done.Contains(id));
        if (Pending != null) return;
        foreach (var n in chains)
            if (InMode(n) && !done.Contains(n.Id) && !jobs.Any(w => w.Id == n.Id) && Vacancy(n) != -2 && Gate(n) == "")
                Start(n, Vacancy(n));
        foreach (var id in queue.ToArray())
        {
            var n = map[id];
            if (Locked(n)) { queue.Remove(id); continue; }
            if (!InMode(n) || Vacancy(n) == -2 || Gate(n) != "") continue;
            Start(n, Vacancy(n));
        }
        queue.RemoveAll(id => Locked(map[id]));
    }
    public string Reminder
    {
        get
        {
            if (Ended || Ending || Signed) return "";
            foreach (var (id, deadline) in new[]{("Writ",new DateOnly(1028,2,19)),("IHome",new(1028,7,17)),
                ("K01",new(1028,6,30)),("K04",new(1028,10,16)),("K11",new(1030,10,23)),("K14",new(1031,10,31)),
                ("K35",new(1037,10,16))})
            {
                if (!map.TryGetValue(id, out var n) || done.Contains(id) || jobs.Any(w => w.Id == id && Running(w))) continue;
                if (deadline.DayNumber - day.DayNumber <= n.Days) return id + " " + n.Title + " 已到预留时间，请检查";
            }
            if (tree == "伊蕾娜" && day >= new DateOnly(1028, 7, 17) && !done.Contains("IHomeVisit") &&
                !HasAll("白榆依据生效 白榆收到依据 户籍办法签发")) return "白榆上门前需核实签发、生效和送达";
            return "";
        }
    }
    void Advance(int days)
    {
        if (days is < 1 or > 4000 || day.DayNumber + days > new DateOnly(1050, 1, 1).DayNumber) throw new ArgumentException("超出试排范围");
        var prior = Reminder;
        if (Emperor && map.TryGetValue("Writ", out var writ) && !done.Contains("Writ") && !jobs.Any(w => w.Id == "Writ") &&
            day.AddDays(writ.Days) >= new DateOnly(1028, 2, 19))
            throw new InvalidOperationException("请先亲自启动首次授权，已到预留时限");
        for (int i = 0; i < days && !Ended && Pending == null; i++)
        {
            var active = jobs.Where(Running).ToArray();
            decimal spend = 0;
            foreach (var w in active)
            {
                w.HalfDays += Emperor && w.Slot == 1 ? 1 : 2;
                if (!Karla && w.Slot >= 0) spend += map[w.Id].Upkeep ?? tuning.Upkeep;
            }
            points = Math.Clamp(points + Income - spend, 0, Cap);
            day = day.AddDays(1);
            Settle();
            if (Reminder != "" && Reminder != prior) break;
        }
    }
    public void Apply(Order order)
    {
        var (op, id, value, target) = order;
        void Require(bool test, string reason) { if (!test) throw new InvalidOperationException(reason); }
        if (Ended) throw new InvalidOperationException("本篇已结束");
        if (Signed) Require(op is "days" or "fact", "亲署后只推进交接");
        if (Ending) Require(op == "days", "终局已锁定");
        if (Pending != null) Require(op is "answer" or "fact", "先回答当前事件");
        switch (op)
        {
            case "reconsider":
                Require(CanReconsider && value is 0 or 1, "已不在重新考虑的窗口");
                if (value == 1) Grant("赞成立即行动");
                Record("K29", value == 1 ? "重新考虑 · 赞成立即行动，仍需本人执行" : "重新考虑 · 保留原决定");
                break;
            case "days": Advance(value); return;
            case "fact":
                Require(id.Trim() != "" && id != "已执行", "无效事实");
                Require(id != "赞成立即行动", "须由卡拉本人决定");
                if (id == "地下" && (jobs.Any(w => IsWinter(w.Id)) || done.Any(IsWinter)))
                    Require(Has(id) == (value != 0), "冬季路线在受理后锁定");
                if (id == "公开恢复" && value != 0 && Winter)
                    Require(done.IsSupersetOf(["K23", "K24", "K25"]), "地下工作尚未结束");
                if (value == 0) external.Remove(id); else external.Add(id);
                if (jobs.Find(w => w.Id == "WRecall") is { } recall && !map["WRecall"].Facts.All(Has))
                {
                    Release(recall);
                    Record("WRecall", "持续资格失效，取消并清零");
                }
                Record("", (value == 0 ? "移除试算事实 · " : "确认事实 · ") + id);
                break;
            case "crisis":
                Require(!Winter, "地下时期使用专用双槽");
                Require(!done.Contains("WBan") || value != 0, "取缔终局不返回常规树");
                Require(!jobs.Any(j => map[j.Id].Kind == "危机"), "先结束在办危机项");
                if (Karla && value != 0)
                {
                    Require(new[] { "K30", "K31" }.All(k => map.ContainsKey(k) && !done.Contains(k) && Gate(map[k]) == ""), "尚不符合双槽接管条件");
                    Start(map["K30"], 0); Start(map["K31"], 1);
                }
                crisis = value != 0;
                Record("", crisis ? "危机接管" : "结束接管");
                break;
            case "swap":
                Require(Emperor && !crisis && Slots == 2 && day >= swapAfter, "不能换位或仍在冷却");
                var pair = jobs.Where(Running).Where(w => w.Slot >= 0).ToArray();
                Require(pair.Length == 2 && pair.All(w => map[w.Id].Kind == "常规" && !map[w.Id].Fixed), "需要两项常规国策");
                foreach (var w in pair) w.Slot = 1 - w.Slot;
                swapAfter = day.AddDays(tuning.Cooldown);
                Record("", "对调主次");
                break;
            case "answer":
                var p = Pending ?? throw new InvalidOperationException("没有待答事件");
                Require(id == p.Id && p.Allowed.Contains(value), "选项已失效");
                var a = map[id].Groups[p.Group].Options[value];
                jobs.Single(w => w.Id == id).Answers.Add(value);
                Grant(a.Grant); points -= a.Cost;
                Record(id, "答复 · " + a.Text + " " + a.Result);
                break;
            case "drop": Require(queue.Remove(id), "未排队"); break;
            case "top": Require(queue.Remove(id), "未排队"); queue.Insert(0, id); break;
            case "cancel":
                Require(Inspect(map[id]).CanCancel, "不能取消");
                Release(jobs.Single(x => x.Id == id));
                Record(id, "主动取消，清零进度");
                break;
            case "queue":
                Require(Inspect(map[id]).CanQueue, "不能排队");
                queue.Add(id);
                break;
            case "start":
            case "execute":
            case "insert":
                var n = map[id];
                if (id == "K32")
                {
                    Require(op == "execute" && Gate(n) == "" && !Expired(n) && !done.Contains(id), "须本人明确执行且仍在窗口内");
                    Grant("已执行"); queue.Clear(); crisis = false;
                    Start(n, 0); break;
                }
                Require(op != "execute", "专用于终局");
                if (op == "insert")
                {
                    Require(InMode(n) && Gate(n) == "" && !jobs.Any(w => w.Id == id) && !done.Contains(id)
                        && (n.Kind == "强制" || id == "K09" || tree == "伊蕾娜" && n.Kind == "亲办"), "不符合紧急插入条件");
                    var displaced = jobs.Find(w => w.Id == target && Running(w));
                    Require(displaced != null && displaced.Slot >= 0 && !map[target].Fixed && map[target].Kind != "强制" &&
                        (!Emperor || displaced.Slot == 0), "指定工作不可让路");
                    displaced!.ResumeAfter = id;
                    Start(n, displaced.Slot);
                    break;
                }
                var state = Inspect(n);
                Require(state.CanStart, "不可开工 " + state.Reason);
                Start(n, Vacancy(n));
                break;
            default: throw new ArgumentException("未知操作");
        }
        Settle();
    }
    public object Snapshot() => new
    {
        Day,
        Slots,
        Points,
        Income,
        Cap,
        CanReconsider,
        Ended,
        Ending,
        Winter,
        Crisis = crisis,
        Pending,
        Reminder,
        Jobs,
        Queue,
        Done,
        Answers = answers,
        External = external,
        Facts = facts,
        Log = log,
        Cooldown = Math.Max(0, swapAfter.DayNumber - day.DayNumber),
        Status = map.ToDictionary(p => p.Key, p => Inspect(p.Value))
    };
}
