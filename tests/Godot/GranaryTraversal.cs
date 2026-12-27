using Godot;

namespace Nolan.Game.Checks;

/// <summary>显式 --check-granary 才运行。只访问显示树和输入，不持有客户端或模拟对象。</summary>
internal sealed class GranaryTraversal(Control root)
{
    private readonly Viewport _viewport = root.GetViewport();
    private readonly bool _capture = OS.GetCmdlineUserArgs().Contains("--screens");
    private readonly bool _headless = DisplayServer.GetName() == "headless";

    public async void Run()
    {
        try
        {
            await Frames(3);
            GD.Print($"Viewport {root.Size} / {root.GetWindow().Size} / {DisplayServer.GetName()}");
            _viewport.NotifyMouseEntered();
            await Shot("map");
            if (_capture && !_headless)
            {
                var at = new Vector2(565, 42);
                _viewport.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
                await Frames(20);
                await Shot("hint");
            }
            await Click("WhiteElm");
            await Shot("city");
            await Click("Overview");
            await Click("Back");
            Expect("Weißulmen");
            await KeyPress(Key.Escape);
            await Click("OpenCity");
            await Route(city: true);
            await Route(city: false);
            await Click("Overview");
            await Click("Approve");
            await Click("Speed4");
            Expect("已暂停");
            await Click("PlayPause");
            await Frames(10);
            await KeyPress(Key.Space);
            Expect("已暂停");
            var progress = Find<ProgressBar>("ConstructionProgress");
            var paused = progress.Value;
            Require(paused > 0, "Playback did not move");
            await Frames(6);
            Require(paused == progress.Value, "Time passed while paused");
            await KeyPress(Key.Key3);
            await KeyPress(Key.Space);
            await Frames(4);
            Expect("推进中");
            await Click("Restart");
            await Click("Cancel");
            Expect("推进中");
            await Click("PlayPause");
            Expect("已暂停");
            GD.Print("NOLAN_GRANARY_PLAYTHROUGH_OK");
            root.GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            root.GetTree().Quit(1);
        }
    }

