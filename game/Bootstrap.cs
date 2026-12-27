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
    private DecisionPane _pane = null!;
    private TransportPanel _freight = null!;
    private Label _politics = null!, _budget = null!, _cash = null!, _local = null!, _guide = null!;
    private readonly Stack<Page> _history = new();
    private Page _page;

    public override void _Ready()
    {
        foreach (var name in new[] { "Nolan.Core", "Nolan.Content", "Nolan.Persistence" })
            GD.Print($"Loaded {Assembly.Load(name).GetName().Name}");

        bool checking = OS.GetCmdlineUserArgs().Contains("--check-granary");
        ConfigureWindow(GetWindow(), checking);
        Theme = _ui.Theme();
        var desk = PutDesk();
        _dialogs = new Dialogs(this, desk, _ui);
        _toolbar = new Toolbar(desk, _ui, "白榆仓场  ·  试玩", Toggle, SetSpeed);
        _politics = _toolbar.Meter("政治点数", Symbols.Star, "可用于办理决议的政治点数");
        _budget = _toolbar.Meter("中央预算", Symbols.Budget, "中央剩余的支出授权，单位为洛朗");
        _cash = _toolbar.Meter("国库现金", Symbols.Bank, "国库可支配现金，单位为洛朗\n支付中央拨款时同时占用等额预算。");
        _local = _toolbar.Meter("白榆地方款", Symbols.Coins, "白榆可以用于地方配套的款项，单位为洛朗");

        var map = desk.Put(new Control { Name = "RegionMap" }).Fill(0, Toolbar.Height, DecisionPane.Width, 60);
        _ = new RegionMap(map, _ui, () => Open(Page.City));
        _freight = new TransportPanel(map, _ui);
        var side = Panel(desk, Navy).Fill(0, Toolbar.Height, 0, 60);
        side.AnchorLeft = 1;
        side.OffsetLeft = -DecisionPane.Width;
        Panel(side, Brass).At(0, 0, 1, 0).AnchorBottom = 1;
        _pane = new DecisionPane(side, _ui, Open, Approve, () => Advance(0, skip: true), Inspect);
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

    private Control PutDesk()
    {
        var desk = this.Put(new Control { Name = "Desk" }).Fill();
        var footer = Panel(desk, Ink).Fill();
        footer.AnchorTop = 1;
        footer.OffsetTop = -60;
        Panel(footer, Rule).At(0, 0, 0, 1).AnchorRight = 1;
        footer.Put(new InkDrawing(d => d.Diamond(new Vector2(8, 8), 6, Gold))).At(24, 22, 16, 16);
        _ui.Text(footer, "下一步", 17, Gold, _ui.Bold).At(49, 13, 72, 34);
        _guide = _ui.Text(footer, "", 17, Paper).At(128, 13, 970, 34);
        _ui.Button(footer, "Restart", "重新试玩", "重新开始本局，先确认再重置", Restart)
            .At(-151, 11, 125, 38, 1);
        return desk;
    }

    public override void _Process(double delta)
    {
        if (_game.Running && !_dialogs.Open)
            Advance(delta);
    }

    public override void _Input(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } key)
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
        else if (key.Keycode == Key.Space)
            Toggle();
        else if (key.Keycode is >= Key.Key1 and <= Key.Key3)
            SetSpeed(PlaybackClock.Speeds[(int)key.Keycode - (int)Key.Key1]);
        else
            return;
        GetViewport().SetInputAsHandled();
    }

    private void Open(Page page)
    {
        if (page == Page.Region)
            Back();
        else if (page != _page)
        {
            if (!_history.TryPeek(out var prior) || prior != page)
                _history.Push(_page);
            else
                _history.Pop();
            _page = page;
            Refresh();
        }
    }

    private void Back()
    {
        if (_history.TryPop(out var page))
        {
            _page = page;
            Refresh();
        }
    }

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
        _toolbar.Update(Date(v.Minute), Time(v.Minute), _game.Running, _game.Speed);
        _politics.Text = Number(v.Politics?.Balance);
        _budget.Text = Number(v.Allocation?.Balance);
        _cash.Text = Number(v.Treasury?.Balance);
        _local.Text = Number(v.CityFunds?.Balance);
        _freight.Update(v);
        _guide.Text = Guide(v, _page == Page.Region, _game.Running);
        if (rebuild)
            _pane.Show(_page, v);
        else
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
        _dialogs.Show($"重大事件    /    {Date(v.Minute)}   {Time(v.Minute)}    ·    已暂停",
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
        _dialogs.Show($"工程回报    /    {Date(now.Minute)}   {Time(now.Minute)}",
            now.Has(Expanded) ? "白榆粮食仓场已完工" : "扩建决议已办结", message, replies, _dialogs.Close);
    }

    private void Restart()
    {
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
                 _history.Clear();
                 _page = Page.Region;
                 Refresh();
             }, Tone.Warning)], Cancel);
    }
}
