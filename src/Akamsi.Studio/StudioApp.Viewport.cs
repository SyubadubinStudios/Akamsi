using System.Numerics;
using Akamsi.Core;
using Akamsi.Engine.Scene;
using Akamsi.UI;
using Raylib_cs;
using Transform = Akamsi.Engine.Transform;

namespace Akamsi.Studio;

public sealed partial class StudioApp
{
    private bool _dragging;
    private Vector3 _dragOffset;
    private float _dragStartX, _dragStartYaw;
    private Vector3? _pathStart;
    private Vector3? _groundHit;

    private bool MouseInViewport => Raylib.CheckCollisionPointRec(_ui.Mouse, _viewRect) && !_ui.PointerOverUi;

    private void UpdateViewport(float dt)
    {
        // ---- camera: RMB orbit, MMB pan, wheel zoom, WASD fly while RMB held
        bool inView = MouseInViewport;
        var md = Raylib.GetMouseDelta();
        if (inView || Raylib.IsMouseButtonDown(MouseButton.Right) || Raylib.IsMouseButtonDown(MouseButton.Middle))
        {
            if (Raylib.IsMouseButtonDown(MouseButton.Right)) _cam.Rotate(-md.X * 0.006f, md.Y * 0.005f);
            Vector3 fwd = new(MathF.Sin(_cam.Yaw), 0, MathF.Cos(_cam.Yaw));
            Vector3 right = new(-MathF.Cos(_cam.Yaw), 0, MathF.Sin(_cam.Yaw));
            if (Raylib.IsMouseButtonDown(MouseButton.Middle))
                _pivot += (-right * md.X + fwd * md.Y) * (_cam.Distance * 0.0022f);
            if (inView && _ui.Wheel != 0) _cam.Distance = Math.Clamp(_cam.Distance * (1 - _ui.Wheel * 0.1f), 3f, 140f);
            if (Raylib.IsMouseButtonDown(MouseButton.Right) && !_ui.KeyboardCaptured)
            {
                float speed = (Ui.Shift ? 40 : 16) * dt;
                if (Raylib.IsKeyDown(KeyboardKey.W)) _pivot += fwd * speed;
                if (Raylib.IsKeyDown(KeyboardKey.S)) _pivot -= fwd * speed;
                if (Raylib.IsKeyDown(KeyboardKey.D)) _pivot -= right * speed;
                if (Raylib.IsKeyDown(KeyboardKey.A)) _pivot += right * speed;
            }
        }
        float limit = (_scene.Doc.Terrain.Size - 1) * _scene.Doc.Terrain.CellSize * 0.5f;
        _pivot = Vector3.Clamp(_pivot, new Vector3(-limit, -10, -limit), new Vector3(limit, 40, limit));
        _pivot.Y = _scene.Terrain.HeightAt(_pivot.X, _pivot.Z);
        _cam.Target = _pivot;
        Vector3 back = new(-MathF.Sin(_cam.Yaw) * MathF.Cos(_cam.Pitch), MathF.Sin(_cam.Pitch), -MathF.Cos(_cam.Yaw) * MathF.Cos(_cam.Pitch));
        _cam.Position = _pivot + back * _cam.Distance;
        float minY = _scene.Terrain.HeightAt(_cam.Position.X, _cam.Position.Z) + 1f;
        if (_cam.Position.Y < minY) _cam.Position = _cam.Position with { Y = minY };

        // ---- picking
        _groundHit = null;
        _hovered = -1;
        if (!inView && !_dragging) return;
        var ray = _renderer.ScreenRay(_ui.Mouse, _viewRect);
        if (_scene.Terrain.Raycast(ray.Position, ray.Direction, 600, out var hit)) _groundHit = hit;
        if (inView && !_dragging) _hovered = PickObject(ray);

        bool lmbPressed = inView && Raylib.IsMouseButtonPressed(MouseButton.Left);
        bool lmbDown = Raylib.IsMouseButtonDown(MouseButton.Left);
        switch (_tool)
        {
            case Tool.Place when _placePrefab is not null:
                if (lmbPressed && _groundHit is { } gp)
                {
                    _scene.Checkpoint();
                    var o = _scene.Doc.Add(_placePrefab, Snap(gp) with { Y = 0 }, _cam.Yaw + MathF.PI);
                    if (_placePrefab == "npc") o.Dialogue = Loc.Current == Language.Indonesian ? "Halo, Akamsi!|Mampir dulu, ngopi." : "Hello, Akamsi!|Stop by for coffee.";
                    _scene.Rebuild();
                    _selected = o.Id;
                    if (!Ui.Shift) { _tool = Tool.Select; _placePrefab = null; }
                }
                break;
            case Tool.Path:
                if (lmbPressed && _groundHit is { } ps) _pathStart = ps;
                if (_pathStart is { } start && !lmbDown)
                {
                    if (_groundHit is { } pe && Vector3.Distance(start, pe) > 1.5f)
                    {
                        _scene.Checkpoint();
                        _scene.Doc.Terrain.Paths.Add(new TerrainPaint { From = start with { Y = 0 }, To = pe with { Y = 0 }, Width = Ui.Shift ? 2 : 4, Kind = Ui.Shift ? "dirt" : "road" });
                        _scene.Rebuild();
                    }
                    _pathStart = null;
                }
                break;
            default:
                if (lmbPressed)
                {
                    _selected = _hovered;
                    LoadInspector();
                    if (_selected >= 0 && _tool is Tool.Move or Tool.Rotate && _scene.Doc.Find(_selected) is { } so)
                    {
                        _dragging = true;
                        _scene.Checkpoint();
                        _dragOffset = _groundHit is { } g0 ? so.Position with { Y = 0 } - g0 with { Y = 0 } : Vector3.Zero;
                        _dragStartX = _ui.Mouse.X;
                        _dragStartYaw = so.Yaw;
                    }
                }
                if (_dragging && _scene.Doc.Find(_selected) is { } d)
                {
                    if (_tool == Tool.Move && _groundHit is { } g)
                    {
                        var p = Snap(g with { Y = 0 } + _dragOffset);
                        d.Position = new Vector3(Math.Clamp(p.X, -limit + 2, limit - 2), d.Position.Y, Math.Clamp(p.Z, -limit + 2, limit - 2));
                    }
                    else if (_tool == Tool.Rotate)
                    {
                        float yaw = _dragStartYaw + (_ui.Mouse.X - _dragStartX) * 0.015f;
                        if (Ui.Ctrl) yaw = MathF.Round(yaw / (MathF.PI / 8)) * (MathF.PI / 8);
                        d.Yaw = yaw;
                    }
                    if (_scene.ById.TryGetValue(d.Id, out var e) && _scene.World.IsAlive(e))
                    {
                        ref var t = ref _scene.World.Get<Transform>(e);
                        t.Position = _scene.WorldPosition(d);
                        t.SetYaw(d.Yaw);
                    }
                    if (!lmbDown) { _dragging = false; _scene.Rebuild(); LoadInspector(); }
                }
                break;
        }
    }

