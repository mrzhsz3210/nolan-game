using Godot;
using Nolan.Game.Client;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Interface;

internal sealed record ToolTab(string Id, string Title, Action<InkDrawing> Icon, string Hint, Action? Open = null);

/// <summary>资源、时间和事务入口。宿主提供显示值和操作，栏目不持有模拟对象。</summary>
internal sealed class Toolbar
{
    private const int Header = 84;
    public const int Height = Header + 60;
    private readonly Control _bar;
    private readonly HBoxContainer _meters;
    private readonly Ui _ui;
    private readonly Label _month;
    private readonly ProgressBar _progress;
    private readonly Label _state;
    private readonly Button _toggle;
    private readonly Dictionary<int, Button> _speeds = [];
    private readonly Dictionary<string, Button> _pages = [];
    private readonly HashSet<string> _active = [];
    private int _selected;
    private bool? _playing;

    public Toolbar(Control host, Ui ui, string subtitle, Action toggle, Action<int> select)
    {
        _ui = ui;
        _bar = Panel(host, Ink).Fill();
        _bar.AnchorBottom = 0;
        _bar.OffsetBottom = Height;
        Panel(_bar, Brass).At(0, -1, 0, 1, 0, 1).AnchorRight = 1;
        Panel(_bar, Rule).At(0, Header - 1, 0, 1).AnchorRight = 1;

        _bar.Put(new InkDrawing(Symbols.Seal)).At(20, 15, 52, 52);
        ui.Text(_bar, "道阻且长", 27, Paper, ui.Serif).At(85, 8, 124, 37);
        ui.Text(_bar, subtitle, 14, Gold).At(86, 46, 128, 23);

        _meters = _bar.Put(new HBoxContainer()).Fill(214, 9, 464, Height - 74);
        _meters.AddThemeConstantOverride("separation", 0);
        var time = _bar.Put(new Control { Name = "TimeControls" }).At(-464, 0, 464, Header, 1);
        Panel(time, Rule).At(0, 18, 1, 48);
        _month = ui.Text(time, "", 20, Paper, ui.Bold, HorizontalAlignment.Center).At(8, 6, 143, 30);
        _month.Name = "CurrentMonth";
        _progress = time.Put(new ProgressBar
        {
            Name = "MonthProgress", MaxValue = 1, Step = 0, ShowPercentage = false
        }).At(17, 40, 125, 7).Hint("本月进度  ·  月初重新起算");
        _progress.AddThemeStyleboxOverride("background", Box(Slate, Rule, 1));
        _progress.AddThemeStyleboxOverride("fill", Box(Gold, Clear, 1));
        _state = ui.Text(time, "", 14, Gold, ui.Bold).At(18, 49, 57, 26);
        ui.Text(time, "·  空格键", 14, Soft).At(72, 49, 74, 26);
        _toggle = ui.Button(time, "PlayPause", "继续", "空格键暂停或继续", toggle)
            .At(162, 21, 89, 42);
        var pos = 262;
        foreach (var speed in PlaybackClock.Speeds)
        {
            var key = _speeds.Count + 1;
            _speeds[speed] = ui.Button(time, $"Speed{speed}", $"{speed}×",
                $"按 {key} 选择 {speed} 倍速，暂停时保持暂停", () => select(speed), size: 16)
                .At(pos, 21, 55, 42);
            pos += 59;
        }
    }

    public Label Meter(string title, Action<InkDrawing> symbol, string tooltip)
    {
        var meter = _meters.Put(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }).Hint(tooltip);
        Panel(meter, Rule).At(0, 12, 1, 40);
        meter.Put(new InkDrawing(symbol)).At(15, 18, 28, 28);
        _ui.Text(meter, title, 15, Soft).At(54, 2, 92, 25);
        return _ui.Text(meter, "", 23, Paper, _ui.Bold).At(53, 26, 92, 34);
    }

    public void Navigation(ToolTab[] tabs)
    {
        var row = _bar.Put(new HBoxContainer { Name = "Departments" }).Fill(8, Header, 8, 1);
        row.AddThemeConstantOverride("separation", 0);
        foreach (var tab in tabs)
        {
            var hint = tab.Open == null ? $"{tab.Hint}\n白榆试玩暂未开放" : tab.Hint;
            var button = _ui.Button(row, tab.Id, tab.Title, hint, () => tab.Open?.Invoke());
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            button.Disabled = tab.Open == null;
            var icon = button.Put(new InkDrawing(tab.Icon)).At(-36, -14, 28, 28, .5f, .5f);
            icon.Name = "Icon";
            if (tab != tabs[0])
                Panel(button, Rule).At(0, 15, 1, 29);
            StyleTab(button, false);
            _pages.Add(tab.Id, button);
        }
    }

    private static void StyleTab(Button button, bool active)
    {
        Paint(button, active ? Tone.Selected : Tone.Plain);
        void Style(string state, Color color, Color edge)
        {
            var box = Box(color, Clear, 0);
            box.ContentMarginLeft = 36;
            box.BorderColor = edge;
            box.BorderWidthBottom = 3;
            button.AddThemeStyleboxOverride(state, box);
        }
        Style("normal", active ? new Color("393328") : Navy, active ? Gold : Clear);
        Style("hover", active ? new Color("493e2e") : Slate, Gold);
        Style("pressed", Ink, Brass);
        Style("disabled", Ink, Clear);
        button.GetNode<InkDrawing>("Icon").Modulate = button.Disabled ? new Color("96adbfaa") : Colors.White;
    }

    public void SelectPages(IEnumerable<string> names)
    {
        var next = names.ToHashSet();
        foreach (var name in _active.Except(next))
            StyleTab(_pages[name], false);
        foreach (var name in next.Except(_active))
            StyleTab(_pages[name], true);
        _active.Clear();
        _active.UnionWith(next);
        var back = _pages["Back"];
        if (back.Disabled != next.Contains("Region"))
        {
            back.Disabled = next.Contains("Region");
            StyleTab(back, false);
        }
    }

    public void Update(string month, double progress, bool playing, int speed)
    {
        _month.Text = month;
        _progress.Value = progress;
        if (speed != _selected)
        {
            _selected = speed;
            foreach (var (value, button) in _speeds)
                Paint(button, value == speed ? Tone.Selected : Tone.Plain);
        }
        if (playing == _playing)
            return;
        _playing = playing;
        _state.Text = playing ? "推进中" : "已暂停";
        _toggle.Text = playing ? "暂停" : "继续";
        Paint(_toggle, playing ? Tone.Plain : Tone.Primary);
    }
}
