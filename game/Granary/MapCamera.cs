using Godot;

namespace Nolan.Game.Granary;

/// <summary>地形和标记共用世界坐标。面板只遮挡视野，开合时不参与镜头的边界计算。</summary>
internal sealed class MapCamera
{
    private const float InitialZoom = 1.25f;
    private const string SettingsPath = "user://white-elm-map.cfg";
    private readonly Control _map, _terrain, _pin;
    private readonly Vector2 _city;
    private readonly HashSet<Key> _held = [];
    private readonly bool _checking;
    private Vector2 _center = new(.5f, .5f);
    private Vector2? _drag, _cursor;
    private float _zoom = InitialZoom;
    public bool EdgePan { get; private set; } = true;

    public MapCamera(Control map, Control terrain, Control pin, Vector2 city, bool checking)
    {
        _map = map;
        _terrain = terrain;
        _pin = pin;
        _city = city;
        _checking = checking;
        if (!checking && Godot.FileAccess.FileExists(SettingsPath))
        {
            using var settings = new ConfigFile();
            if (settings.Load(SettingsPath) == Error.Ok)
                EdgePan = settings.GetValue("map", "edge_pan", true).AsBool();
        }
        map.Resized += Place;
        map.GetWindow().FocusExited += Stop;
        map.GetWindow().MouseExited += () => { _cursor = _drag = null; };
        Place();
    }

    public void ToggleEdges()
    {
        EdgePan = !EdgePan;
        if (_checking)
            return;
        using var settings = new ConfigFile();
        settings.SetValue("map", "edge_pan", EdgePan);
        if (settings.Save(SettingsPath) != Error.Ok)
            GD.PushWarning("地图偏好本次生效，未能写入本机。");
    }

    public void Stop()
    {
        _held.Clear();
        _cursor = _drag = null;
    }

    public void Reset()
    {
        Stop();
        _center = new(.5f, .5f);
        _zoom = InitialZoom;
        Place();
    }

    private void Place()
    {
        var size = _map.Size;
        if (size.X <= 0 || size.Y <= 0)
            return;
        var margin = Vector2.One * (.5f / _zoom);
        _center = _center.Clamp(margin, Vector2.One - margin);
        _terrain.Scale = Vector2.One * _zoom;
        _terrain.Position = size * (.5f * Vector2.One - _center * _zoom);
        _pin.Position = _terrain.Position + _city * size * _zoom - new Vector2(80, 66);
    }

    public void Zoom(float factor, Vector2? pointer = null)
    {
        var next = Mathf.Clamp(_zoom * factor, 1, 2.8f);
        if (pointer.HasValue)
        {
            var offset = (pointer.Value - _map.GlobalPosition) / _map.Size - Vector2.One * .5f;
            _center += offset * (1 / _zoom - 1 / next);
        }
        _zoom = next;
        Place();
    }

    private void Pan(Vector2 pixels)
    {
        _center += pixels / (_map.Size * _zoom);
        Place();
    }

    private bool OverMap()
    {
        var hit = _map.GetViewport().GuiGetHoveredControl();
        return hit == _map || hit == _pin;
    }

    public bool Handle(InputEvent input)
    {
        if (input is InputEventKey key)
        {
            var code = key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode;
            if (code is not (Key.W or Key.A or Key.S or Key.D))
                return false;
            if (!key.Pressed)
                _held.Remove(code);
            else if (!key.Echo && !key.CtrlPressed && !key.AltPressed && !key.MetaPressed)
                _held.Add(code);
            return true;
        }
        if (input is InputEventMouseMotion motion)
        {
            _cursor = motion.Position;
            if (_drag is not { } start)
                return false;
            Pan(start - motion.Position);
            _drag = motion.Position;
            return true;
        }
        if (input is not InputEventMouseButton button)
            return false;
        if (!button.Pressed && button.ButtonIndex == MouseButton.Middle && _drag != null)
        {
            _drag = null;
            return true;
        }
        if (!button.Pressed || !OverMap())
            return false;
        switch (button.ButtonIndex)
        {
            case MouseButton.Middle: _drag = button.Position; break;
            case MouseButton.WheelUp: Zoom(1.15f, button.Position); break;
            case MouseButton.WheelDown: Zoom(1 / 1.15f, button.Position); break;
            default: return false;
        }
        return true;
    }

    public void Move(double delta)
    {
        if (_drag != null)
            return;
        int Held(Key k) => _held.Contains(k) ? 1 : 0;
        var direction = new Vector2(Held(Key.D) - Held(Key.A), Held(Key.S) - Held(Key.W));
        if (EdgePan && _cursor is { } cursor)
        {
            // 地图边沿与窗口上下的留白都可以推动镜头，避开工具栏按钮和两侧面板。
            var bounds = _map.GetGlobalRect();
            var window = _map.GetViewportRect();
            if (OverMap())
            {
                const int edge = 11;
                direction.X += cursor.X < bounds.Position.X + edge ? -1 : cursor.X > bounds.End.X - edge ? 1 : 0;
                direction.Y += cursor.Y < bounds.Position.Y + edge ? -1 : cursor.Y > bounds.End.Y - edge ? 1 : 0;
            }
            else if (window.HasPoint(cursor))
                direction.Y += cursor.Y < 6 ? -1 : cursor.Y > window.End.Y - 6 ? 1 : 0;
        }
        if (direction != Vector2.Zero)
            Pan(direction.Normalized() * (float)Math.Min(delta, .05) * 475);
    }
}