    private static Vector3 Snap(Vector3 p) => Ui.Ctrl ? new Vector3(MathF.Round(p.X), p.Y, MathF.Round(p.Z)) : p;

    private int PickObject(Ray ray)
    {
        int best = -1;
        float bestDist = float.MaxValue;
        foreach (var o in _scene.Doc.Objects)
        {
            var def = PrefabCatalog.Get(o.Prefab);
            if (def is null) continue;
            bool character = o.Prefab is "npc" or "ai_bot";
            float r = character ? 0.9f : MathF.Max(0.6f, MathF.Max(def.Collider.X, def.Collider.Z) * 0.9f) * o.Scale;
            float h = character ? 0.9f : MathF.Max(0.4f, def.Collider.Y * 0.5f) * o.Scale;
            var c = _scene.WorldPosition(o) + new Vector3(0, h, 0);
            var col = Raylib.GetRayCollisionSphere(ray, c, r);
            if (col.Hit && col.Distance < bestDist) { bestDist = col.Distance; best = o.Id; }
        }
        return best;
    }

    private void DrawViewportOverlay()
    {
        var v = _viewRect;
        Raylib.DrawRectangleLinesEx(v, 1, Theme.Alpha(Theme.Enamel, 0.08f));

        // hovered / selected labels
        void Tag(SceneObject o, bool strong)
        {
            var wp = _scene.WorldPosition(o) + new Vector3(0, 2.6f * MathF.Max(0.6f, o.Scale), 0);
            if (!_renderer.IsInFront(wp)) return;
            var sp = _renderer.WorldToScreen(wp, v);
            if (!Raylib.CheckCollisionPointRec(sp, v)) return;
            string label = $"#{o.Id}  {_scene.DisplayName(o)}";
            var m = Theme.Measure(Theme.Bold, label, 13);
            var r = new Rectangle(sp.X - m.X / 2 - 10, sp.Y - 14, m.X + 20, 26);
            Raylib.DrawRectangleRounded(r, 0.5f, 6, strong ? Theme.Trayek : Theme.Alpha(Theme.MalamDeep, 0.85f));
            Theme.Text(Theme.Bold, label, r.X + 10, r.Y + 6, 13, strong ? Theme.Ink : Theme.Enamel);
        }
        if (_scene.Doc.Find(_hovered) is { } ho && _hovered != _selected) Tag(ho, false);
        if (_scene.Doc.Find(_selected) is { } so) Tag(so, true);

        // place preview / path preview
        if (_groundHit is { } g)
        {
            var gs = _renderer.WorldToScreen(g, v);
            if (_tool == Tool.Place && _placePrefab is not null)
            {
                Raylib.DrawCircleLinesV(gs, 14, Theme.Trayek);
                Raylib.DrawCircleV(gs, 3, Theme.Trayek);
                string label = PrefabCatalog.Get(_placePrefab)?.Name ?? _placePrefab;
                Theme.Text(Theme.Bold, label, gs.X + 18, gs.Y - 8, 14, Theme.Trayek);
            }
            if (_tool == Tool.Path && _pathStart is { } ps)
            {
                var a = _renderer.WorldToScreen(ps, v);
                Raylib.DrawLineEx(a, gs, 4, Theme.Alpha(Theme.Trayek, 0.85f));
                Raylib.DrawCircleV(a, 6, Theme.Trayek);
                Raylib.DrawCircleV(gs, 6, Theme.Trayek);
            }
        }

        // tool hint chip (bottom-left of viewport)
        string hint = _tool switch
        {
            Tool.Place => Loc.T("studio.hint.place"),
            Tool.Path => Loc.T("studio.hint.path"),
            Tool.Move => Loc.T("studio.hint.move"),
            Tool.Rotate => Loc.T("studio.hint.rotate"),
            _ => Loc.T("studio.hint.select"),
        };
        var hm = Theme.Measure(Theme.Body, hint, 13);
        var hr = new Rectangle(v.X + 14, v.Y + v.Height - 40, hm.X + 24, 28);
        Raylib.DrawRectangleRounded(hr, 0.5f, 6, Theme.Alpha(Theme.MalamDeep, 0.82f));
        Theme.Text(Theme.Body, hint, hr.X + 12, hr.Y + 7, 13, Theme.Alpha(Theme.Enamel, 0.85f));

        // generating indicator in the viewport, so the creator sees it from any tab
        if (_promptTask is not null)
        {
            string g2 = Loc.T("studio.prompt.thinking", _activeModel);
            var gm = Theme.Measure(Theme.Bold, g2, 14);
            var gr = new Rectangle(v.X + v.Width - gm.X - 60, v.Y + 14, gm.X + 46, 32);
            Raylib.DrawRectangleRounded(gr, 0.5f, 6, Theme.Trayek);
            float t = _ui.Time * 6;
            for (int i = 0; i < 3; i++) Raylib.DrawCircleV(new Vector2(gr.X + 14 + i * 7, gr.Y + 16 + MathF.Sin(t + i) * 3), 2.5f, Theme.Ink);
            Theme.Text(Theme.Bold, g2, gr.X + 36, gr.Y + 8, 14, Theme.Ink);
        }
    }
}