    private async Task Route(bool city)
    {
        if (!city)
        {
            await Click("Overview");
            await Shot("overview");
        }
        Expect("60", "50,000", "45,000", "22,000", "100");
        Require(Maybe<Button>("Inspect") == null, "Inspection was revealed early");
        await Click("Approve");
        await Click(city ? "Overview" : "WhiteElm");
        Require(Find<Button>("Approve").Disabled, "Second entry allows another approval");
        await Click("Approve", disabled: true);
        Expect("35", "30,000", "25,000", "12,000", "80", "仓场施工限行  -20%");
        await Shot(city ? "construction" : "other-entry");
        await Click("Advance");
        Expect("第 20 日", "已暂停", "1,600", "运粮车队滞留");
        await Shot(city ? "event" : "event-again");
        await KeyPress(Key.Escape);
        await KeyPress(Key.Space);
        await Click("Restart", behindModal: true);
        Expect("运粮车队滞留", "第 20 日", "已暂停");
        await Click(city ? "Answer_reroute" : "Answer_stagger");
        Expect("已暂停", city ? "已下达绕行令" : "已下达分时放行令");
        await Shot(city ? "reroute" : "stagger");
        await Click("Advance");
        Expect("第 45 日", "白榆粮食仓场已完工", "3,600", "110", "粮仓扩建完工  +10",
            city ? "安排车队绕行" : "分时放行车队");
        Require(!Texts().Any(t => t.StartsWith("仓场施工限行  -")), "Restriction remained");
        await Shot(city ? "report" : "report-stagger");
        if (city)
        {
            await Click("CloseReport");
            await Shot("follow-up");
            await Click("Inspect");
        }
        else
            await Click("InspectNow");
        Require(Find<Button>("Inspect").Disabled, "Inspection was not settled");
        Expect("已检查", "冷却中");
        await Shot(city ? "checked" : "checked-again");
        await Click("Advance");
        Expect("第 47 日", "35", "30,000", "25,000", "12,000");
        Require(!Find<Button>("Approve").Disabled, "Cooldown did not end");
        await Click("Restart");
        await Shot(city ? "restart" : "restart-again");
        await Click("ConfirmRestart");
        Expect("第 0 日", "60", "50,000", "45,000", "22,000", "暂无货运修正");
        Require(Maybe<Button>("Inspect") == null, "Old follow-up survived restart");
        GD.Print(city ? "PASS city / reroute" : "PASS overview / stagger");
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; ++i)
            await root.ToSignal(root.GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private T? Maybe<T>(string name) where T : Control =>
        root.FindChildren(name, "", true, false).OfType<T>().SingleOrDefault(x => x.IsVisibleInTree());

    private T Find<T>(string name) where T : Control =>
        Maybe<T>(name) ?? throw new InvalidOperationException($"Missing visible control {name}");

    private IEnumerable<Control> Visible() =>
        root.FindChildren("*", "Control", true, false).Cast<Control>().Where(c => c.IsVisibleInTree());

    private IEnumerable<string> Texts() =>
        Visible().OfType<Label>().Select(label => label.Text).Concat(Visible().OfType<Button>().Select(b => b.Text));

    private void Expect(params string[] phrases)
    {
        var labels = Texts().ToArray();
        foreach (var phrase in phrases)
            Require(labels.Any(t => t == phrase || (!char.IsDigit(phrase[0]) && t.Contains(phrase))),
                $"Missing {phrase} in {string.Join(" | ", labels)}");
    }

    private static void Require(bool ok, string why)
    {
        if (!ok)
            throw new InvalidOperationException(why);
    }

    private async Task Click(string name, bool disabled = false, bool behindModal = false)
    {
        var button = Find<Button>(name);
        Require(button.Disabled == disabled, $"Unexpected enabled state for {name}");
        var p = button.GetGlobalRect().GetCenter();
        _viewport.PushInput(new InputEventMouseMotion { Position = p, GlobalPosition = p }, true);
        var hit = _viewport.GuiGetHoveredControl();
        Require((hit == button) != behindModal, $"At {p}, expected {name}, hit {hit?.Name}");
        foreach (var down in new[] { true, false })
            _viewport.PushInput(new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Left, Position = p, GlobalPosition = p, Pressed = down,
                ButtonMask = down ? MouseButtonMask.Left : 0
            }, true);
        await Frames(2);
    }

    private async Task KeyPress(Key key)
    {
        foreach (var down in new[] { true, false })
            _viewport.PushInput(new InputEventKey { Keycode = key, Pressed = down }, true);
        await Frames(2);
    }

    private async Task Shot(string name)
    {
        foreach (var node in Visible().Where(n => n is Label or Button))
        {
            var text = node is Label l ? l.Text : ((Button)node).Text;
            var font = node.GetThemeFont("font");
            var box = node.GetGlobalRect();
            Require(root.GetGlobalRect().Grow(1).Encloses(box), $"Outside viewport: {text} {box}");
            if (_headless)
                continue;
            foreach (var ch in text + node.TooltipText)
                Require(char.IsWhiteSpace(ch) || font.HasChar(ch), $"Missing glyph {ch} in {text}");
            foreach (var line in text.Split('\n'))
            {
                var width = font.GetStringSize(line, fontSize: node.GetThemeFontSize("font_size")).X;
                Require(width <= box.Size.X + 1, $"Text clipped: {text} ({width} > {box.Size.X})");
            }
        }
        if (!_capture || _headless)
            return;
        await root.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var picture = _viewport.GetTexture().GetImage();
        var folder = OS.HasFeature("editor") ? "../artifacts/checks" : "../checks";
        var path = Path.GetFullPath(Path.Combine(folder, $"{root.GetWindow().Size.X}-{name}.png"));
        Require(picture.SavePng(path) == Error.Ok, $"Cannot write {path}");
    }
}
