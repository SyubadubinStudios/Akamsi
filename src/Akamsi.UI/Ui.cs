using System.Numerics;
using Raylib_cs;

namespace Akamsi.UI;

public enum ButtonStyle { Primary, Secondary, Ghost, Danger, Chip }

/// <summary>
/// Immediate-mode UI context. Call <see cref="Begin"/> once per frame, then draw widgets; each returns its interaction result.
/// Widget identity comes from a string id (hashed), so state survives across frames without retained objects.
/// </summary>
public sealed class Ui
{
    public Vector2 Mouse;
    public static bool CanvasOverride;
    public bool MouseDown, MousePressed, MouseReleased, RightPressed;
    public float Wheel;
    public int Hot, Active, Focus;
    public bool KeyboardCaptured => Focus != 0;
    public bool MouseOverUi;
    /// <summary>True when the mouse was over UI last frame or so far this frame. Use this for world input
    /// that is read before the UI is drawn (MouseOverUi alone is still false at that point).</summary>
    public bool PointerOverUi => MouseOverUi || _overUiLastFrame;
    private bool _overUiLastFrame;
    public float Time;
    public float Dt;
    /// <summary>Accessibility: shorten or drop decorative motion (set from the player's settings).</summary>
    public static bool ReduceMotion;
    private readonly Dictionary<int, float> _anim = new();

    /// <summary>Per-widget smoothed value that eases toward <paramref name="target"/> (instant under reduced motion).</summary>
    public float Anim(string key, float target, float speed = 14f) => Anim(Id(key), target, speed);

    public float Anim(int key, float target, float speed = 14f)
    {
        if (!_anim.TryGetValue(key, out float v)) v = target;
        v = ReduceMotion ? target : Fx.Approach(v, target, speed, Dt);
        _anim[key] = v;
        return v;
    }

    /// <summary>Sets an animated value immediately (e.g. to replay an intro).</summary>
    public void SetAnim(string key, float value) => _anim[Id(key)] = value;
    private int _hotThisFrame;
    private readonly Stack<Rectangle> _clips = new();
    private string? _tooltip;
    private Vector2 _tooltipPos;
    public readonly Toasts Toasts = new();

    public static int Id(string s) => s.GetHashCode() | 1;

    /// <summary>Logical canvas size (the window, or an offscreen capture target).</summary>
    public static Vector2 Canvas = new(1280, 720);

