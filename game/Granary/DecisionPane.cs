using Godot;
using Nolan.Core.Decisions;
using Nolan.Game.Client;
using Nolan.Game.Interface;
using static Nolan.Content.Examples.GranaryExample;
using static Nolan.Game.Granary.GranaryText;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Granary;

/// <summary>城市、建设与总览复用同一份决议详情。其他部门只展示角色已取得的资料。</summary>
internal sealed class DecisionPane
{
    public const int Width = 472;
    private const int Inner = Width - 56;
    private readonly Ui _ui;
    private readonly Control _host;
    private readonly Action<Page> _open;
    private readonly Action<Entry> _approve;
    private readonly Action _skip;
    private readonly Action _inspect;
    private Control? _body;
    private Label? _progress;
    private Label? _transportTotal;
    private ProgressBar? _bar;

    public DecisionPane(Control host, Ui ui, Action<Page> open, Action<Entry> approve, Action skip, Action inspect)
    {
        _ui = ui;
        _host = host;
        _open = open;
        _approve = approve;
        _skip = skip;
        _inspect = inspect;
    }

    public void Show(Page page, GranaryView view)
    {
        if (_body != null)
        {
            _body.Hide();
            _body.QueueFree();
        }
        _bar = null;
        _progress = null;
        _body = _host.Put(new Control()).Fill(28, 0, 28);
        var p = _body;
        _transportTotal = null;
        _ui.Button(p, page == Page.Archive ? "CloseArchive" : "CloseLeft", "×", "收起当前面板",
            () => _open(page), Tone.Subtle, 24).At(380, 14, 36, 36);
        if (page is Page.Finance or Page.Transport or Page.Archive)
        {
            Briefing(p, page, view);
            return;
        }
        var title = page == Page.Overview ? "决议总览" : "公共工程";
        _ui.Text(p, title, 28, Paper, _ui.Serif).At(0, 13, 344, 40);
        _ui.Text(p, page == Page.Works ? "白榆平原联合区    /    仓场建设" : "地方建设    /    白榆", 16, Soft)
            .At(0, 56, Inner, 26);
        Panel(p, Rule).At(0, 93, Inner, 1);
        if (view.Work is { } work)
            Details(p, work, view);
        if (view.Inspection is { } inspection)
            FollowUpRow(p, inspection);
        Update(view);
    }

    private void Briefing(Control p, Page page, GranaryView view)
    {
        var active = view.Work?.Active;
        var paid = active != null || view.Has(Expanded);
        var order = view.LastAnswer != null ? Choice(view.LastAnswer) : "暂无调度令";
        var y = 106;

        void Heading(string title, string caption)
        {
            _ui.Text(p, title, 28, Paper, _ui.Serif).At(0, 13, 344, 40);
            _ui.Text(p, caption, 16, Soft).At(0, 56, Inner, 26);
            Panel(p, Rule).At(0, 93, Inner, 1);
        }

        Label Row(string name, string value, bool prominent = false)
        {
            if (prominent)
                Panel(p, Slate, Rule, 3).At(0, y, Inner, 48);
            _ui.Text(p, name, 16, prominent ? Paper : Soft).At(14, y, 170, 48);
            var data = _ui.Text(p, value, 18, prominent ? Gold : Paper, _ui.Bold, HorizontalAlignment.Right)
                .At(180, y, Inner - 194, 48);
            y += 50;
            return data;
        }

        string note;
        switch (page)
        {
            case Page.Finance:
                Heading("经济与财政", "白榆仓场拨款    /    单位为洛朗");
                Row("中央预算余额", Number(view.Allocation?.Balance));
                Row("国库现金余额", Number(view.Treasury?.Balance));
                Row("白榆地方款余额", Number(view.CityFunds?.Balance));
                Row(paid ? "已付中央拨款" : "拟拨中央款", Number(CentralCost), true);
                Row(paid ? "已付地方配套" : "拟付地方配套", Number(LocalCost), true);
                note = "中央拨款同时占用预算和国库现金，只支付一次。\n白榆的配套款从地方账上支取。";
                break;
            case Page.Transport:
                Heading("运输与调度", "白榆货运    /    每日结算");
                Row("每日基础运量", Number(view.Transport?.Growth?.BaseValue));
                foreach (var trait in view.Traits)
                    Row(Trait(trait.StatusId), Effect(trait));
                Row("当前每日运量", Number(view.Transport?.Growth?.Value), true);
                _transportTotal = Row("本局累计货运", Number(view.Transport?.Balance), true);
                Row("最近调度", order);
                note = active != null ? "施工期间，仓场入口限行。\n工程进度可在「建设」中查看。"
                    : "白榆的运量受当前城市特质影响。\n累计货运从本局开始时算起。";
                break;
            default:
                Heading("办理档案", "白榆粮食仓场    /    本局最近一次扩建");
                Row("扩建申请", paid ? "已受理" : "待批复", true);
                if (paid)
                {
                    Row("拨款回执", "已支付");
                    if (view.LastAnswer != null)
                        Row("调度记录", order);
                    Row("工程状态", active != null ? "施工中" : "已完工", true);
                    if (view.Inspection != null)
                        Row("粮仓检查", view.Inspection.Block == DecisionBlock.AlreadyFinished ? "已办结" : "待办理");
                }
                note = "这里只收录本局已取得的办理回执。\n重新试玩或关闭游戏后，记录会清空。";
                break;
        }
        _ui.Text(p, note, 16, Soft).At(0, y + 10, Inner, 60);
        _ui.Button(p, "GoToWorks", "查看仓场工程", "核对拨款或查看施工进度", () => _open(Page.Works),
            Tone.Primary, 18).At(0, -70, Inner, 48, 0, 1);
    }

