using System.Reflection;
using Godot;
using Nolan.Core.Decisions;
using Nolan.Core.Operations;
using Nolan.Game.Client;
using Nolan.Game.Granary;
using Nolan.Game.Interface;
using static Nolan.Content.Examples.GranaryExample;
using static Nolan.Game.Granary.GranaryText;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game;

public partial class Bootstrap : Control
{
    private readonly Ui _ui = new();
    private GranaryClient _game = new();
    private Toolbar _toolbar = null!;
    private Dialogs _dialogs = null!;
    private const int Footer = 54;
    private DecisionPane _pane = null!, _archive = null!;
    private Control _left = null!, _sheet = null!, _settings = null!, _mapLayer = null!;
    private MapCamera _camera = null!;
    private readonly MapPanels _panels = new();
    private TransportPanel _freight = null!;
    private Label _politics = null!, _budget = null!, _cash = null!, _local = null!, _guide = null!;

    public override void _Ready()
    {
        foreach (var name in new[] { "Nolan.Core", "Nolan.Content", "Nolan.Persistence" })
            GD.Print($"Loaded {Assembly.Load(name).GetName().Name}");

        bool checking = OS.GetCmdlineUserArgs().Contains("--check-granary");
        bool winter = !checking && !OS.GetCmdlineUserArgs().Contains("--granary");
        ConfigureWindow(GetWindow(), checking || OS.GetCmdlineUserArgs().Contains("--check-winter"));
        if (winter)
        {
            SetProcess(false);
            SetProcessInput(false);
            GetWindow().Title = "道阻且长  ·  白榆冬赈";
            var slice = new Winter.WinterGame { Name = "WinterPlay" };
            this.Put(slice).Fill();
            return;
        }
        Theme = _ui.Theme();
        var desk = this.Put(new Control { Name = "Desk" }).Fill();
        _dialogs = new Dialogs(this, desk, _ui);
        _toolbar = new Toolbar(desk, _ui, "白榆仓场  ·  试玩", Toggle, SetSpeed);
        _politics = _toolbar.Meter("政治点数", Symbols.Star, "可用于办理决议的政治点数");
        _budget = _toolbar.Meter("中央预算", Symbols.Budget, "中央剩余的支出授权，单位为洛朗");
        _cash = _toolbar.Meter("国库现金", Symbols.Bank, "国库可支配现金，单位为洛朗\n支付中央拨款时同时占用等额预算。");
        _local = _toolbar.Meter("白榆地方款", Symbols.Coins, "白榆可以用于地方配套的款项，单位为洛朗");

        _toolbar.Navigation([
            new("Region", "地图", Symbols.Map, "收起所有面板，保留地图视角", () => Open(Page.Region)),
            new("Focus", "国策", Symbols.Focus, "国家发展与危机国策树"),
            new("Overview", "决议", Symbols.Decision, "决议总览 · 办理扩建和后续检查", () => Open(Page.Overview)),
            new("Parliament", "议会", Symbols.Bank, "中央议会 · 席位、立法与选举"),
            new("Administration", "政务", Symbols.Budget, "中央政务会议与部门事务"),
            new("Finance", "经济", Symbols.Coins, "经济与财政 · 查看本次拨款与可用余额", () => Open(Page.Finance)),
            new("Works", "建设", Symbols.Works, "公共工程 · 查看仓场工程和进度", () => Open(Page.Works)),
            new("Research", "科研", Symbols.Research, "帝国研究院 · 国家科研项目"),
            new("Transport", "运输", Symbols.Freight, "白榆货运与城市特质", () => Open(Page.Transport)),
            new("City", "城市", Symbols.City, "城市信息 · 查看白榆与地方决议", () => Open(Page.City)),
            new("Archive", "档案", Symbols.Archive, "本局仓场的办理记录", () => Open(Page.Archive)),
            new("Back", "返回", Symbols.Back, "Esc  先收起最后打开的窗口", Back)
        ]);
        _mapLayer = desk.Put(new Control { Name = "MapLayer" }).Fill(0, Toolbar.Height);
        var map = _mapLayer.Put(new Control { Name = "RegionMap" }).Fill(0, 0, 0, Footer);
        _camera = new RegionMap(map, _ui, () => Open(Page.City, false), checking).Camera;
        _left = Drawer("NationalPanel", DecisionPane.Width, false);
        var right = Drawer("CityPanel", TransportPanel.Width, true);
        _freight = new TransportPanel(map, right, _ui, () => Open(Page.City), () => Open(Page.Works, false),
            () => Approve(Entry.City), Skip, Inspect);
        _pane = Pane(_left);
        MapControls(_mapLayer);
        _sheet = Panel(desk, new Color(Ink, .93f)).Fill(0, Toolbar.Height);
        _sheet.Name = "ArchiveSheet";
        _sheet.MouseFilter = MouseFilterEnum.Stop;
        var spread = Panel(_sheet, Navy, Brass, 4).At(-470, -255, 940, 510, .5f, .5f);
        Panel(spread, Rule).At(468, 24, 1, 462);
        spread.Put(new InkDrawing(GranaryArt.Landscape)).At(25, 104, 416, 144);
        _ui.Text(spread, "白榆粮食仓场", 32, Paper, _ui.Serif, HorizontalAlignment.Center)
            .At(24, 253, 416, 48);
        _ui.Text(spread, "白榆平原联合区    /    地方建设", 17, Gold, align: HorizontalAlignment.Center)
            .At(24, 312, 416, 32);
        _archive = Pane(spread.Put(new Control()).At(468, 0, DecisionPane.Width, 510));
        DecisionPane Pane(Control host) => new(host, _ui, page => Open(page), Approve, Skip, Inspect);
        Control Drawer(string name, int width, bool fromRight)
        {
            var panel = Panel(_mapLayer, Navy).At(fromRight ? -width : 0, 0, width, 0, fromRight ? 1 : 0);
            panel.AnchorBottom = 1;
            panel.OffsetBottom = -Footer;
            panel.Name = name;
            panel.MouseFilter = MouseFilterEnum.Stop;
            Panel(panel, Brass).At(fromRight ? 0 : width - 1, 0, 1, 0).AnchorBottom = 1;
            return panel;
        }
        Refresh();
        GD.Print("NOLAN_GRANARY_READY");
        if (checking)
            new Checks.GranaryTraversal(this).Run();
    }