    public void Begin(float dt)
    {
        Time += dt;
        Dt = dt;
        if (!CanvasOverride) Canvas = new Vector2(Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
        Mouse = Raylib.GetMousePosition();
        MouseDown = Raylib.IsMouseButtonDown(MouseButton.Left);
        MousePressed = Raylib.IsMouseButtonPressed(MouseButton.Left);
        MouseReleased = Raylib.IsMouseButtonReleased(MouseButton.Left);
        RightPressed = Raylib.IsMouseButtonPressed(MouseButton.Right);
        Wheel = Raylib.GetMouseWheelMove();
        Hot = _hotThisFrame;
        _hotThisFrame = 0;
        _overUiLastFrame = MouseOverUi;
        MouseOverUi = false;
        _tooltip = null;
        if (MousePressed && Hot == 0) Focus = 0;
    }

    public void End()
    {
        // Clear the pressed widget only after this frame's widgets ran: a click is "released over the
        // widget that was pressed", and on the release frame MouseDown is already false.
        if (!MouseDown) Active = 0;
        if (_tooltip is not null)
        {
            var m = Theme.Measure(Theme.Body, _tooltip, 15);
            var r = new Rectangle(_tooltipPos.X + 14, _tooltipPos.Y + 18, m.X + 18, m.Y + 10);
            if (r.X + r.Width > Canvas.X) r.X = Canvas.X - r.Width - 4;
            Raylib.DrawRectangleRounded(r, 0.3f, 6, Theme.Ink);
            Theme.Text(Theme.Body, _tooltip, r.X + 9, r.Y + 5, 15, Theme.Enamel);
        }
        Toasts.Draw(Time);
    }

    public bool Hover(Rectangle r)
    {
        if (_clips.Count > 0 && !Raylib.CheckCollisionPointRec(Mouse, _clips.Peek())) return false;
        return Raylib.CheckCollisionPointRec(Mouse, r);
    }

    /// <summary>Marks a rectangle as UI so clicks don't fall through to the 3D world.</summary>
    public void Block(Rectangle r) { if (Raylib.CheckCollisionPointRec(Mouse, r)) MouseOverUi = true; }

    private bool Interact(int id, Rectangle r, out bool hover)
    {
        hover = Hover(r);
        if (hover) { _hotThisFrame = id; MouseOverUi = true; }
        if (hover && MousePressed) Active = id;
        bool clicked = hover && MouseReleased && Active == id;
        return clicked;
    }

    public void Tooltip(Rectangle r, string text)
    {
        if (Hover(r)) { _tooltip = text; _tooltipPos = Mouse; }
    }

    public void PushClip(Rectangle r)
    {
        _clips.Push(r);
        Raylib.BeginScissorMode((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height);
    }

    public void PopClip()
    {
        Raylib.EndScissorMode();
        _clips.Pop();
        if (_clips.Count > 0) { var r = _clips.Peek(); Raylib.BeginScissorMode((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height); }
    }

    // ---------------- surfaces ----------------
    public void Panel(Rectangle r, bool rim = false, Color? fill = null, float roundness = 0.06f)
    {
        Block(r);
        Raylib.DrawRectangleRounded(new Rectangle(r.X + 3, r.Y + 5, r.Width, r.Height), roundness, 8, Theme.Alpha(Theme.MalamDeep, 0.55f));
        Raylib.DrawRectangleRounded(r, roundness, 8, fill ?? Theme.Terpal);
        if (rim) Theme.BlirikRim(r, roundness);
    }

    public void Divider(float x, float y, float w) => Raylib.DrawRectangle((int)x, (int)y, (int)w, 1, Theme.Alpha(Theme.Enamel, 0.12f));

    public void Label(string text, float x, float y, float size = 17, Color? color = null, Font? font = null) =>
        Theme.Text(font ?? Theme.Body, text, x, y, size, color ?? Theme.Enamel);

    /// <summary>Small uppercase label above a group (encodes the group's subject, not decoration).</summary>
    public void Eyebrow(string text, float x, float y, Color? color = null) =>
        Theme.Text(Theme.Bold, text.ToUpperInvariant(), x, y, 12.5f, color ?? Theme.Alpha(Theme.Enamel, 0.6f));

    public float Paragraph(string text, Rectangle r, float size = 16, Color? color = null)
    {
        float y = r.Y;
        foreach (var line in Theme.Wrap(Theme.Body, text, size, r.Width))
        {
            Theme.Text(Theme.Body, line, r.X, y, size, color ?? Theme.EnamelDim);
            y += size * 1.45f * Theme.Scale;
        }
        return y - r.Y;
    }

    // ---------------- controls ----------------
    public bool Button(string id, string label, Rectangle r, ButtonStyle style = ButtonStyle.Secondary, bool enabled = true, string? icon = null)
    {
        int wid = Id(id);
        bool clicked = Interact(wid, r, out bool hover) && enabled;
        bool pressed = Active == wid && hover;
        float h = enabled ? Anim(wid, hover ? 1f : 0f, 16f) : 0f;
        float press = Anim(wid ^ 0x5A5A, pressed ? 1f : 0f, 30f);
        Color bg, fg;
        switch (style)
        {
            case ButtonStyle.Primary: bg = hover ? Theme.Mix(Theme.Trayek, Theme.Enamel, 0.25f) : Theme.Trayek; fg = Theme.Ink; break;
            case ButtonStyle.Danger: bg = hover ? Theme.Mix(Theme.Cabe, Theme.Enamel, 0.15f) : Theme.Cabe; fg = Theme.Enamel; break;
            case ButtonStyle.Ghost: bg = hover ? Theme.Alpha(Theme.Enamel, 0.08f) : Theme.Alpha(Theme.Enamel, 0f); fg = Theme.Enamel; break;
            case ButtonStyle.Chip: bg = hover ? Theme.TerpalLight : Theme.Alpha(Theme.MalamDeep, 0.6f); fg = Theme.Enamel; break;
            default: bg = hover ? Theme.TerpalLight : Theme.Alpha(Theme.Enamel, 0.1f); fg = Theme.Enamel; break;
        }
        if (!enabled) { bg = Theme.Alpha(bg, 0.35f); fg = Theme.Alpha(fg, 0.4f); }
        // micro-interaction: lift on hover, squash on press
        float grow = h * 2f - press * 2.5f;
        var drawR = new Rectangle(r.X - grow, r.Y - grow * 0.5f - h * 1.5f + press * 2f, r.Width + grow * 2, r.Height + grow);
        float round = style == ButtonStyle.Chip ? 1f : 0.3f;
        if (style == ButtonStyle.Primary && enabled)
        {
            if (h > 0.01f) Fx.Glow(drawR, Theme.Trayek, 12 * h, 0.35f * h, round);
            Raylib.DrawRectangleRounded(new Rectangle(drawR.X, drawR.Y + 3 + h * 1.5f - press * 2f, drawR.Width, drawR.Height), round, 8, Theme.TrayekDeep);
        }
        Raylib.DrawRectangleRounded(drawR, round, 8, bg);
        if (style == ButtonStyle.Primary && enabled && hover) Fx.Shine(drawR, (Time * 0.9f) % 1.6f, 0.35f);
        if (Focus == wid) Raylib.DrawRectangleRoundedLinesEx(drawR, round, 8, 2, Theme.BlirikBright);
        float size = style == ButtonStyle.Chip ? 14 : 16;
        Font f = style == ButtonStyle.Primary ? Theme.Bold : Theme.Body;
        string text = icon is null ? label : icon + "  " + label;
        Theme.TextCentered(f, text, drawR, size, fg);
        if (hover && enabled) Raylib.SetMouseCursor(MouseCursor.PointingHand);
        return clicked;
    }

    public bool Toggle(string id, string label, Rectangle r, ref bool value)
    {
        int wid = Id(id);
        bool clicked = Interact(wid, r, out bool hover);
        if (clicked) value = !value;
        var track = new Rectangle(r.X + r.Width - 44, r.Y + (r.Height - 22) / 2, 44, 22);
        Raylib.DrawRectangleRounded(track, 1f, 12, value ? Theme.Blirik : Theme.Alpha(Theme.Enamel, 0.18f));
        float knobX = value ? track.X + track.Width - 11 : track.X + 11;
        Raylib.DrawCircle((int)knobX, (int)(track.Y + 11), 8, Theme.Enamel);
        Theme.Text(Theme.Body, label, r.X, r.Y + (r.Height - 17 * Theme.Scale) / 2, 16, hover ? Theme.Enamel : Theme.EnamelDim);
        return clicked;
    }

    public bool Slider(string id, string label, Rectangle r, ref float value, float min, float max, string format = "0.00")
    {
        int wid = Id(id);
        var track = new Rectangle(r.X, r.Y + r.Height - 10, r.Width, 6);
        var hit = new Rectangle(r.X, r.Y, r.Width, r.Height);
        Interact(wid, hit, out _);
        bool changed = false;
        if (Active == wid && MouseDown)
        {
            float t = Math.Clamp((Mouse.X - track.X) / track.Width, 0, 1);
            float nv = min + (max - min) * t;
            changed = nv != value;
            value = nv;
        }
        float k = (value - min) / (max - min);
        Theme.Text(Theme.Body, label, r.X, r.Y, 14, Theme.EnamelDim);
        string v = value.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
        var vm = Theme.Measure(Theme.Mono, v, 13);
        Theme.Text(Theme.Mono, v, r.X + r.Width - vm.X, r.Y + 1, 13, Theme.Enamel);
        Raylib.DrawRectangleRounded(track, 1, 6, Theme.Alpha(Theme.Enamel, 0.15f));
        Raylib.DrawRectangleRounded(new Rectangle(track.X, track.Y, track.Width * k, track.Height), 1, 6, Theme.Blirik);
        Raylib.DrawCircle((int)(track.X + track.Width * k), (int)(track.Y + 3), Active == wid ? 9 : 7, Theme.Enamel);
        return changed;
    }

    /// <summary>Row in a list (hierarchy, file list, model picker). Returns true when clicked.</summary>
    public bool Row(string id, string text, Rectangle r, bool selected, string? trailing = null, Color? dot = null)
    {
        int wid = Id(id);
        bool clicked = Interact(wid, r, out bool hover);
        if (selected) Raylib.DrawRectangleRounded(r, 0.25f, 6, Theme.Alpha(Theme.Blirik, 0.55f));
        else if (hover) Raylib.DrawRectangleRounded(r, 0.25f, 6, Theme.Alpha(Theme.Enamel, 0.07f));
        float x = r.X + 10;
        if (dot is Color dc) { Raylib.DrawCircle((int)x + 3, (int)(r.Y + r.Height / 2), 4, dc); x += 14; }
        Theme.Text(Theme.Body, text, x, r.Y + (r.Height - 16 * Theme.Scale) / 2, 15, selected ? Theme.Enamel : Theme.Alpha(Theme.Enamel, 0.85f));
        if (trailing is not null)
        {
            var m = Theme.Measure(Theme.Mono, trailing, 12);
            Theme.Text(Theme.Mono, trailing, r.X + r.Width - m.X - 10, r.Y + (r.Height - m.Y) / 2, 12, Theme.Alpha(Theme.Enamel, 0.5f));
        }
        return clicked;
    }

    public int Tabs(string id, string[] labels, int current, Rectangle r)
    {
        float w = r.Width / labels.Length;
        for (int i = 0; i < labels.Length; i++)
        {
            var tr = new Rectangle(r.X + i * w, r.Y, w, r.Height);
            int wid = Id(id + i);
            if (Interact(wid, tr, out bool hover)) current = i;
            bool sel = i == current;
            Theme.TextCentered(sel ? Theme.Bold : Theme.Body, labels[i], tr, 15, sel ? Theme.Enamel : hover ? Theme.Enamel : Theme.EnamelDim);
            if (sel) Raylib.DrawRectangleRounded(new Rectangle(tr.X + 12, tr.Y + tr.Height - 3, tr.Width - 24, 3), 1, 4, Theme.Trayek);
        }
        return current;
    }

    // ---------------- single-line text ----------------
    private readonly Dictionary<int, int> _carets = new();

    public bool TextField(string id, ref string value, Rectangle r, string placeholder = "", bool password = false, int maxLength = 256)
    {
        int wid = Id(id);
        if (Interact(wid, r, out bool hover) || (hover && MousePressed)) Focus = wid;
        bool focused = Focus == wid;
        Raylib.DrawRectangleRounded(r, 0.25f, 6, Theme.Alpha(Theme.MalamDeep, 0.85f));
        if (focused) Theme.BlirikRim(r, 0.25f, 2);
        else if (hover) Raylib.DrawRectangleRoundedLinesEx(r, 0.25f, 6, 1, Theme.Alpha(Theme.Enamel, 0.25f));
        bool submitted = false;
        int caret = _carets.TryGetValue(wid, out int c) ? Math.Min(c, value.Length) : value.Length;
        if (focused)
        {
            int ch;
            while ((ch = Raylib.GetCharPressed()) > 0)
                if (value.Length < maxLength && ch >= 32) { value = value.Insert(caret, char.ConvertFromUtf32(ch)); caret++; }
            if (Pressed(KeyboardKey.Backspace) && caret > 0) { value = value.Remove(caret - 1, 1); caret--; }
            if (Pressed(KeyboardKey.Delete) && caret < value.Length) value = value.Remove(caret, 1);
            if (Pressed(KeyboardKey.Left)) caret = Math.Max(0, caret - 1);
            if (Pressed(KeyboardKey.Right)) caret = Math.Min(value.Length, caret + 1);
            if (Raylib.IsKeyPressed(KeyboardKey.Home)) caret = 0;
            if (Raylib.IsKeyPressed(KeyboardKey.End)) caret = value.Length;
            if (Ctrl && Raylib.IsKeyPressed(KeyboardKey.V))
            {
                string clip = (Raylib.GetClipboardText_() ?? "").Replace("\r", "").Replace("\n", " ");
                value = value.Insert(caret, clip);
                if (value.Length > maxLength) value = value[..maxLength];
                caret = Math.Min(value.Length, caret + clip.Length);
            }
            if (Ctrl && Raylib.IsKeyPressed(KeyboardKey.C)) Raylib.SetClipboardText(value);
            if (Raylib.IsKeyPressed(KeyboardKey.Enter) || Raylib.IsKeyPressed(KeyboardKey.KpEnter)) submitted = true;
            if (Raylib.IsKeyPressed(KeyboardKey.Escape)) Focus = 0;
        }
        _carets[wid] = caret;
        string shown = password ? new string('•', value.Length) : value;
        PushClip(new Rectangle(r.X + 8, r.Y, r.Width - 16, r.Height));
        float ty = r.Y + (r.Height - 16 * Theme.Scale) / 2;
        float caretX = r.X + 10 + Theme.Measure(Theme.Body, shown[..Math.Min(caret, shown.Length)], 16).X;
        float scroll = MathF.Max(0, caretX - (r.X + r.Width - 16));
        if (shown.Length == 0 && !focused) Theme.Text(Theme.Body, placeholder, r.X + 10, ty, 16, Theme.Alpha(Theme.Enamel, 0.35f));
        else Theme.Text(Theme.Body, shown, r.X + 10 - scroll, ty, 16, Theme.Enamel);
        if (focused && ((int)(Time * 2) % 2 == 0)) Raylib.DrawRectangle((int)(caretX - scroll), (int)ty, 2, (int)(17 * Theme.Scale), Theme.Trayek);
        PopClip();
        return submitted;
    }

    public static bool Ctrl => Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl);
    public static bool Shift => Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
    public static bool Pressed(KeyboardKey k) => Raylib.IsKeyPressed(k) || Raylib.IsKeyPressedRepeat(k);

    // ---------------- multi-line text ----------------
    public bool TextArea(string id, TextEditState state, Rectangle r, bool code = false, string placeholder = "", bool readOnly = false)
    {
        int wid = Id(id);
        bool hover = Hover(r);
        if (hover) { _hotThisFrame = wid; MouseOverUi = true; }
        if (hover && MousePressed) { Focus = wid; Active = wid; }
        bool focused = Focus == wid;
        Raylib.DrawRectangleRounded(r, 0.03f, 6, Theme.Alpha(Theme.MalamDeep, 0.9f));
        if (focused) Theme.BlirikRim(r, 0.03f, 2);

        Font font = code ? Theme.Mono : Theme.Body;
        float size = code ? 15 : 16;
        float lineH = size * 1.42f * Theme.Scale;
        float gutter = code ? 40 : 10;
        float charW = Theme.Measure(Theme.Mono, "M", size).X;
        var lines = state.Lines;
        bool changed = false;

        if (focused && !readOnly) changed = state.HandleKeys(code);
        else if (focused && Ctrl && Raylib.IsKeyPressed(KeyboardKey.C)) Raylib.SetClipboardText(state.Text);

        if (hover && Wheel != 0) state.ScrollY = MathF.Max(0, state.ScrollY - Wheel * lineH * 3);
        float contentH = lines.Count * lineH;
        state.ScrollY = Math.Clamp(state.ScrollY, 0, MathF.Max(0, contentH - r.Height + 16));

        // Mouse → caret
        if (hover && MousePressed && code)
        {
            int line = (int)((Mouse.Y - r.Y - 8 + state.ScrollY) / lineH);
            line = Math.Clamp(line, 0, lines.Count - 1);
            int col = (int)MathF.Round((Mouse.X - r.X - gutter) / charW);
            state.SetCaret(line, Math.Clamp(col, 0, lines[line].Length));
            state.ClearSelection();
        }
        else if (hover && MousePressed) state.Caret = state.Text.Length;

        // keep caret visible
        if (changed || state.CaretMoved)
        {
            var (cl, _) = state.CaretLineCol();
            float cy = cl * lineH;
            if (cy < state.ScrollY) state.ScrollY = cy;
            if (cy + lineH > state.ScrollY + r.Height - 16) state.ScrollY = cy + lineH - r.Height + 16;
            state.CaretMoved = false;
        }

        PushClip(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4));
        if (state.Text.Length == 0 && !focused)
            Theme.Text(Theme.Body, placeholder, r.X + gutter, r.Y + 8, 16, Theme.Alpha(Theme.Enamel, 0.35f));
        if (!code)
        {
            // Prose: soft-wrap, caret at end
            float y = r.Y + 8 - state.ScrollY;
            var wrapped = Theme.Wrap(font, state.Text, size, r.Width - 20);
            foreach (var l in wrapped) { Theme.Text(font, l, r.X + 10, y, size, Theme.Enamel); y += lineH; }
            if (focused && (int)(Time * 2) % 2 == 0 && !readOnly)
            {
                string last = wrapped.Count > 0 ? wrapped[^1] : "";
                Raylib.DrawRectangle((int)(r.X + 10 + Theme.Measure(font, last, size).X), (int)(y - lineH), 2, (int)lineH - 4, Theme.Trayek);
            }
            state.ScrollY = Math.Clamp(state.ScrollY, 0, MathF.Max(0, wrapped.Count * lineH - r.Height + 16));
        }
        else
        {
            int first = Math.Max(0, (int)(state.ScrollY / lineH));
            int lastLine = Math.Min(lines.Count - 1, first + (int)(r.Height / lineH) + 1);
            var (selA, selB) = state.SelectionRange();
            for (int i = first; i <= lastLine; i++)
            {
                float y = r.Y + 8 + i * lineH - state.ScrollY;
                string num = (i + 1).ToString();
                Theme.Text(Theme.Mono, num, r.X + gutter - 8 - Theme.Measure(Theme.Mono, num, 12).X, y + 2, 12, Theme.Alpha(Theme.Enamel, 0.3f));
                if (selA != selB)
                {
                    int ls = state.LineStart(i), le = ls + lines[i].Length;
                    int a = Math.Max(selA, ls), b = Math.Min(selB, le);
                    if (a < b || (selA <= ls && selB > le))
                        Raylib.DrawRectangle((int)(r.X + gutter + (a - ls) * charW), (int)y, (int)MathF.Max(charW * 0.5f, (b - a) * charW), (int)lineH, Theme.Alpha(Theme.Blirik, 0.5f));
                }
                CSharpHighlighter.DrawLine(lines[i], r.X + gutter, y, size, charW);
            }
            var diag = state.Diagnostics;
            foreach (var (line, col, msg) in diag)
            {
                if (line - 1 < first || line - 1 > lastLine) continue;
                float y = r.Y + 8 + (line - 1) * lineH - state.ScrollY + lineH - 3;
                float x0 = r.X + gutter + (col - 1) * charW;
                for (float x = x0; x < x0 + charW * 6; x += 4) Raylib.DrawLine((int)x, (int)y, (int)x + 2, (int)y + 2, Theme.Cabe);
                Tooltip(new Rectangle(r.X + gutter, y - lineH, r.Width, lineH), msg);
            }
            if (focused && (int)(Time * 2) % 2 == 0)
            {
                var (cl, cc) = state.CaretLineCol();
                Raylib.DrawRectangle((int)(r.X + gutter + cc * charW), (int)(r.Y + 8 + cl * lineH - state.ScrollY), 2, (int)lineH - 2, Theme.Trayek);
            }
        }
        PopClip();
        return changed;
    }

    // ---------------- signature element: route board ----------------
    /// <summary>
    /// "Papan trayek" card: an angkot route board. The code (e.g. KC) and the route line (real places in the game)
    /// carry the game's identity; the board's yellow is the platform's primary-action color.
    /// </summary>
    public bool RouteBoard(string id, Rectangle r, string code, string title, string route, string footer, bool selected, bool enabled = true)
    {
        int wid = Id(id);
        bool clicked = Interact(wid, r, out bool hover) && enabled;
        float lift = hover && enabled ? -4 : 0;
        var b = new Rectangle(r.X, r.Y + lift, r.Width, r.Height);
        Raylib.DrawRectangleRounded(new Rectangle(b.X + 4, b.Y + 7, b.Width, b.Height), 0.08f, 8, Theme.Alpha(Theme.MalamDeep, 0.6f));
        Color board = enabled ? Theme.Trayek : Theme.Mix(Theme.Trayek, Theme.Terpal, 0.65f);
        Raylib.DrawRectangleRounded(b, 0.08f, 8, board);
        // painted inner border, like hand-lettered signage
        var inner = new Rectangle(b.X + 7, b.Y + 7, b.Width - 14, b.Height - 14);
        Raylib.DrawRectangleRoundedLinesEx(inner, 0.07f, 8, 2, Theme.Alpha(Theme.Ink, 0.75f));
        // route code block
        var codeBox = new Rectangle(inner.X + 8, inner.Y + 8, 72, 58);
        Raylib.DrawRectangleRounded(codeBox, 0.15f, 6, Theme.Ink);
        Theme.TextCentered(Theme.Display, code, codeBox, 38, board);
        Theme.Text(Theme.Display, title.ToUpperInvariant(), codeBox.X + codeBox.Width + 12, codeBox.Y + 2, 30, Theme.Ink);
        foreach (var (line, i) in Theme.Wrap(Theme.Bold, route, 14, inner.Width - codeBox.Width - 30).Take(2).Select((l, i) => (l, i)))
            Theme.Text(Theme.Bold, line, codeBox.X + codeBox.Width + 12, codeBox.Y + 40 + i * 18, 14, Theme.Alpha(Theme.Ink, 0.8f));
        Raylib.DrawRectangle((int)inner.X + 8, (int)(inner.Y + inner.Height - 34), (int)inner.Width - 16, 2, Theme.Alpha(Theme.Ink, 0.35f));
        Theme.Text(Theme.Body, footer, inner.X + 10, inner.Y + inner.Height - 26, 14, Theme.Alpha(Theme.Ink, 0.85f));
        if (selected) Theme.BlirikRim(new Rectangle(b.X - 5, b.Y - 5, b.Width + 10, b.Height + 10), 0.09f, 4);
        if (hover && enabled) Raylib.SetMouseCursor(MouseCursor.PointingHand);
        return clicked;
    }

    /// <summary>The green "AI" chip shown next to every AI-controlled participant.</summary>
    public static void AiChip(float x, float y, float scale = 1f)
    {
        var r = new Rectangle(x, y, 26 * scale, 16 * scale);
        Raylib.DrawRectangleRounded(r, 1, 6, Theme.Blirik);
        Theme.TextCentered(Theme.Bold, "AI", r, 11 * scale, Theme.Enamel);
    }

    /// <summary>Speech bubble anchored at a screen point (above a character's head).</summary>
    public static void SpeechBubble(Vector2 anchor, string text, float alpha = 1f, string? speaker = null, bool ai = false)
    {
        float size = 15;
        var lines = Theme.Wrap(Theme.Body, text, size, 260);
        float w = lines.Max(l => Theme.Measure(Theme.Body, l, size).X) + 24;
        if (speaker is not null) w = MathF.Max(w, Theme.Measure(Theme.Bold, speaker, 12).X + (ai ? 60 : 24));
        float lh = size * 1.35f * Theme.Scale;
        float h = lines.Count * lh + 16 + (speaker is null ? 0 : 16);
        var r = new Rectangle(anchor.X - w / 2, anchor.Y - h - 12, w, h);
        Raylib.DrawRectangleRounded(r, 0.25f, 8, Theme.Alpha(Theme.Enamel, 0.96f * alpha));
        Raylib.DrawTriangle(new Vector2(anchor.X - 8, r.Y + h - 1), new Vector2(anchor.X, anchor.Y - 2), new Vector2(anchor.X + 8, r.Y + h - 1), Theme.Alpha(Theme.Enamel, 0.96f * alpha));
        float y = r.Y + 8;
        if (speaker is not null)
        {
            Theme.Text(Theme.Bold, speaker.ToUpperInvariant(), r.X + 12, y, 11.5f, Theme.Alpha(Theme.Blirik, alpha));
            if (ai) AiChip(r.X + 18 + Theme.Measure(Theme.Bold, speaker.ToUpperInvariant(), 11.5f).X, y - 1, 0.8f);
            y += 16;
        }
        foreach (var l in lines) { Theme.Text(Theme.Body, l, r.X + 12, y, size, Theme.Alpha(Theme.Ink, alpha)); y += lh; }
    }
}

/// <summary>Short notifications stacked bottom-center ("Permainan tersimpan").</summary>
public sealed class Toasts
{
    private readonly List<(string Text, float Until, Color Accent)> _items = [];
    private float _now;

