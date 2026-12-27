using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter;

/// <summary>演练只保存起案和已点选的指令。职权、账目、答复与收件时刻全由重演取得。</summary>
public sealed record NegotiationSave(int Version, string Scenario, HearingPath? Source, string[] Actions);
public sealed record NegotiationEnding(bool Closed, bool RealPower, bool LostPower, bool Cooperated,
    bool BrokenPromise, bool Ruptured, bool Settled, string Direction);
public sealed record NegotiationMove(string Id, int Tab, string Label, string Detail, string Block = "")
{
    public bool Enabled => Block.Length == 0;
}
public sealed record NegotiationTask(string Owner, string Title, int Progress, int Total, int Remaining);
public sealed record NegotiationCase(string Id, string Title, string Detail);
public sealed record NegotiationTab(string Title, string Lead, string Detail);
public sealed record NegotiationView(NegotiationSave Save, NegotiationEnding Ending, int Day, DateTime When,
    Role Viewer, string EventKey, string Stage, string Authority, NegotiationMove[] Moves,
    NegotiationTask[] Tasks, NegotiationTab[] Tabs, string[] History)
{
    public bool Locked => EventKey != "";
    public int Oswin { get; init; }
    public int Ilena { get; init; }
    public int Neutral => 20 - Oswin - Ilena;
    public int Lead => Oswin - Ilena;
    public string ElmLead { get; init; } = "";
    public decimal Points { get; init; }
    public decimal Cash { get; init; }
    public decimal Budget { get; init; }
    public decimal PrimaryDays { get; init; }
    public decimal SecondaryDays { get; init; }
    public int? Sent { get; init; }
    public int? Answered { get; init; }
    public string Answer { get; init; } = "";
    public string AnswerSource { get; init; } = "";
    public int? Promised { get; init; }
    public int? Signed { get; init; }
    public int? Delivered { get; init; }
    public int? Inspected { get; init; }
    public bool OriginalBroken { get; init; }
    public string Optional { get; init; } = "";
    public int? WithdrawalSigned { get; init; }
    public int? WithdrawalDue { get; init; }
    public int WithdrawalWork { get; init; }
    public int Prestige { get; init; }
    public int Dependence { get; init; }
    public int Trust { get; init; }
    public bool PhaseAllows { get; init; }
    public bool CanChair { get; init; }
    public bool HasReceipt { get; init; }
    public bool Proven { get; init; }
    public bool Referred { get; init; }
    public bool Disagreed { get; init; }
    public string Josef { get; init; } = "";
    public string Direction { get; init; } = "";
    public bool? Success { get; init; }
}

/// <summary>同一案上的两张案头。每次只执行一条有权提交的动作，绝不回填听证原卷。</summary>
public static partial class WinterNegotiation
{
    public static NegotiationCase[] Cases =>
    [
        new("balance", "查验前六日", "御前 9 城，公主 7 城，中立 4 城。白榆还没答复。"),
        new("few", "同样领先两城", "7 ／ 5 ／ 8。少两城，试请各城联署。"),
        new("advantage", "多领先两城", "9 ／ 5 ／ 6。仍有九城，议价余地不同。"),
        new("withdraw", "最后一笔", "撤回主持敕令已办到 99。看哪件事会让草案作废。"),
        new("direct", "相位 · 直接决定", "宰相在任。皇帝须按任免条款重新提出。"),
        new("report", "相位 · 呈告交接", "须向议会说明并办妥交接，缺一不能生效。"),
        new("confirm", "相位 · 议会确认", "按本届名册唱票。地方支持不能在议会多投一票。"),
        new("lost", "撤令已生效", "伊蕾娜仍任洛维恩市议会议长。"),
        new("alone", "离开议长席", "已失中央职权，也不再担任洛维恩市议会议长。"),
        new("corrupt", "另一份承运合同", "另有一宗真实交易，已获调查权。须分别调取回单和约定。"),
        new("missing", "缺页的承运合同", "同一笔交易，私下约定的原件没有留存。"),
        new("short", "空白的分款栏", "有现款，没有核拨这笔冬赈运费的预算。"),
        new("empty", "账上只余九十", "有预算，现款不足。何塞尔本人未能赴会。")
    ];