    private static void ConfigureWindow(Window window, bool checking)
    {
        window.Title = "道阻且长  ·  白榆粮食仓场";
        window.MinSize = new Vector2I(960, 540);
        window.Oversampling = true;
        if (checking || DisplayServer.GetName() == "headless" || window.IsEmbedded() ||
            window.Mode != Window.ModeEnum.Windowed || window.Size != window.ContentScaleSize)
            return;

        // 在高分屏上放大初始窗口，在小屏幕上为标题栏和任务栏留出位置。
        var area = DisplayServer.ScreenGetUsableRect(window.CurrentScreen);
        var basis = window.ContentScaleSize;
        var fit = Math.Min((area.Size.X - 32f) / basis.X, (area.Size.Y - 54f) / basis.Y);
        var scale = Math.Clamp(MathF.Floor(fit * 7) / 8, .75f, 2);
        window.Size = (Vector2I)((Vector2)basis * scale);
        window.Position = area.Position + (area.Size - window.Size) / 2;
    }

    private void MapControls(Control host)
    {
        var footer = Panel(host, Ink).Fill();
        footer.AnchorTop = 1;
        footer.OffsetTop = -Footer;
        Panel(footer, Rule).At(0, 0, 0, 1).AnchorRight = 1;
        footer.Put(new InkDrawing(d => d.Diamond(new Vector2(8, 8), 6, Gold))).At(18, 19, 16, 16);
        _ui.Text(footer, "下一步", 16, Gold, _ui.Bold).At(43, 10, 62, 34);
        _guide = _ui.Text(footer, "", 16, Paper).At(110, 10, 685, 34);
        _ui.Button(footer, "ZoomOut", "−", "缩小地图 · 滚轮向下", () => _camera.Zoom(1 / 1.15f), size: 21)
            .At(-446, 9, 40, 36, 1);
        _ui.Button(footer, "ZoomIn", "＋", "放大地图 · 滚轮向上", () => _camera.Zoom(1.15f), size: 19)
            .At(-401, 9, 40, 36, 1);
        _ui.Button(footer, "Recenter", "归位", "恢复开局视角", _camera.Reset, size: 16)
            .At(-356, 9, 76, 36, 1);
        _ui.Button(footer, "MapSettings", "地图设置", "移动与缩放方式", () => Settings(!_settings.Visible), size: 16)
            .At(-268, 9, 116, 36, 1);
        _ui.Button(footer, "Restart", "重新试玩", "重新开始本局，先确认再重置", Restart, size: 16)
            .At(-140, 9, 118, 36, 1);

        _settings = Panel(host, Ink, Brass, 4).At(-361, -Footer - 205, 339, 193, 1, 1);
        _settings.Name = "MapOptions";
        _settings.MouseFilter = MouseFilterEnum.Stop;
        _ui.Text(_settings, "地图设置", 19, Gold, _ui.Bold).At(20, 13, 198, 34);
        _ui.Button(_settings, "CloseOptions", "×", "收起设置", () => Settings(false), Tone.Subtle, 22)
            .At(283, 13, 38, 34);
        _ui.Text(_settings, "滚轮缩放，中键拖动，WASD 平移。\n按「归位」找回白榆。", 16, Paper)
            .At(20, 51, 300, 65);
        string State() => _camera.EdgePan ? "边缘移动    已开启" : "边缘移动    已关闭";
        var edge = _ui.Button(_settings, "EdgePan", State(), "鼠标靠近地图边缘时自动移动视角",
            _camera.ToggleEdges, size: 16).At(20, 128, 299, 43);
        edge.Pressed += () => edge.Text = State();
        _settings.Hide();
    }

