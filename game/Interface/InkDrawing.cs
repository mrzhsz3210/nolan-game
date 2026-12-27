using Godot;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Interface;

/// <summary>轻量矢量装饰，尺寸变化时重新绘制。没有图像或字体文件依赖。</summary>
internal partial class InkDrawing : Control
{
    private readonly Action<InkDrawing> _paint;

    public InkDrawing(Action<InkDrawing> paint)
    {
        _paint = paint;
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += QueueRedraw;
    }

    public override void _Draw() => _paint(this);

    public void Stroke(Color color, float width, params Vector2[] points) =>
        DrawPolyline(points, color, width, true);

    public void Disk(Vector2 at, float radius, Color color) =>
        DrawCircle(at, radius, color, true, -1, true);

    public void Ring(Vector2 at, float radius, Color color, float width = 1) =>
        DrawArc(at, radius, 0, Mathf.Tau, 80, color, width, true);

    public void Poly(Color color, params Vector2[] points) => DrawColoredPolygon(points, color);

    public void Diamond(Vector2 at, float r, Color color) =>
        Poly(color, at + Vector2.Up * r, at + Vector2.Right * r, at + Vector2.Down * r, at + Vector2.Left * r);

    public void Caption(Font font, Vector2 at, string text, int size, Color color, int outline = 0)
    {
        var p = (at - new Vector2(font.GetStringSize(text, fontSize: size).X / 2, 0)).Round();
        if (outline > 0)
            DrawStringOutline(font, p, text, fontSize: size, size: outline, modulate: Ink);
        DrawString(font, p, text, fontSize: size, modulate: color);
    }

    public void Wheat(Vector2 root, float angle, float scale, Color color)
    {
        Vector2 P(float x, float y) => root + new Vector2(x, -y).Rotated(angle) * scale;
        Stroke(color, 1.5f, root, P(0, 33));
        for (var i = 0; i < 5; ++i)
        {
            var y = 10 + 4 * i;
            foreach (var s in new[] { -1, 1 })
                Poly(color, P(0, y), P(4 * s, y + 2), P(6 * s, y + 8), P(s, y + 4));
        }
        Poly(color, P(0, 29), P(2, 34), P(0, 40), P(-2, 34));
    }
}
