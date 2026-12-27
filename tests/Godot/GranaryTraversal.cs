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
            Month("1028 年 1 月", 0);
            ClearMap();
            await Shot("map");
            await MapInputs();
            if (_capture && !_headless)
            {
                var at = new Vector2(565, 42);
                _viewport.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
                await Frames(20);
                await Shot("hint");
            }
            foreach (var name in new[] { "Focus", "Parliament", "Administration", "Research" })
            {
                await Click(name, disabled: true);
                Require(Find<Button>(name).TooltipText.Contains("暂未开放"), "Missing disabled reason");
            }
            await Click("Finance");
            Expect("拟拨中央款", "20,000", "22,000");
            await Shot("finance");
            await Click("GoToWorks");
            Expect("公共工程");
            await Click("Archive");
            Expect("待批复");
            Require(Maybe<Control>("NationalPanel") == null, "Exclusive sheet left drawer open");
            Require(!Texts().Any(t => t.Contains("粮仓检查")), "Archive leaked the follow-up");
            await Click("Archive");
            Expect("公共工程");
            await Click("Works");
            ClearMap();
            await Click("Region");
            Require(Find<Button>("Back").Disabled, "Region did not clear navigation");
            await Click("WhiteElm");
            await Shot("city");
            await Click("PinDaily");
            await Click("PinTotal");
            await Click("PinTraits");
            await Click("PinTraits");
            Require(Maybe<Label>("TrackedTraits") == null, "Removing one pin failed");
            await Click("City");
            Require(Maybe<Control>("CityPanel") == null, "City tab did not fold");
            Expect("每日货运    100", "累计货运    0");
            await Shot("pinned");
            await Click("ClearPins");
            ClearMap();
            await Click("City");
            await Click("Overview");
            await Click("Finance");
            Expect("经济与财政", "Weißulmen");
            Require(Maybe<Button>("Approve") == null, "Left replacement did not close decision");
            await Click("Back");
            Expect("Weißulmen");
            await KeyPress(Key.Escape);
            ClearMap();
            await Click("WhiteElm");
            await Route(city: true);
            await Route(city: false);
            await Click("Works");
            await Click("Approve");
            await Click("Speed4");
            Expect("已暂停");
            Find<Button>("Restart").GrabFocus();
            await KeyPress(Key.Space);
            _viewport.PushInput(new InputEventKey { Keycode = Key.Space, Pressed = true, Echo = true }, true);
            Expect("推进中");
            Require(Maybe<Button>("ConfirmRestart") == null, "Space activated the focused control");
            await Frames(10);
            await KeyPress(Key.Space);
            Expect("已暂停");
            var progress = Find<ProgressBar>("ConstructionProgress");
            var paused = progress.Value;
            var month = Find<ProgressBar>("MonthProgress");
            var monthPaused = month.Value;
            Require(monthPaused > 0, "Month did not move");
            Require(paused > 0, "Playback did not move");
            await Frames(6);
            Require(paused == progress.Value && month.Value == monthPaused, "Time passed while paused");
            await Shot("month");
            await KeyPress(Key.Key3);
            await KeyPress(Key.Space);
            await Click("Transport");
            await Frames(4);
            Expect("推进中");
            Require(month.Value > monthPaused, "Switching tabs paused the game");
            await Click("Transport");
            await Click("Archive");
            Expect("推进中");
            await Click("CloseArchive");
            Expect("推进中");
            await Click("Restart");
            Find<Button>("ConfirmRestart").GrabFocus();
            await KeyPress(Key.Space);
            Expect("回到开工之前");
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

    private void ClearMap()
    {
        Require(Maybe<Control>("NationalPanel") == null && Maybe<Control>("CityPanel") == null &&
            Maybe<Control>("ArchiveSheet") == null && Maybe<Control>("TrackedFreight") == null,
            "Unexpected drawer, sheet or data on map");
        Require(Find<Control>("RegionMap").Size.X == root.Size.X, "Map does not span viewport");
    }

    private async Task MapInputs()
    {
        var map = Find<Control>("RegionMap").GetGlobalRect();
        var terrain = Find<Control>("Terrain");
        var initial = terrain.GetGlobalRect();
        var pin = Find<Button>("WhiteElm");
        var p = map.Position + map.Size * new Vector2(.4f, .38f);
        void Move(Vector2 at) => _viewport.PushInput(
            new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        void Mouse(MouseButton button, Vector2 at, bool down) => _viewport.PushInput(
            new InputEventMouseButton { ButtonIndex = button, Position = at, GlobalPosition = at, Pressed = down }, true);
        Move(p);
        Mouse(MouseButton.WheelUp, p, true);
        Mouse(MouseButton.WheelUp, p, false);
        await Frames(2);
        Require(terrain.GetGlobalRect().Size.X > initial.Size.X, "Scroll did not zoom map");
        var start = pin.GlobalPosition;
        Mouse(MouseButton.Middle, p, true);
        var moved = p + new Vector2(25, 15);
        Move(moved);
        Mouse(MouseButton.Middle, moved, false);
        await Frames(2);
        Require(pin.GlobalPosition.DistanceTo(start + moved - p) < 2, "Middle drag lost marker");
        foreach (var key in new[] { Key.W, Key.S, Key.D, Key.A })
        {
            start = terrain.Position;
            _viewport.PushInput(new InputEventKey { Keycode = key, Pressed = true }, true);
            await Frames(3);
            _viewport.PushInput(new InputEventKey { Keycode = key, Pressed = false }, true);
            Require(terrain.Position.DistanceTo(start) > 0, $"No pan for {key}");
        }
        var view = terrain.GetGlobalRect();
        await Click("Overview");
        await Click("City");
        await Shot("both");
        Require(Find<Control>("NationalPanel").GetGlobalRect().End.X < Find<Control>("CityPanel").GlobalPosition.X,
            "Two drawers overlap");
        await Click("Archive");
        Require(Maybe<Control>("CityPanel") == null && Maybe<Control>("NationalPanel") == null,
            "Drawers still active under archive");
        await KeyPress(Key.Escape);
        Expect("Weißulmen", "决议总览");
        await Click("CloseLeft");
        Expect("Weißulmen");
        await Click("CloseCity");
        Require(terrain.GetGlobalRect().IsEqualApprox(view), "Opening drawers changed camera");
        await Click("Recenter");
        Require(terrain.GetGlobalRect().IsEqualApprox(initial), "Recenter did not restore map");
        var edge = map.GetCenter() + new Vector2(map.Size.X / 2 - 4, 0);
        foreach (var (at, direction) in new[] {
            (edge, Vector2.Left), (new Vector2(3, edge.Y), Vector2.Right),
            (new Vector2(root.Size.X / 2, 3), Vector2.Down),
            (new Vector2(root.Size.X / 2, root.Size.Y - 3), Vector2.Up) })
        {
            Move(at);
            await Frames(4);
            Require((terrain.GlobalPosition - initial.Position).Dot(direction) > 0, $"No pan at {at}");
            await Click("Recenter");
        }
        await Click("MapSettings");
        await Click("EdgePan");
        await Shot("settings");
        await Click("CloseOptions");
        await Click("Recenter");
        Move(edge);
        await Frames(5);
        Require(terrain.GetGlobalRect().IsEqualApprox(initial), "Disabled edge still panned");
        await Click("MapSettings");
        await Click("EdgePan");
        await KeyPress(Key.Escape);
        GD.Print("PASS camera / folding / edge setting");
    }

    private void Month(string expected, double progress)
    {
        Require(Find<Label>("CurrentMonth").Text == expected, $"Expected {expected}");
        var bar = Find<ProgressBar>("MonthProgress");
        Require(!bar.ShowPercentage && Math.Abs(progress - bar.Value) < .0001, $"Month progress {bar.Value}");
        Require(Find<Control>("TimeControls").FindChildren("*", "Label", true, false).OfType<Label>()
            .All(l => !l.Text.Contains(':') && !l.Text.Contains('日')), "Precise time leaked into the toolbar");
    }

    private async Task Route(bool city)
    {
        if (!city)
        {
            await Click("Overview");
            await Shot("overview");
        }
        Expect("60", "50,000", "45,000", "22,000");
        Require(Maybe<Button>("Inspect") == null, "Inspection was revealed early");
        await Click(city ? "CityApprove" : "Approve");
        await Click(city ? "Overview" : "WhiteElm");
        await Click("PinDaily");
        await Click("PinTotal");
        await Click("PinTraits");
        Expect("每日货运    80");
        var card = Find<Control>("TrackedFreight").GetGlobalRect();
        Require(card.Position.X >= Find<Control>("NationalPanel").GetGlobalRect().End.X &&
            card.End.X <= Find<Control>("CityPanel").GlobalPosition.X, "Pinned data covered by a drawer");
        Require(Find<Button>("Approve").Disabled, "Second entry allows another approval");
        await Click("Approve", disabled: true);
        Expect("35", "30,000", "25,000", "12,000", "80", "仓场施工限行  -20%");
        await Shot(city ? "construction" : "other-entry");
        await Click("Finance");
        Expect("已付中央拨款", "已付地方配套", "30,000", "25,000", "12,000");
        await Click("Transport");
        Expect("运输与调度", "-20%", "80");
        await Shot(city ? "transport" : "transport-again");
        await Click("Works");
        Require(Find<Button>("Approve").Disabled, "Works allowed double payment");
        if (city)
        {
            await Click("Region");
            await KeyPress(Key.Space);
            await Frames(36);
            Require(Find<Label>("TrackedTotal").Text != "累计货运    0", "Collapsed pin did not refresh");
            await KeyPress(Key.Space);
            await Shot("map-in-progress");
            await Click("City");
            await Click("CityDetails");
        }
        await Click("Advance");
        Month("1028 年 1 月", 20.0 / 31);
        Expect("累计货运    1,600");
        Expect("重大事件    /    1028 年 1 月 21 日", "已暂停", "1,600", "运粮车队滞留");
        await Shot(city ? "event" : "event-again");
        await KeyPress(Key.Escape);
        Find<Button>("Answer_stagger").GrabFocus();
        await KeyPress(Key.Space);
        await Click("Restart", behindModal: true);
        Expect("运粮车队滞留", "重大事件    /    1028 年 1 月 21 日", "已暂停");
        await Click(city ? "Answer_reroute" : "Answer_stagger");
        Expect("已暂停", city ? "已下达绕行令" : "已下达分时放行令");
        await Shot(city ? "reroute" : "stagger");
        await Click("Advance");
        Month("1028 年 2 月", 14.0 / 29);
        Expect("工程回报    /    1028 年 2 月 15 日", "白榆粮食仓场已完工", "3,600", "110", "粮仓扩建完工  +10",
            city ? "安排车队绕行" : "分时放行车队");
        Expect("每日货运    110", "累计货运    3,600");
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
        await Click("Archive");
        Expect("已办结", city ? "安排车队绕行" : "分时放行车队");
        await Shot(city ? "archive" : "archive-again");
        await Click("CloseArchive");
        Expect("公共工程", "Weißulmen");
        await Click("Advance");
        Month("1028 年 2 月", 16.0 / 29);
        Expect("35", "30,000", "25,000", "12,000");
        Require(!Find<Button>("Approve").Disabled, "Cooldown did not end");
        await Click("Restart");
        await Shot(city ? "restart" : "restart-again");
        await Click("ConfirmRestart");
        Month("1028 年 1 月", 0);
        ClearMap();
        Expect("60", "50,000", "45,000", "22,000");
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
