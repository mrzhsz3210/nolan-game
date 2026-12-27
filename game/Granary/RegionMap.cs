using Godot;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Granary;

/// <summary>白榆平原示意图。邻城只是地标，只有白榆是可选目标。</summary>
internal sealed class RegionMap
{
    private const float X = .5f, Y = .46f;
    private readonly Ui _ui;
    public MapCamera Camera { get; }

    public RegionMap(Control host, Ui ui, Action openCity, bool checking)
    {
        _ui = ui;
        host.ClipContents = true;
        var terrain = host.Put(new InkDrawing(Terrain) { Name = "Terrain" }).Fill();
        var pin = ui.Button(host, "WhiteElm", "", "白榆  ·  查看城市信息与建设决议", openCity)
            .At(0, 0, 160, 156);
        foreach (var state in new[] { "normal", "pressed", "hover", "focus" })
            pin.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        var marker = pin.Put(new InkDrawing(d => Marker(d, pin.IsHovered() || pin.HasFocus()))).Fill();
        pin.MouseEntered += marker.QueueRedraw;
        pin.MouseExited += marker.QueueRedraw;
        pin.FocusEntered += marker.QueueRedraw;
        pin.FocusExited += marker.QueueRedraw;
        Camera = new MapCamera(host, terrain, pin, new(X, Y), checking);
        host.Put(new InkDrawing(Frame)).Fill();
    }

    private void Terrain(InkDrawing d)
    {
        var w = d.Size.X;
        var h = d.Size.Y;
        var rng = new Random(281);
        Vector2 P(float x, float y) => new(x * w, y * h);
        var land = new Color("203b42");
        d.DrawRect(new Rect2(Vector2.Zero, d.Size), land);
        Fields(d, rng);

        // 林地与等高纹。地图装饰的随机源不接触模拟。
        foreach (var (x, y, radius) in new[] { (.16f, .05f, 125), (.41f, .06f, 57),
            (.04f, .66f, 105), (.79f, .7f, 113), (1f, .15f, 90), (.53f, .92f, 80) })
        {
            var c = P(x, y);
            for (var i = 0; i < 6; i++)
            {
                var points = Enumerable.Range(0, 121).Select(j =>
                {
                    var a = Mathf.Tau * j / 120;
                    var r = radius * (.7f + i * .13f + .08f * Mathf.Sin(a * 3) + .04f * Mathf.Cos(a * 8 + i / 3f));
                    return c + new Vector2(Mathf.Cos(a), .7f * Mathf.Sin(a)) * r;
                }).ToArray();
                d.Stroke(new Color("58747366"), 1, points);
            }
            for (var i = 0; i < radius; ++i)
            {
                var p = c + Vector2.Right.Rotated(rng.NextSingle() * Mathf.Tau) * rng.NextSingle() *
                    radius * new Vector2(1, .65f);
                var u = new Vector2(4, 0);
                var v = new Vector2(0, 10);
                d.Poly(new Color("122e36"), p - v, p + u, p - u);
                d.Stroke(new Color("65887b99"), 1, p - u, p - v, p + u);
            }
        }

        for (int x = 0; x < w; x += 96)
            d.DrawLine(new(x, 0), new(x, h), new Color("aabbaa1c"));
        for (int y = 0; y < h; y += 96)
            d.DrawLine(new(0, y), new(w, y), new Color("aabbaa1c"));

        var river = Curve(P(-.1f, .19f), P(.1f, .3f), P(.21f, .29f), P(.39f, .33f),
            P(.54f, .28f), P(.66f, .30f), P(.8f, .395f), P(.93f, .36f), P(1.1f, .44f));
        d.Stroke(new Color("6c9693"), 21, river);
        d.Stroke(new Color("153545"), 19, river);
        d.Stroke(new Color("21516a"), 16, river);
        d.Stroke(new Color("31657a"), 12, river);
        for (var i = 2; i < river.Length; i += 3)
            d.DrawLine(river[i - 1], river[i], new Color("87b1c4aa"), 1, true);

        var west = P(.2f, .49f);
        var city = P(X, Y);
        var south = P(.36f, .69f);
        var east = P(.8f, .395f);
        var capital = P(.62f, .235f);
        void Road(params Vector2[] p)
        {
            var line = Curve(p);
            d.Stroke(new Color("192c31"), 5, line);
            d.Stroke(new Color("ab956c"), 2, line);
        }
        Road(P(-.1f, .53f), west, P(.31f, .485f), city, P(.69f, .465f), east, P(1.1f, .59f));
        Road(west, P(.23f, .63f), south, P(.4f, .875f), P(.43f, 1.1f));
        Road(south, P(.5f, .64f), P(.64f, .593f), east);
        Road(P(.53f, -.1f), capital, P(.8f, .1f), P(.85f, -.1f));
        var rail = Curve(P(.16f, 1.1f), south, city, P(.58f, .33f), capital, P(.63f, -.1f));
        d.Stroke(Ink, 7, rail);
        d.Stroke(new Color("ccb587"), 3, rail);
        for (var i = 1; i < rail.Length; ++i)
        {
            var v = (rail[i] - rail[i - 1]).Normalized().Orthogonal() * 3;
            d.DrawLine(rail[i] + v, rail[i] - v, Ink, 1.8f, true);
        }

        void Town(Vector2 p, string name, bool large = false)
        {
            for (var j = 0; j < (large ? 50 : 23); j++)
            {
                var block = p + new Vector2(rng.Next(-30, 30), rng.Next(-13, 14)) * (large ? 1.45f : 1f);
                d.DrawRect(new Rect2(block, new Vector2(rng.Next(3, 9), rng.Next(3, 7))), new Color("98896c9c"));
            }
            d.Disk(p, 10, Ink);
            d.Ring(p, 8, Soft);
            d.Diamond(p, large ? 6 : 4, Soft);
            d.Caption(_ui.Body, p + new Vector2(0, large ? -29 : 36), name, large ? 20 : 17, Paper, 5);
        }
        Town(west, "施泰因布吕克");
        Town(south, "科恩费尔德");
        Town(east, "魏登哈芬");
        Town(capital, "洛维恩", true);
        d.Caption(_ui.Body, P(.335f, .277f), "瓦 尔 道 河", 16, new Color("b4d5dc"), 4);
    }