    private void Settings(bool open)
    {
        _camera.Stop();
        _settings.Visible = open;
    }

    private bool CanMove => !_dialogs.Open && !_panels.Archive && !_settings.Visible;

    public override void _Process(double delta)
    {
        if (CanMove)
            _camera.Move(delta);
        if (_game.Running && !_dialogs.Open)
            Advance(delta);
    }

    public override void _Input(InputEvent input)
    {
        if (CanMove && _camera.Handle(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is not InputEventKey key)
            return;
        // 空格专用于时间。拦截长按和释放，避免焦点按钮或弹窗顺带收到 ui_accept。
        if (key.Keycode == Key.Space || key.PhysicalKeycode == Key.Space)
        {
            GetViewport().SetInputAsHandled();
            if (key.Pressed && !key.Echo && !_dialogs.Open)
                Toggle();
            return;
        }
        if (!key.Pressed || key.Echo)
            return;
        if (key.Keycode == Key.Escape)
        {
            if (_dialogs.Open)
                _dialogs.Cancel();
            else
                Back();
        }
        else if (_dialogs.Open)
            return;
        else if (key.Keycode is >= Key.Key1 and <= Key.Key3)
            SetSpeed(PlaybackClock.Speeds[(int)key.Keycode - (int)Key.Key1]);
        else
            return;
        GetViewport().SetInputAsHandled();
    }

    private void Open(Page page, bool toggle = true)
    {
        Settings(false);
        _panels.Select(page, toggle);
        Refresh();
    }

    private void Back()
    {
        if (_settings.Visible)
            Settings(false);
        else
            Open(_panels.Front);
    }

    private void Skip() => Advance(0, skip: true);

    private void Toggle()
    {
        if (_game.Running)
            _game.Pause();
        else
            _game.Play();
        Refresh(false);
    }

    private void SetSpeed(int speed)
    {
        _game.SelectSpeed(speed);
        Refresh(false);
    }

    private void Refresh(bool rebuild = true)
    {
        var v = _game.View;
        var calendar = GranaryCalendar.At(v.Minute);
        _toolbar.Update(calendar.Month, calendar.MonthProgress, _game.Running, _game.Speed);
        _politics.Text = Number(v.Politics?.Balance);
        _budget.Text = Number(v.Allocation?.Balance);
        _cash.Text = Number(v.Treasury?.Balance);
        _local.Text = Number(v.CityFunds?.Balance);
        _freight.Update(v);
        _guide.Text = Guide(v, _panels.Front, _game.Running);
        if (rebuild)
        {
            _toolbar.SelectPages(_panels.Tabs());
            _sheet.Visible = _panels.Archive;
            _mapLayer.FocusBehaviorRecursive = _panels.Archive
                ? Control.FocusBehaviorRecursiveEnum.Disabled : Control.FocusBehaviorRecursiveEnum.Inherited;
            _left.Visible = !_panels.Archive && _panels.Left != Page.Region;
            _freight.Layout(!_panels.Archive && _panels.City);
            if (_panels.Archive)
                _archive.Show(Page.Archive, v);
            else if (_left.Visible)
                _pane.Show(_panels.Left, v);
        }
        else if (_left.Visible)
            _pane.Update(v);
    }

    private void Approve(Entry entry)
    {
        var result = _game.Start(entry);
        Refresh();
        if (result != DecisionBlock.None)
            _guide.Text = Block(_game.View.Work);
    }

    private void Inspect()
    {
        var result = _game.Inspect();
        Refresh();
        if (result != DecisionBlock.None)
            _guide.Text = Block(_game.View.Inspection);
    }

    private void Advance(double delta, bool skip = false)
    {
        var before = _game.View;
        if (skip)
            _game.FastForward();
        else if (!_game.Tick(delta))
            return;
        var now = _game.View;
        Refresh(!_game.Running);
        if (!_game.Running)
            Settings(false);
        if (now.Question is { } question)
            Ask(question);
        else if (_game.Result != DecisionBlock.None)
            _guide.Text = "暂时无法推进，请检查当前决议的办理条件。";
        else if (before.Work?.Active != null && now.Work?.Active == null)
            Finished(before, now);
    }

    private void Ask(OperationQuestion question)
    {
        var v = _game.View;
        var replies = question.Options.Select(option => new Reply($"Answer_{option}", Choice(option),
            "登记调度方式，答复后仍保持暂停", () =>
            {
                if (_game.Answer(question, option) != DecisionBlock.None)
                {
                    _dialogs.Reject("答复未被受理，请重新选择。");
                    return;
                }
                _dialogs.Close();
                Refresh();
            })).ToArray();
        _dialogs.Show($"重大事件    /    {Date(v.Minute)}    ·    已暂停",
            "运粮车队滞留",
            $"白榆仓场入口堵塞，运粮卡车在门外排起长队。\n截至目前，白榆已运送 {Number(v.Transport?.Balance)} 单位货物。\n请决定如何调度。两种安排的工期相同。",
            replies, urgent: true);
    }

    private void Finished(GranaryView before, GranaryView now)
    {
        var changes = before.Traits.Where(t => !now.Has(t.StatusId)).Select(t => $"{Trait(t.StatusId)}已解除")
            .Concat(now.Traits.Where(t => !before.Has(t.StatusId)).Select(t => $"获得「{Trait(t.StatusId)}」"));
        var message = string.Join("，", changes) + "。\n" +
            $"每日货运从 {Number(before.Transport?.Growth?.Value)} 变为 {Number(now.Transport?.Growth?.Value)} 单位，" +
            $"累计 {Number(now.Transport?.Balance)} 单位。";
        if (now.LastAnswer != null)
            message += $"\n调度记录    {Choice(now.LastAnswer)}";
        var replies = new List<Reply> { new("CloseReport", "关闭回报", "保留本局进度", _dialogs.Close) };
        if (now.Inspection?.Block == DecisionBlock.None)
            replies.Add(new("InspectNow", "检查白榆粮仓", "立即办理后续检查", () =>
            {
                _dialogs.Close();
                Inspect();
            }, Tone.Primary));
        _dialogs.Show($"工程回报    /    {Date(now.Minute)}",
            now.Has(Expanded) ? "白榆粮食仓场已完工" : "扩建决议已办结", message, replies, _dialogs.Close);
    }

    private void Restart()
    {
        Settings(false);
        var resume = _game.Running;
        _game.Pause();
        Refresh(false);
        void Cancel()
        {
            _dialogs.Close();
            if (resume)
                _game.Play();
            Refresh(false);
        }
        _dialogs.Show("重新试玩", "回到开工之前？", "本局的办理进度和调度选择将被重置。\n试玩期间没有磁盘存档。",
            [new("Cancel", "继续本局", "保留当前进度", Cancel),
             new("ConfirmRestart", "重新开始", "返回本局最初状态", () =>
             {
                 _dialogs.Close();
                 _game = new GranaryClient();
                 _panels.Select(Page.Region);
                 _camera.Reset();
                 _freight.ClearPins();
                 Refresh();
             }, Tone.Warning)], Cancel);
    }
}
