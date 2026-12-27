using Godot;
using Nolan.Game.Client;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Interface;

/// <summary>时间及资源栏。宿主负责提供格式化后的数值和响应操作。</summary>
internal sealed class Toolbar
{
    public const int Height = 84;
    private readonly Control _bar;
    private readonly Ui _ui;
    private readonly Label _day;
    private readonly Label _clock;
    private readonly Label _state;
    private readonly Button _toggle;
    private readonly Dictionary<int, Button> _speeds = [];
    private int _selected;
    private bool? _playing;
    private int _count;

    public Toolbar(Control host, Ui ui, string subtitle, Action toggle, Action<int> select)
    {
        _ui = ui;
        _bar = Panel(host, Ink).Fill();
        _bar.AnchorBottom = 0;
        _bar.OffsetBottom = Height;
        Panel(_bar, Brass).At(0, -1, 0, 1, 0, 1).AnchorRight = 1;

        _bar.Put(new InkDrawing(Symbols.Seal)).At(20, 15, 52, 52);
        ui.Text(_bar, "道阻且长", 27, Paper, ui.Serif).At(85, 8, 124, 37);
        ui.Text(_bar, subtitle, 14, Gold).At(86, 46, 128, 23);

        var time = _bar.Put(new Control()).At(-452, 0, 452, Height, 1);
        Panel(time, Rule).At(0, 18, 1, 48);
        _day = ui.Text(time, "", 22, Paper, ui.Bold).At(22, 10, 146, 32);
        _clock = ui.Text(time, "", 16, Soft).At(23, 43, 56, 26);
        _state = ui.Text(time, "", 15, Gold).At(82, 43, 72, 26);
        _toggle = ui.Button(time, "PlayPause", "继续", "空格键暂停或继续", toggle)
            .At(154, 21, 89, 42);
        var pos = 254;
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
        var meter = _bar.Put(new Control()).At(214 + 148 * _count++, 9, 147, 65).Hint(tooltip);
        Panel(meter, Rule).At(0, 12, 1, 40);
        meter.Put(new InkDrawing(symbol)).At(15, 18, 28, 28);
        _ui.Text(meter, title, 15, Soft).At(54, 2, 92, 25);
        return _ui.Text(meter, "", 23, Paper, _ui.Bold).At(53, 26, 92, 34);
    }

    public void Update(string day, string clock, bool playing, int speed)
    {
        _day.Text = day;
        _clock.Text = clock;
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
