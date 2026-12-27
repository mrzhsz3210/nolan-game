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

    public static void Map(InkDrawing d)
    {
        d.Stroke(Gold, 1.6f, new(2, 6), new(10, 3), new(18, 6), new(26, 3), new(26, 22),
            new(18, 25), new(10, 22), new(2, 25), new(2, 6));
        d.Stroke(Brass, 1.4f, new(10, 3), new(10, 22));
        d.Stroke(Brass, 1.4f, new(18, 6), new(18, 25));
        d.Diamond(new(14, 14), 4, Gold);
    }

    public static void Focus(InkDrawing d)
    {
        d.Stroke(Gold, 1.8f, new(5, 26), new(5, 3), new(16, 3), new(16, 6), new(26, 6),
            new(23, 11), new(26, 16), new(13, 16), new(13, 13), new(5, 13));
        d.Diamond(new(5, 3), 2.8f, Gold);
    }

    public static void Decision(InkDrawing d)
    {
        d.Stroke(Gold, 1.6f, new(22, 7), new(22, 3), new(4, 3), new(4, 25), new(22, 25), new(22, 18));
        d.Stroke(Brass, 1.5f, new(8, 8), new(15, 8));
        d.Stroke(Gold, 2.5f, new(9, 15), new(14, 20), new(26, 8));
    }

    public static void Works(InkDrawing d)
    {
        d.Stroke(Gold, 1.7f, new(3, 25), new(24, 25), new(24, 4), new(3, 25));
        d.Stroke(Brass, 1.5f, new(13, 21), new(20, 21), new(20, 14), new(13, 21));
        d.Stroke(Gold, 2, new(2, 18), new(16, 4), new(19, 7));
        d.Stroke(Gold, 2, new(12, 2), new(16, 6));
    }

    public static void Research(InkDrawing d)
    {
        d.Stroke(Gold, 1.6f, new(8, 3), new(20, 3));
        d.Stroke(Gold, 1.6f, new(11, 3), new(11, 11), new(3, 24), new(25, 24), new(17, 11), new(17, 3));
        d.Stroke(Gold, 1.6f, new(8, 16), new(20, 16));
        d.Disk(new(13, 20), 1.4f, Gold);
        d.Disk(new(17, 12), 1, Gold);
    }

    public static void Freight(InkDrawing d)
    {
        d.DrawSetTransform(Vector2.Zero, 0, new Vector2(.68f, .68f));
        Wagon(d);
    }

    public static void City(InkDrawing d)
    {
        d.Stroke(Gold, 1.6f, new(1, 25), new(27, 25));
        d.Stroke(Gold, 1.6f, new(4, 25), new(4, 13), new(10, 13), new(10, 8), new(14, 2),
            new(18, 8), new(18, 16), new(24, 16), new(24, 25));
        d.Ring(new(14, 11), 1.6f, Gold, 1.5f);
        d.Stroke(Brass, 2, new(14, 25), new(14, 19));
    }

    public static void Archive(InkDrawing d)
    {
        d.Stroke(Gold, 1.6f, new(14, 24), new(9, 21), new(2, 21), new(2, 5), new(9, 5),
            new(14, 8), new(19, 5), new(26, 5), new(26, 21), new(19, 21), new(14, 24), new(14, 8));
        d.Stroke(Brass, 1.6f, new(6, 10), new(10, 11));
        d.Stroke(Brass, 1.6f, new(6, 15), new(10, 16));
        d.Poly(Gold, new(19, 5), new(23, 5), new(23, 15), new(21, 13), new(19, 15));
    }

    public static void Back(InkDrawing d)
    {
        d.Stroke(Gold, 1.8f, new(10, 4), new(3, 11), new(10, 18));
        d.Stroke(Gold, 1.8f, new(3, 11), new(18, 11), new(24, 16), new(24, 23));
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
