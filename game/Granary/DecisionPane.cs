using Godot;
using Nolan.Core.Decisions;
using Nolan.Game.Client;
using Nolan.Game.Interface;
using static Nolan.Content.Examples.GranaryExample;
using static Nolan.Game.Granary.GranaryText;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Granary;

internal enum Page { Region, City, Overview }

/// <summary>城市与总览各自提供入口，共用同一块决议详情。</summary>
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
        if (page == Page.Region)
            _ui.Text(p, "地区事务", 19, Paper, _ui.Bold).At(0, 13, 125, 40);
        else
            _ui.Button(p, "Back", "返回", "Esc  返回上一页", () => _open(Page.Region), Tone.Subtle)
                .At(-9, 14, 74, 38);
        _ui.Button(p, "City", "城市信息", "查看白榆的城市信息与决议", () => _open(Page.City),
            page == Page.City ? Tone.Selected : Tone.Plain).At(178, 14, 114, 38);
        _ui.Button(p, "Overview", "决议总览", "汇总当前可见的决议", () => _open(Page.Overview),
            page == Page.Overview ? Tone.Selected : Tone.Plain).At(302, 14, 114, 38);
        Panel(p, Rule).At(-28, 66, Width, 1);

        if (page == Page.Region && view.Work?.Active == null && view.Inspection == null)
        {
            Welcome(p, view);
            return;
        }
        if (page == Page.City)
        {
            _ui.Text(p, "白榆", 30, Paper, _ui.Serif).At(0, 79, 80, 40);
            _ui.Text(p, "Weißulmen", 19, Gold, _ui.Roman).At(78, 86, 155, 31);
            _ui.Text(p, "首都近郊的卫星城，以农业、商贸和小工场为主。", 16, Soft)
                .At(0, 122, Inner, 26);
        }
        else
        {
            _ui.Text(p, page == Page.Overview ? "决议总览" : "白榆平原联合区", 28, Paper, _ui.Serif)
                .At(0, 79, Inner, 40);
            _ui.Text(p, "地方建设    /    白榆", 16, Soft).At(0, 122, Inner, 26);
        }
        Panel(p, Rule).At(0, 159, Inner, 1);
        if (view.Work is { } work)
            Details(p, page, work, view);
        if (view.Inspection is { } inspection)
            FollowUpRow(p, inspection);
        Update(view);
    }

    private void Welcome(Control p, GranaryView view)
    {
        p.Put(new InkDrawing(GranaryArt.Landscape)).At(0, 89, Inner, 144);
        _ui.Text(p, "白榆粮食仓场", 32, Paper, _ui.Serif, HorizontalAlignment.Center)
            .At(0, 242, Inner, 46);
        _ui.Text(p, "首都近郊的白榆，农户常向洛维恩供应鲜货。\n一份粮仓扩建申请正等你批复。", 17, Soft,
            align: HorizontalAlignment.Center).At(0, 298, Inner, 64);
        if (view.Work is not { } work)
            return;
        Panel(p, Rule).At(0, 383, Inner, 1);
        _ui.Text(p, $"预计工期   {Duration(work.DurationMinutes)}", 17, Gold)
            .At(16, 396, 184, 30);
        _ui.Text(p, $"政治点数   {Number(PoliticalCost)}", 17, Gold, align: HorizontalAlignment.Right)
            .At(212, 396, 188, 30);
        _ui.Button(p, "OpenCity", "查看白榆", "进入城市，核对拨款与办理条件", () => _open(Page.City),
            Tone.Primary, 19).At(0, -116, Inner, 52, 0, 1);
        _ui.Text(p, "两处入口共用同一笔拨款和施工进度。", 15, Soft, align: HorizontalAlignment.Center)
            .At(0, -53, Inner, 28, 0, 1);
    }

    private void Details(Control p, Page page, DecisionView work, GranaryView view)
    {
        var active = work.Active;
        var canStart = work.Block == DecisionBlock.None;
        var badge = active != null ? "施工中" : canStart ? "可办理" :
            work.Block == DecisionBlock.CoolingDown ? "冷却中" : "暂缓";
        _ui.Text(p, "扩建白榆粮食仓场", 23, Paper, _ui.Bold).At(0, 175, 315, 35);
        var tag = Panel(p, Slate, Brass, 3).At(330, 178, 86, 29);
        _ui.Text(tag, badge, 15, Gold, align: HorizontalAlignment.Center).Fill();
        var settled = active == null && work.CooldownUntil.HasValue && view.Has(Expanded);
        var detail = active != null ? $"预计完工    {Date(active.DueAt)}   {Time(active.DueAt)}" :
            settled ? "本轮扩建已完工    ·    拨款已付清" :
            $"工期 {Duration(work.DurationMinutes)}    ·    重大事件可能性{work.AssessmentKey}";
        _ui.Text(p, detail, 16, Soft).At(0, 214, Inner, 27);

        var costs = Panel(p, Slate, Rule, 4).At(0, 252, Inner, 81);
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
            _ui.Text(p, $"当前特质    {Trait(Expanded)}", 17, Paper).At(0, 345, Inner, 28);
            if (view.LastAnswer != null)
                _ui.Text(p, $"调度记录    {Choice(view.LastAnswer)}", 16, Gold).At(0, 376, Inner, 28);
        }
        else if (active == null)
        {
            _ui.Text(p, "受理时一次扣款，金额以洛朗计。\n中央拨款同时占用等额预算和现金，只支付一次。", 16, Soft)
                .At(0, 345, Inner, 60);
        }
        else
        {
            _progress = _ui.Text(p, "", 16, Paper).At(0, 341, Inner, 29);
            _bar = p.Put(new ProgressBar { ShowPercentage = false, Name = "ConstructionProgress" })
                .At(0, 378, Inner, 9);
            _bar.AddThemeStyleboxOverride("background", Box(Ink, Rule));
            _bar.AddThemeStyleboxOverride("fill", Box(Gold, Clear));
            _ui.Text(p, view.LastAnswer == null ? "拨款已付清" : $"拨款已付清    ·    {Receipt(view.LastAnswer)}",
                15, Gold).At(0, 390, Inner, 27);
        }

        var why = Block(work);
        var timed = view.Target != null;
        // 让原按钮中心留在禁用区域，避免双击批准时意外快进。
        var targetWidth = timed ? 222 : Inner;
        if (canStart && page == Page.Region)
            _ui.Button(p, "OpenCity", "查看白榆", "返回城市信息", () => _open(Page.City)).At(0, 425, Inner, 48);
        else
        {
            var title = canStart ? "批准扩建" : active != null ? "已受理" : "暂不可扩建";
            var button = _ui.Button(p, "Approve", title, canStart ? "立即受理并支付上述费用" : why,
                () => _approve(page == Page.City ? Entry.City : Entry.Overview), canStart ? Tone.Primary : Tone.Plain,
                18).At(0, 425, targetWidth, 48);
            button.Disabled = !canStart;
            if (!canStart)
                button.MouseDefaultCursorShape = Control.CursorShape.Arrow;
        }
        if (timed)
            _ui.Button(p, "Advance", active != null ? "快进至完工" : "快进至冷却结束",
                "推进到目标时间，途中遇到重大事件会暂停", _skip, active != null ? Tone.Primary : Tone.Plain, 18)
                .At(234, 425, 182, 48);
        _ui.Text(p, canStart ? "开工后不能主动撤销。" : why, 15,
            work.Block == DecisionBlock.Conditions ? Red : Soft).At(0, 480, Inner, 26);
    }

    private void FollowUpRow(Control p, DecisionView inspection)
    {
        var ready = inspection.Block == DecisionBlock.None;
        var done = inspection.Block == DecisionBlock.AlreadyFinished;
        Panel(p, Rule).At(0, 512, Inner, 1);
        _ui.Text(p, "检查白榆粮仓", 18, Paper, _ui.Bold).At(0, 522, 164, 38);
        _ui.Text(p, done ? "已办结" : ready ? "已解锁" : "暂缓", 15, Soft).At(167, 522, 100, 38);
        var inspect = _ui.Button(p, "Inspect", done ? "已检查" : "办理检查",
            ready ? "立即检查白榆粮仓" : Block(inspection), _inspect, Tone.Primary).At(281, 520, 135, 42);
        inspect.Disabled = !ready;
        if (!ready)
            inspect.MouseDefaultCursorShape = Control.CursorShape.Arrow;
    }

    public void Update(GranaryView view)
    {
        if (_bar == null || _progress == null || view.Work?.Active is not { } active)
            return;
        _bar.MaxValue = view.Work.DurationMinutes;
        _bar.Value = active.ElapsedMinutes;
        _progress.Text = $"施工进度      {Duration(active.ElapsedMinutes)}  /  {Duration(view.Work.DurationMinutes)}";
    }
}