    public static NegotiationView Start(string scenario = "balance", HearingPath? source = null) =>
        Restore(new(1, source == null ? scenario : "linked", source, []));

    public static NegotiationView Restore(NegotiationSave save) => Replay(save).View(save with
    {
        Actions = [.. save.Actions]
    });

    public static NegotiationView Apply(NegotiationSave save, string action)
    {
        var trial = Replay(save);
        trial.Execute(action);
        return trial.View(save with { Actions = [.. save.Actions, action] });
    }

    private static Session Replay(NegotiationSave save)
    {
        if (save == null || save.Version != 1 || save.Actions == null || save.Actions.Length > 8192 ||
            (save.Source == null ? !Cases.Any(c => c.Id == save.Scenario) : save.Scenario != "linked"))
            throw new InvalidDataException("交涉卷的版本、起案或步数不符。");
        try
        {
            var trial = new Session(save.Scenario, save.Source);
            foreach (var id in save.Actions) trial.Execute(id);
            return trial;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or KeyNotFoundException
            or OverflowException or NullReferenceException or IndexOutOfRangeException)
        {
            throw new InvalidDataException("交涉卷中的历史与当时的职权、时限或答复不符。", ex);
        }
    }

    private sealed partial class Session
    {
        private sealed record Command(NegotiationMove Move, Action Apply);
        private readonly List<Command> _commands = [];
        private readonly List<string> _history = [];
        private readonly string _case;
        private readonly ElmConflictView? _prior;
        private readonly long _origin;
        private int _day = 12;
        private long Minute => _origin + (_day - 12L) * AdministrativeDesk.Day;
        private DateOnly Date => DecreeSession.DateAt(Minute);
        private Role _viewer;
        private decimal _points = 20, _other = 20, _cash = 1200, _budget = 240;
        private readonly decimal _primary = 11, _secondary = 5.5m;
        private bool _closed, _settled;
        private string _josef = "";
        private string _direction = "", _last = "";
        private int _finalAt;
        private bool? _success;

        internal Session(string scenario, HearingPath? source)
        {
            _case = scenario;
            _origin = DecreeSession.At(new(1035, 11, 12)) + 9 * 60;
            _viewer = Role.Oswin;
            if (source != null)
            {
                source.Check(96);
                if (source.InHearing || source.IsFamily || source.Paper?.Notified == null ||
                    !(_prior = source.Cabinet()).Frozen || !_prior.Ruptured)
                    throw new InvalidDataException("须从两令俱达的听证卷进入。");
                _origin = _prior.Minute;
                _primary = _prior.PrimaryDays;
                _secondary = _prior.SecondaryDays;
                _points = _prior.Points;
                _cash = _prior.Cash;
                _settled = _prior.Settled;
                _viewer = source.Viewer == Role.Ilena ? Role.Ilena : Role.Oswin;
                Log("从听证另抄一卷。起案日编作第 12 日，保留原历、职权和既办文书。");
            }
            if (scenario == "short") _budget = 0;
            if (scenario == "empty") _cash = 90;
            InitCities(source);
            InitOffice(source);
            InitDesk();
            InitFile();
            if (scenario == "withdraw")
            {
                BeginRecall();
                _withdrawal = 99;
                Log("承接先前三日的撤令草案，已办 99，开办费已经支付。");
            }
        }

        private void Log(string note) => _history.Add($"第 {_day} 日　{note}");
        private void Add(string id, int tab, string label, string detail, Action apply, string block = "") =>
            _commands.Add(new(new(id, tab, label, detail, block), apply));

