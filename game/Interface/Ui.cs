using Godot;

namespace Nolan.Game.Interface;

internal enum Tone { Plain, Primary, Subtle, Selected, Warning }

/// <summary>所有窗口共用的临时字体、按钮和定位。坐标以逻辑视口为准。</summary>
internal sealed class Ui
{
    public static readonly Color Navy = new("101e2a"), Ink = new("0a1621"), Slate = new("192e3e");
    public static readonly Color Gold = new("e8c582"), Brass = new("97794d"), Paper = new("f5eddc");
    public static readonly Color Soft = new("b2c4cc"), Rule = new("395060"), Red = new("f3a28f");
    public static readonly Color Clear = Colors.Transparent;

    public readonly Font Body = Typeface(400, "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC", "SimHei");
    public readonly Font Bold = Typeface(700, "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC", "SimHei");
    public readonly Font Serif = Typeface(700, "SimSun", "Songti SC", "Noto Serif CJK SC", "Microsoft YaHei");
    public readonly Font Roman = Typeface(400, "Georgia", "Times New Roman", "Liberation Serif");

    private static SystemFont Typeface(int weight, params string[] faces) => new()
    {
        FontNames = faces, FontWeight = weight, AllowSystemFallback = true,
        DisableEmbeddedBitmaps = true, Hinting = TextServer.Hinting.Light, Oversampling = 2
    };

    public Theme Theme()
    {
        var theme = new Theme { DefaultFont = Body, DefaultFontSize = 17 };
        var box = Box(Ink, Brass, 4);
        box.SetContentMarginAll(12);
        theme.SetStylebox("panel", "TooltipPanel", box);
        theme.SetColor("font_color", "TooltipLabel", Paper);
        theme.SetFont("font", "TooltipLabel", Body);
        theme.SetFontSize("font_size", "TooltipLabel", 16);
        return theme;
    }

    public static StyleBoxFlat Box(Color fill, Color edge, int radius = 3)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = edge };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(edge.A == 0 ? 0 : 1);
        box.SetContentMarginAll(0);
        return box;
    }

    public static Panel Panel(Control host, Color fill, Color edge = default, int radius = 0)
    {
        var panel = host.Put(new Panel { MouseFilter = Control.MouseFilterEnum.Ignore });
        panel.AddThemeStyleboxOverride("panel", Box(fill, edge, radius));
        return panel;
    }

    public Label Text(Control host, string text, int size, Color color, Font? font = null,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = host.Put(new Label
        {
            Text = text, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = align,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        label.AddThemeFontOverride("font", font ?? Body);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    public Button Button(Control host, string name, string title, string hint, Action click,
        Tone tone = Tone.Plain, int size = 17)
    {
        var button = host.Put(new Button { Name = name, Text = title, TooltipText = hint });
        button.Pressed += click;
        button.AddThemeFontSizeOverride("font_size", size);
        button.AddThemeFontOverride("font", tone == Tone.Primary ? Bold : Body);
        Paint(button, tone);
        return button;
    }

    public static void Paint(Button button, Tone tone)
    {
        var (fill, edge, text, hover) = tone switch
        {
            Tone.Primary => (new Color("dfbb79"), Gold, Ink, new Color("f5d79f")),
            Tone.Selected => (new Color("433b2f"), Brass, Gold, new Color("544936")),
            Tone.Subtle => (Clear, Clear, Soft, Slate),
            Tone.Warning => (new Color("542b2e"), new Color("ac6258"), Paper, new Color("753838")),
            _ => (Slate, Rule, Paper, new Color("294356"))
        };
        button.AddThemeStyleboxOverride("normal", Box(fill, edge));
        button.AddThemeStyleboxOverride("hover", Box(hover, tone == Tone.Subtle ? Rule : Gold));
        button.AddThemeStyleboxOverride("pressed", Box(fill.Darkened(0.16f), Brass));
        button.AddThemeStyleboxOverride("disabled", Box(new Color("192734"), Rule));
        button.AddThemeStyleboxOverride("focus", Box(Clear, Paper));
        button.AddThemeColorOverride("font_color", text);
        button.AddThemeColorOverride("font_hover_color", tone == Tone.Primary ? Ink : Paper);
        button.AddThemeColorOverride("font_pressed_color", text);
        button.AddThemeColorOverride("font_focus_color", text);
        button.AddThemeColorOverride("font_disabled_color", new Color("98aab4"));
        button.MouseDefaultCursorShape = button.Disabled ? Control.CursorShape.Arrow : Control.CursorShape.PointingHand;
    }
}

internal static class Layout
{
    public static T Put<T>(this Control host, T control) where T : Control
    {
        host.AddChild(control);
        return control;
    }

    public static T At<T>(this T control, float x, float y, float w, float h, float ax = 0, float ay = 0)
        where T : Control
    {
        control.AnchorLeft = control.AnchorRight = ax;
        control.AnchorTop = control.AnchorBottom = ay;
        control.OffsetLeft = x;
        control.OffsetTop = y;
        control.OffsetRight = x + w;
        control.OffsetBottom = y + h;
        return control;
    }

    public static T Fill<T>(this T control, float left = 0, float top = 0, float right = 0, float bottom = 0)
        where T : Control
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        control.OffsetLeft = left;
        control.OffsetTop = top;
        control.OffsetRight = -right;
        control.OffsetBottom = -bottom;
        return control;
    }

    public static T Hint<T>(this T control, string message) where T : Control
    {
        control.MouseFilter = Control.MouseFilterEnum.Stop;
        control.TooltipText = message;
        return control;
    }
}
