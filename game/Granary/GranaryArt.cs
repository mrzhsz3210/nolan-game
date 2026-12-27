using Godot;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Granary;

internal static class GranaryArt
{
    public static void Barn(InkDrawing d, Vector2 foot, float s, Color color)
    {
        Vector2 P(float x, float y) => foot + new Vector2(x, -y) * s;
        void Line(params Vector2[] p) => d.Stroke(color, 1.5f * s, p);

        d.Poly(Navy, P(0, 0), P(0, 30), P(20, 48), P(66, 48), P(86, 30), P(86, 0));
        d.Poly(new Color(color, .22f), P(20, 48), P(66, 48), P(88, 29), P(42, 29));
        Line(P(-4, 0), P(90, 0));
        Line(P(0, 0), P(0, 30), P(20, 48), P(66, 48), P(88, 29), P(40, 29), P(20, 48));
        Line(P(40, 0), P(40, 29));
        Line(P(86, 0), P(86, 29));
        for (var i = 0; i < 4; ++i)
        {
            var x = 45 + i * 11;
            Line(P(x, 1), P(x, 20), P(x + 5, 20), P(x + 5, 1));
            Line(P(x, 14), P(x + 5, 14));
        }
        for (var i = 0; i < 7; ++i)
            d.Stroke(Brass, s, P(26 + i * 6, 47), P(45 + i * 6, 30));
        Line(P(10, 0), P(10, 22), P(30, 22), P(30, 0));
        Line(P(10, 22), P(30, 0));
        Line(P(10, 0), P(30, 22));
        d.Ring(P(20, 33), 3 * s, color, 1.5f * s);
        Line(P(51, 49), P(51, 56), P(63, 56), P(63, 49));
        d.Poly(color, P(48, 56), P(57, 63), P(66, 56));
    }

    public static void Landscape(InkDrawing d)
    {
        var c = new Vector2(208, 87);
        var pale = new Color(Gold, .44f);
        for (var j = 0; j < 41; j++)
        {
            var v = Vector2.Left.Rotated(Mathf.Pi * j / 40);
            d.Stroke(pale, 1, c + v * 42, c + v * (j % 2 == 0 ? 77 : 63));
        }
        d.DrawArc(c, 38, Mathf.Pi, Mathf.Tau, 48, Gold, 1, true);
        for (var j = 0; j < 6; ++j)
        {
            var line = Enumerable.Range(0, 40).Select(i =>
                new Vector2(i * 10 + 11, 82 + Mathf.Sin(i * .34f + j * .24f) * 9 + j * 5)).ToArray();
            d.Stroke(pale, 1, line);
        }
        Barn(d, new(86, 108), 1, Brass);
        Barn(d, new(246, 108), 1, Brass);
        Barn(d, new(146, 109), 1.5f, Gold);
        for (var i = 1; i < 10; i++)
        {
            var root = new Vector2(208, 110);
            var offset = new Vector2(i * 16, 0);
            d.Stroke(Brass, 1, root + offset, root + offset * 1.25f + new Vector2(0, 23));
            d.Stroke(Brass, 1, root - offset, root - offset * 1.25f + new Vector2(0, 23));
        }
        foreach (var x in new[] { 59, 357 })
        {
            var foot = new Vector2(x, 114);
            d.Wheat(foot, -.42f, 1.15f, Gold);
            d.Wheat(foot, 0, 1.45f, Gold);
            d.Wheat(foot, .42f, 1.15f, Gold);
        }
        d.Stroke(Gold, 1, new(8, 110), new(408, 110));
    }
}