        internal void Execute(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 44)
                throw new ArgumentException("无效的交涉动作。", nameof(id));
            var command = Available().SingleOrDefault(a => a.Move.Id == id);
            if (command == null || !command.Move.Enabled)
                throw new InvalidOperationException(command?.Move.Block ?? "此刻没有这项选择。");
            command.Apply();
            CheckRecall();
        }

        private string Event => _day >= 14 && _josef == "" ? "negJosef" :
            _withdrawal == 100 && !_requested && _ordered == null ? Chancellor ? "negDismiss" : "negWithdraw" :
            _direction != "" && _day >= _finalAt && _last == "" ? "negLast" : "";

        private List<Command> Available()
        {
            _commands.Clear();
            if (_closed) return _commands;
            if (Event != "")
            {
                Mandatory();
                return _commands;
            }
            Add("day", -1, "再过一日", "照常结算，必答时停下。", () => Advance(false));
            Add("next", -1, "下一件事", "推进至回函、查验、办结或必须亲答之时。", () => Advance(true));
            if (_direction != "") return _commands;
            Add("view", -1, "换看案头", "只切换视角，不消耗一天。", () =>
                _viewer = _viewer == Role.Oswin ? Role.Ilena : Role.Oswin);
            FileChoices();
            TaskChoices();
            OfficeChoices();
            CityChoices();
            FinalChoices();
            return _commands;
        }

        private void Mandatory()
        {
            switch (Event)
            {
                case "negJosef":
                    void Reply(string id, string text)
                    {
                        _josef = id;
                        Log($"何塞尔以本人名义支持伊蕾娜继位，仍反对奥斯温。伊蕾娜{text}，未改制度。");
                    }
                    Add("study", -1, "把责任内阁另案研究", "请他留下第二页。不能替议会作决定。", () => Reply("study", "答应另议责任内阁"));
                    Add("reserve", -1, "继位一页留下，另一页退回", "保留分歧，他的继位意见不变。", () => Reply("reserve", "保留不同意见"));
                    break;
                case "negWithdraw" or "negDismiss":
                    Add("sign", -1, Chancellor ? "亲自提出罢免" : "亲署完全撤令", Chancellor
                        ? "按本届条款另办正式手续。提出不等于离任。"
                        : "明日生效后将失去中央主持权，仍有地方身份和继位资格。", SignOrRequest);
                    Add("shelve", -1, "把这份草案搁下", "保留现行权限。重开须另付费用，从头办理。", () =>
                    {
                        _withdrawal = 0;
                        Log("草案搁置。未签发，原权限仍在。");
                    });
                    break;
                case "negLast":
                    void Arrange(string id, string notice)
                    {
                        _last = id;
                        _finalAt = _day + 1;
                        Log(notice);
                    }
                    Add("meet", -1, "请两人亲自对案", "明日当面核对，依实际到件和履约情况收束。", () => Arrange("meet", "约定明日亲见。"));
                    Add("letter", -1, "交给信差分别送达", "只认书面回执，缺件不由信差补签。", () => Arrange("letter", "信差携两函出发。"));
                    break;
            }
        }

        private void Advance(bool toNext)
        {
            // 此试案同刻先办已经发出的命令、任务和收讫，再判答复与查验。
            // 只要已有工作，推进到最近一次变化。空闲时只过一日，没有全国截止日。
            do
            {
                int lines = _history.Count;
                _day++;
                AdvanceOffice();
                AdvanceTasks();
                AdvanceFile();
                if (_day == 14 && _case == "empty")
                {
                    _josef = "away";
                    Log("何塞尔未能赴会，没有代他签名或投票。");
                }
                if (_direction != "" && _last != "" && _day >= _finalAt) Finish();
                if (!toNext || _closed || Event != "" || _history.Count != lines ||
                    _day is 14 or 15 or 18 || (_day > 18 && !HasWork && _direction == "")) break;
            } while (true);
        }
    }
}