    private void Details(Control p, DecisionView work, GranaryView view)
    {
        var active = work.Active;
        var canStart = work.Block == DecisionBlock.None;
        var badge = active != null ? "施工中" : canStart ? "可办理" :
            work.Block == DecisionBlock.CoolingDown ? "冷却中" : "暂缓";
        _ui.Text(p, "扩建白榆粮食仓场", 23, Paper, _ui.Bold).At(0, 109, 315, 35);
        var tag = Panel(p, Slate, Brass, 3).At(330, 112, 86, 29);
        _ui.Text(tag, badge, 15, Gold, align: HorizontalAlignment.Center).Fill();
        var settled = active == null && work.CooldownUntil.HasValue && view.Has(Expanded);
        var detail = active != null ? $"预计完工    {Date(active.DueAt)}" :
            settled ? "本轮扩建已完工    ·    拨款已付清" :
            $"工期 {Duration(work.DurationMinutes)}    ·    重大事件可能性{work.AssessmentKey}";
        _ui.Text(p, detail, 16, Soft).At(0, 148, Inner, 27);

        var costs = Panel(p, Slate, Rule, 4).At(0, 186, Inner, 81);
        for (var i = 0; i < 3; ++i)
        {
            var x = 138 * i;
            var (title, amount) = i switch
            {
                0 => ("政治点数", PoliticalCost),
                1 => ("中央拨款", CentralCost),
                _ => ("白榆配套", LocalCost)
            };
            if (i > 0)
                Panel(costs, Rule).At(x, 15, 1, 51);
            _ui.Text(costs, title, 15, Soft, align: HorizontalAlignment.Center).At(x, 8, 138, 26);
            _ui.Text(costs, Number(amount), 21, Gold, _ui.Bold, HorizontalAlignment.Center)
                .At(x, 34, 138, 35);
        }
        costs.Hint("金额以洛朗计。中央拨款同时占用预算和现金，只支付一次。");

        if (settled)
        {
            _ui.Text(p, $"当前特质    {Trait(Expanded)}", 17, Paper).At(0, 279, Inner, 28);
            if (view.LastAnswer != null)
                _ui.Text(p, $"调度记录    {Choice(view.LastAnswer)}", 16, Gold).At(0, 310, Inner, 28);
        }
        else if (active == null)
        {
            _ui.Text(p, "受理时一次扣款，金额以洛朗计。\n中央拨款同时占用等额预算和现金，只支付一次。", 16, Soft)
                .At(0, 279, Inner, 60);
        }
        else
        {
            _progress = _ui.Text(p, "", 16, Paper).At(0, 275, Inner, 29);
            _bar = p.Put(new ProgressBar { ShowPercentage = false, Name = "ConstructionProgress" })
                .At(0, 312, Inner, 9);
            _bar.AddThemeStyleboxOverride("background", Box(Ink, Rule));
            _bar.AddThemeStyleboxOverride("fill", Box(Gold, Clear));
            _ui.Text(p, view.LastAnswer == null ? "拨款已付清" : $"拨款已付清    ·    {Receipt(view.LastAnswer)}",
                15, Gold).At(0, 324, Inner, 27);
        }

        var why = Block(work);
        var timed = view.Target != null;
        // 让原按钮中心留在禁用区域，避免双击批准时意外快进。
        var targetWidth = timed ? 222 : Inner;
        var actionLabel = canStart ? "批准扩建" : active != null ? "已受理" : "暂不可扩建";
        var button = _ui.Button(p, "Approve", actionLabel, canStart ? "立即受理并支付上述费用" : why,
            () => _approve(Entry.Overview), canStart ? Tone.Primary : Tone.Plain, 18).At(0, 359, targetWidth, 48);
        button.Disabled = !canStart;
        if (!canStart)
            button.MouseDefaultCursorShape = Control.CursorShape.Arrow;
        if (timed)
            _ui.Button(p, "Advance", active != null ? "快进至完工" : "快进至冷却结束",
                "推进到目标时间，途中遇到重大事件会暂停", _skip, active != null ? Tone.Primary : Tone.Plain, 18)
                .At(234, 359, 182, 48);
        _ui.Text(p, canStart ? "开工后不能主动撤销。" : why, 15,
            work.Block == DecisionBlock.Conditions ? Red : Soft).At(0, 414, Inner, 26);
    }

    private void FollowUpRow(Control p, DecisionView inspection)
    {
        var ready = inspection.Block == DecisionBlock.None;
        var done = inspection.Block == DecisionBlock.AlreadyFinished;
        Panel(p, Rule).At(0, 446, Inner, 1);
        _ui.Text(p, "检查白榆粮仓", 18, Paper, _ui.Bold).At(0, 456, 164, 38);
        _ui.Text(p, done ? "已办结" : ready ? "已解锁" : "暂缓", 15, Soft).At(167, 456, 100, 38);
        var inspect = _ui.Button(p, "Inspect", done ? "已检查" : "办理检查",
            ready ? "立即检查白榆粮仓" : Block(inspection), _inspect, Tone.Primary).At(281, 454, 135, 42);
        inspect.Disabled = !ready;
        if (!ready)
            inspect.MouseDefaultCursorShape = Control.CursorShape.Arrow;
    }

    public void Update(GranaryView view)
    {
        if (_transportTotal != null)
            _transportTotal.Text = Number(view.Transport?.Balance);
        if (_bar == null || _progress == null || view.Work?.Active is not { } active)
            return;
        _bar.MaxValue = view.Work.DurationMinutes;
        _bar.Value = active.ElapsedMinutes;
        _progress.Text = $"施工进度      {Duration(active.ElapsedMinutes)}  /  {Duration(view.Work.DurationMinutes)}";
    }
}