    /// <summary>Most toasts on screen at once; older ones give way.</summary>
    public const int MaxVisible = 4;

    public void Show(string text, float seconds = 2.8f, Color? accent = null)
    {
        // a repeat of the newest toast just refreshes it instead of stacking a duplicate
        if (_items.Count > 0 && _items[^1].Text == text) { _items[^1] = (text, _now + seconds, accent ?? Theme.Blirik); return; }
        _items.Add((text, _now + seconds, accent ?? Theme.Blirik));
        if (_items.Count > MaxVisible) _items.RemoveRange(0, _items.Count - MaxVisible);
    }

    public void Clear() => _items.Clear();

    public void Draw(float time)
    {
        _now = time;
        _items.RemoveAll(i => i.Until < time);
        float y = Ui.Canvas.Y - 70;
        for (int i = _items.Count - 1; i >= 0; i--)
        {
            var (text, until, accent) = _items[i];
            float a = Math.Clamp((until - time) * 3, 0, 1);
            var m = Theme.Measure(Theme.Bold, text, 16);
            var r = new Rectangle((Ui.Canvas.X - m.X) / 2 - 22, y - m.Y - 14, m.X + 44, m.Y + 18);
            Raylib.DrawRectangleRounded(r, 1, 10, Theme.Alpha(Theme.Ink, 0.92f * a));
            Raylib.DrawCircle((int)r.X + 14, (int)(r.Y + r.Height / 2), 4, Theme.Alpha(accent, a));
            Theme.Text(Theme.Bold, text, r.X + 26, r.Y + 9, 16, Theme.Alpha(Theme.Enamel, a));
            y -= r.Height + 8;
        }
    }
}
