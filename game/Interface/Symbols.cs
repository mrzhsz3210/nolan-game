using Godot;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Interface;

internal static class Symbols
{
    public static void Seal(InkDrawing d)
    {
        d.Ring(new(26, 26), 24, Brass);
        d.Ring(new(26, 26), 21, Brass);
        d.Wheat(new(26, 41), 0, .83f, Gold);
        d.Wheat(new(26, 41), -.52f, .65f, Gold);
        d.Wheat(new(26, 41), .52f, .65f, Gold);
        d.Diamond(new(26, 43), 3, Gold);
    }

    public static void Star(InkDrawing d)
    {
        for (var i = 0; i < 8; i++)
            d.Poly(Gold, new(14, 14), new Vector2(14, 14) + Vector2.Up.Rotated(i * Mathf.Pi / 4) * 14,
                new Vector2(14, 14) + Vector2.Up.Rotated((i + 1) * Mathf.Pi / 4) * 6);
        d.Disk(new(14, 14), 4, Navy);
        d.Disk(new(14, 14), 2, Gold);
    }

    public static void Budget(InkDrawing d)
    {
        d.Stroke(Gold, 1.6f, new(6, 23), new(6, 2), new(25, 2), new(25, 22), new(22, 26), new(5, 26),
            new(2, 22), new(20, 22), new(22, 26));
        for (var j = 0; j < 3; j++)
            d.Stroke(Gold, 1.5f, new(10, 7 + j * 5), new(21 - j * 2, 7 + j * 5));
    }

    public static void Bank(InkDrawing d)
    {
        d.Stroke(Gold, 1.6f, new(1, 9), new(14, 2), new(27, 9), new(1, 9));
        for (var j = 0; j < 4; ++j)
            d.Stroke(Gold, 2, new(5 + 6 * j, 12), new(5 + 6 * j, 21));
        d.Stroke(Gold, 1.6f, new(3, 23), new(25, 23));
        d.Stroke(Gold, 1.6f, new(1, 26), new(27, 26));
    }

    public static void Coins(InkDrawing d)
    {
        d.Ring(new(11, 11), 9, Brass, 2);
        d.Disk(new(17, 17), 10, Navy);
        d.Ring(new(17, 17), 9, Gold, 1.8f);
        d.Diamond(new(17, 17), 4, Gold);
    }

    public static void Wagon(InkDrawing d)
    {
        d.Stroke(Gold, 2, new(2, 10), new(8, 26), new(33, 26), new(39, 10), new(2, 10));
        d.Stroke(Gold, 1.5f, new(4, 16), new(36, 16));
        d.Stroke(Gold, 1.5f, new(6, 21), new(34, 21));
        foreach (var x in new[] { 11, 29 })
        {
            d.Ring(new(x, 30), 5, Gold, 1.5f);
            d.Disk(new(x, 30), 1.5f, Gold);
        }
    }
}