    private void Frame(InkDrawing d)
    {
        var w = d.Size.X;
        var h = d.Size.Y;
        for (var i = 0; i < 34; i++)
            d.DrawRect(new Rect2(i * 2, i * 2, w - i * 4, h - i * 4), new Color(Ink, .03f), false, 2);
        d.DrawRect(new Rect2(18, 18, 193, 70), new Color(Ink, .84f));
        d.DrawRect(new Rect2(18, 18, 3, 70), Brass);
        d.Caption(_ui.Serif, new(114, 49), "白榆平原联合区", 23, Paper);
        d.Caption(_ui.Body, new(114, 74), "地 区 示 意 图", 15, Soft);
        Compass(d, new Vector2(w - 65, 70));
    }

    private static void Fields(InkDrawing d, Random rng)
    {
        for (var j = -2; j <= d.Size.Y / 52 + d.Size.X / 600 + 1; j++)
        for (var i = -1 - j / 5; i <= d.Size.X / 86 + 1; i++)
        {
            var p = new Vector2(i * 86 + j * 16, j * 52 - i * 7);
            var u = new Vector2(81, -7);
            var v = new Vector2(14, 48);
            var shade = rng.NextSingle();
            d.Poly(new Color("345253").Lerp(new Color("747450"), shade) with { A = .26f },
                p, p + u, p + u + v, p + v);
            if (shade < .45f)
                continue;
            for (var k = 1; k < 10; ++k)
            {
                var a = p + (shade < .75f ? u : v) * k / 10;
                d.DrawLine(a, a + (shade < .75f ? v : u), new Color("bfb38318"), 1, true);
            }
        }
    }

    private static Vector2[] Curve(params Vector2[] points)
    {
        using var curve = new Curve2D { BakeInterval = 8 };
        for (int i = 0; i < points.Length; i++)
        {
            var tangent = (points[Math.Min(i + 1, points.Length - 1)] - points[Math.Max(0, i - 1)]) / 6;
            curve.AddPoint(points[i], -tangent, tangent);
        }
        return curve.GetBakedPoints();
    }

    private void Compass(InkDrawing d, Vector2 c)
    {
        d.Ring(c, 25, Brass);
        d.Ring(c, 21, Brass);
        for (var i = 0; i < 8; i++)
        {
            var v = Vector2.Up.Rotated(i * Mathf.Pi / 4);
            var tip = c + v * (i % 2 == 0 ? 33 : 17);
            d.Poly(Gold, c, tip, c + v.Orthogonal() * 5);
            d.Poly(Brass, c, tip, c - v.Orthogonal() * 5);
        }
        d.Disk(c, 3, Ink);
        d.Caption(_ui.Roman, c + new Vector2(0, -39), "N", 17, Gold);
    }

    private void Marker(InkDrawing d, bool hover)
    {
        var c = new Vector2(80, 66);
        var gold = hover ? Paper : Gold;
        d.Disk(c, 65, new Color(Ink, .52f));
        d.Ring(c, 63, gold, hover ? 2 : 1);
        d.Disk(c, 55, Navy);
        d.Ring(c, 55, gold, 2);
        d.Ring(c, 49, Brass);
        for (var i = 0; i < 12; i++)
            d.Diamond(c + Vector2.Up.Rotated(i * Mathf.Pi / 6) * 63, i % 3 == 0 ? 4 : 2, gold);
        GranaryArt.Barn(d, c + new Vector2(-34, 16), .78f, gold);
        d.DrawRect(new Rect2(14, 109, 132, 41), hover ? Gold : Ink);
        d.DrawRect(new Rect2(14, 109, 132, 41), gold, false, 2);
        d.Caption(_ui.Bold, new(77, 139), "白 榆", 24, hover ? Ink : Paper);
        d.Stroke(hover ? Ink : Gold, 2, new(124, 124), new(130, 130), new(124, 136));
    }
}
