using System.Numerics;
using Akamsi.Client.Audio;
using Akamsi.Core;
using Akamsi.Gameplay;
using Akamsi.Games;
using Akamsi.UI;
using Raylib_cs;

namespace Akamsi.Player;

/// <summary>
/// The launcher shell, "Terminal Kampung":
/// full-bleed key art with Ken Burns drift and per-game particles, a top route bar, the rolling destination
/// blind (rol trayek) that rolls the selected game's title into place, route stops lit in sequence, a springy
/// key-art tile strip, the "angkot lewat" wipe between screens and the route-stop pause menu.
/// </summary>
public sealed partial class PlayerApp
{
    private const float NavH = 84;
    private readonly LauncherArt _art = new();
    private readonly ParticleField _particles = new(110);
    private int _artCur = -1, _artPrev = -1;
    private float _artFade = 1, _selChangedAt, _blindPos, _blindVel, _stripScroll;
    private Vector2 _parallax;

    // ---- "angkot lewat" wipe -------------------------------------------------------------------------
    private float _wipeT = -1;
    private Action? _wipeAction;
    private string _wipeCode = "", _wipeTitle = "";
    private const float WipeSeconds = 0.95f;

    /// <summary>Runs <paramref name="act"/> behind a passing route band (instantly in automation or reduced motion).</summary>
    private void Go(Action act, string? code = null, string? title = null)
    {
        if (_wipeT >= 0) return;
        if (_opts.Automated || _reduceMotion) { act(); return; }
        _wipeT = 0;
        _wipeAction = act;
        _wipeCode = code ?? "AK";
        _wipeTitle = title ?? "AKAMSI";
        AudioEngine.Play(SoundIds.UiClick, 0.35f);
    }

    private void Go(Screen s, string? title = null) => Go(() => _screen = s, "AK", title ?? "AKAMSI");

    private void UpdateWipe(float dt)
    {
        if (_wipeT < 0) return;
        float before = _wipeT;
        _wipeT += dt / WipeSeconds;
        if (before < 0.5f && _wipeT >= 0.5f) { var a = _wipeAction; _wipeAction = null; a?.Invoke(); }
        if (_wipeT >= 1) _wipeT = -1;
    }

    private void DrawWipe(Rectangle full)
    {
        if (_wipeT < 0) return;
        _ui.Block(full);
        float W = full.Width, H = full.Height, skew = H * 0.32f;
        float lead, trail;
        if (_wipeT < 0.5f) { lead = -skew + (W + skew * 2) * Fx.EaseInOutCubic(_wipeT / 0.5f); trail = -skew * 2; }
        else { lead = W + skew * 2; trail = -skew + (W + skew * 2) * Fx.EaseInOutCubic((_wipeT - 0.5f) / 0.5f); }
        // speed streaks ahead of the band
        for (int i = 0; i < 7; i++)
        {
            float y = H * (0.12f + i * 0.13f);
            float len = 80 + (i * 37 % 90);
            float x = lead + skew * (1 - y / H) + 18 + (i * 53 % 40);
            Raylib.DrawRectangle((int)x, (int)y, (int)len, 2, Theme.Alpha(Theme.Enamel, 0.35f));
        }
        Fx.SlantBand(lead - 2, lead + 16, 0, H, skew, Theme.BlirikBright);
        Fx.SlantBand(trail, lead, 0, H, skew, Theme.Trayek);
        // angkot body stripes
        Fx.SlantBand(trail, lead, H * 0.70f, H * 0.715f, skew * 0.015f, Theme.Ink);
        Fx.SlantBand(trail, lead, H * 0.735f, H * 0.745f, skew * 0.01f, Theme.Cabe);
        Fx.SlantBand(trail - 14, trail, 0, H, skew, Theme.Ink);
        // painted route on the side of the passing angkot
        int sx = (int)MathF.Max(0, MathF.Min(trail, trail + skew)), ex = (int)MathF.Min(W, MathF.Max(lead, lead + skew));
        if (ex - sx > 4)
        {
            Raylib.BeginScissorMode(sx, 0, ex - sx, (int)H);
            float size = MathF.Min(120, H * 0.13f);
            var m = Theme.Measure(Theme.Display, _wipeTitle, size);
            float codeW = size * 1.25f, total = codeW + 28 + m.X;
            float x0 = (W - total) / 2, y0 = H * 0.5f - size * 0.62f;
            var chip = new Rectangle(x0, y0, codeW, size * 1.1f);
            Raylib.DrawRectangleRounded(chip, 0.12f, 6, Theme.Ink);
            Theme.TextCentered(Theme.Display, _wipeCode, chip, size * 0.72f, Theme.Trayek);
            Theme.Text(Theme.Display, _wipeTitle, x0 + codeW + 28, y0 - size * 0.06f, size, Theme.Ink);
            Raylib.EndScissorMode();
        }
    }

    // ---- shell ---------------------------------------------------------------------------------------
    private void DrawShell(Rectangle full, float dt)
    {
        DrawKeyArt(full, dt, _screen == Screen.Home ? 0f : _screen == Screen.Credits ? 0.82f : 0.6f);
        DrawNav(full);
        var content = new Rectangle(72, NavH + 36, full.Width - 144, full.Height - NavH - 80);
        float enter = _ui.Anim("screen-enter-" + (int)_screen, 1f, 9f);
        // content glides in from the right after a screen change (visual offset only, settles in ~0.3 s)
        float slide = (1 - Fx.EaseOutCubic(enter)) * 36;
        Rlgl.PushMatrix();
        Rlgl.Translatef(slide, 0, 0);
        switch (_screen)
        {
            case Screen.Home: DrawHome(content); break;
            case Screen.Discover: DrawDiscover(content); break;
            case Screen.Setup: DrawSetup(content); break;
            case Screen.Connect: DrawConnect(content); break;
            case Screen.Settings: DrawSettings(content); break;
            case Screen.Credits: DrawCredits(full, dt); break;
        }
        Rlgl.PopMatrix();
        if (_lastScreen != _screen) { _ui.SetAnim("screen-enter-" + (int)_screen, 0f); _lastScreen = _screen; }
        if (_screen != Screen.Credits)
        {
            // dark band so scrolled content never runs under the credit line
            Raylib.DrawRectangleGradientV(0, (int)full.Height - 92, (int)full.Width, 44, Theme.Alpha(Theme.MalamDeep, 0f), Theme.Alpha(Theme.MalamDeep, 0.96f));
            Raylib.DrawRectangle(0, (int)full.Height - 48, (int)full.Width, 48, Theme.Alpha(Theme.MalamDeep, 0.96f));
            Theme.Text(Theme.Body, AkamsiInfo.CreatedBy + $"  ·  Game Designer: Raihanna Feyza Jasmine  ·  v{AkamsiInfo.Version}", 72, full.Height - 32, 12.5f, Theme.Alpha(Theme.Enamel, 0.5f));
        }
    }

    private Screen _lastScreen = Screen.Home;

    private void DrawKeyArt(Rectangle full, float dt, float dim)
    {
        int sel = Math.Clamp(_selected, 0, Games.Count - 1);
        if (sel != _artCur)
        {
            _artPrev = _artCur;
            _artCur = sel;
            _artFade = _artPrev < 0 ? 1 : 0;
            _selChangedAt = _ui.Time;
            _art.TryGet(Games[sel].Info.Id, out _, out var acc);
            _particles.Style = LauncherArt.StyleFor(Games[sel].Info.Id);
            _particles.Tint = acc;
            _particles.Reset(full);
        }
        _artFade = _reduceMotion ? 1 : MathF.Min(1, _artFade + dt / 0.7f);
        var mouse = _ui.Mouse;
        var targetPar = new Vector2(mouse.X / MathF.Max(1, full.Width) - 0.5f, mouse.Y / MathF.Max(1, full.Height) - 0.5f);
        _parallax = _reduceMotion ? Vector2.Zero : Vector2.Lerp(_parallax, targetPar, 1 - MathF.Exp(-3 * dt));
        float t = _reduceMotion ? 0 : _ui.Time;
        void Layer(int idx, float alpha, float age)
        {
            if (idx < 0 || !_art.TryGet(Games[idx].Info.Id, out var tex, out _)) return;
            bool playable = Games[idx].Playable;
            float zoom = 1.07f + 0.035f * MathF.Sin(t * 0.06f) + (1 - Fx.EaseOutCubic(age)) * 0.05f;
            var pan = new Vector2(0.35f * MathF.Sin(t * 0.045f) + _parallax.X * 0.5f, 0.25f * MathF.Cos(t * 0.05f) + _parallax.Y * 0.4f);
            var tint = playable ? Color.White : new Color(170, 176, 190, 255);
            Fx.Cover(tex, full, zoom, pan, Theme.Alpha(tint, alpha));
        }
        bool any = _art.TryGet(Games[sel].Info.Id, out _, out var accent);
        if (!any)
        {
            EnsureBackdrop();
            _backdrop!.Draw(full, dt, postProcess: true, hud: false);
        }
        else
        {
            Raylib.DrawRectangleRec(full, Theme.MalamDeep);
            if (_artFade < 1) Layer(_artPrev, 1, 1);
            Layer(_artCur, Fx.EaseOutCubic(_artFade), _artFade);
        }
        // legibility washes: night board on the left and bottom, a soft band under the route bar
        Raylib.DrawRectangleGradientH(0, 0, (int)(full.Width * 0.66f), (int)full.Height, Theme.Alpha(Theme.MalamDeep, 0.93f), Theme.Alpha(Theme.MalamDeep, 0f));
        Raylib.DrawRectangleGradientV(0, (int)(full.Height * 0.5f), (int)full.Width, (int)(full.Height * 0.5f), Theme.Alpha(Theme.MalamDeep, 0f), Theme.Alpha(Theme.MalamDeep, 0.95f));
        Raylib.DrawRectangleGradientV(0, 0, (int)full.Width, (int)NavH + 40, Theme.Alpha(Theme.MalamDeep, 0.85f), Theme.Alpha(Theme.MalamDeep, 0f));
        Fx.Vignette(full, 0.55f, Theme.MalamDeep);
        // accent bloom from the subject side
        Raylib.DrawCircleGradient((int)(full.Width * 0.78f), (int)(full.Height * 0.42f), full.Height * 0.55f, Theme.Alpha(accent, 0.07f), Theme.Alpha(accent, 0f));
        _particles.Update(full, dt, new Vector2(_parallax.X * -20, 0));
        _particles.Draw(_screen == Screen.Home ? 1f : 0.5f);
        if (dim > 0) Raylib.DrawRectangleRec(full, Theme.Alpha(Theme.MalamDeep, dim * 0.75f));
    }

    private void DrawNav(Rectangle full)
    {
        _ui.Block(new Rectangle(0, 0, full.Width, NavH));
        Theme.Text(Theme.Display, "AKAMSI", 56, 20, 42, Theme.Trayek);
        Theme.Text(Theme.Bold, "ANAK KAMPUNG SINI", 58, 66, 9.5f, Theme.Alpha(Theme.Enamel, 0.6f));
        (Screen S, string Key)[] items =
        [
            (Screen.Home, "menu.play"), (Screen.Discover, "menu.discover"), ((Screen)(-1), "menu.studio"),
            (Screen.Settings, "menu.settings"), (Screen.Credits, "menu.credits"),
        ];
        float x = 268, y = 30;
        float activeX = -1, activeW = 0;
        foreach (var (s, key) in items)
        {
            string label = Loc.T(key).ToUpperInvariant();
            var m = Theme.Measure(Theme.Bold, label, 14);
            var r = new Rectangle(x - 14, y - 10, m.X + 28, 40);
            bool active = _screen == s || (s == Screen.Home && _screen is Screen.Setup or Screen.Connect);
            bool hover = _ui.Hover(r);
            float h = _ui.Anim("nav-h-" + key, hover || active ? 1 : 0, 14);
            if (_ui.Button("nav" + key, "", r, ButtonStyle.Ghost))
            {
                AudioEngine.Play(SoundIds.UiClick, 0.45f);
                if ((int)s == -1) LaunchStudio();
                else if (_screen != s)
                {
                    if (s == Screen.Settings) _settingsReturn = Screen.Home;
                    if (s == Screen.Credits) _credits.Reset();
                    if (s == Screen.Discover) LoadCreatorScenes();
                    Go(s, Loc.T(key).ToUpperInvariant());
                }
            }
            Theme.Text(Theme.Bold, label, x, y - h * 1.5f, 14, Theme.Mix(Theme.Alpha(Theme.Enamel, 0.62f), Theme.Enamel, h));
            if (active) { activeX = x; activeW = m.X; }
            x += m.X + 40;
        }
        // sliding route indicator: a yellow bar with a moving "angkot" dot
        if (activeX >= 0)
        {
            float ix = _ui.Anim("nav-ix", activeX, 12), iw = _ui.Anim("nav-iw", activeW, 12);
            Raylib.DrawRectangleRounded(new Rectangle(ix, y + 26, iw, 3), 1, 4, Theme.Trayek);
            float dot = ix + (iw - 6) * (0.5f + 0.5f * MathF.Sin(_ui.Time * 1.6f));
            Raylib.DrawCircleV(new Vector2(dot + 3, y + 27.5f), 3.2f, Theme.Enamel);
        }

        // right cluster: connectivity, language, quit
        float rx = full.Width - 56;
        var qr = new Rectangle(rx - 92, 24, 92, 38);
        if (_ui.Button("navquit", Loc.T("menu.quit"), qr, ButtonStyle.Ghost)) _quit = true;
        string lang = Loc.Current == Language.Indonesian ? "ID · en" : "id · EN";
        var lr = new Rectangle(qr.X - 104, 24, 94, 38);
        if (_ui.Button("lang", lang, lr, ButtonStyle.Chip)) { Loc.Toggle(); SaveSettings(); }
        _ui.Tooltip(lr, Loc.T("menu.language"));
        var pill = new Rectangle(lr.X - 150, 24, 140, 38);
        Raylib.DrawRectangleRounded(pill, 1, 8, Theme.Alpha(Theme.MalamDeep, 0.72f));
        float pulse = 0.5f + 0.5f * MathF.Sin(_ui.Time * 2.4f);
        Raylib.DrawCircle((int)pill.X + 19, (int)(pill.Y + 19), 5 + pulse * 4, Theme.Alpha(Theme.Trayek, 0.25f * (1 - pulse)));
        Raylib.DrawCircle((int)pill.X + 19, (int)(pill.Y + 19), 5, Theme.Trayek);
        Theme.Text(Theme.Bold, Loc.T("mode.offline"), pill.X + 34, pill.Y + 10, 15, Theme.Enamel);
        _ui.Tooltip(pill, Loc.T("mode.offline.desc"));
    }

    // ---- home ----------------------------------------------------------------------------------------
    private void DrawHome(Rectangle c)
    {
        float H = Ui.Canvas.Y;
        int n = Games.Count;
        if (!_ui.KeyboardCaptured && _wipeT < 0)
        {
            if (Ui.Pressed(KeyboardKey.Right)) SelectGame(_selected + 1);
            if (Ui.Pressed(KeyboardKey.Left)) SelectGame(_selected - 1);
        }
        var sel = Games[_selected];
        _art.TryGet(sel.Info.Id, out _, out var accent);
        float since = _reduceMotion ? 10 : _ui.Time - _selChangedAt;

        // Fit the column above the key-art strip: on short windows (laptops at 125-150 % scaling are often
        // under 700 px tall) the strip would otherwise cover the play buttons and swallow their clicks.
        float stripTop = H - 214;
        float topPad = H * 0.06f, blindGap = 150, stopsGap = 52, tagGap = 74;
        float avail = stripTop - 18 - 54 - c.Y;                 // room above the strip for everything except the buttons
        float need = topPad + 30 + blindGap + stopsGap + tagGap;
        if (need > avail) { float cut = MathF.Min(topPad - 6, need - avail); topPad -= cut; need -= cut; }
        bool showTagline = true, showStops = true;
        if (need > avail) { showTagline = false; need -= tagGap; tagGap = 0; }
        if (need > avail) { showStops = false; need -= stopsGap; stopsGap = 0; }
        if (need > avail) blindGap = MathF.Max(128, blindGap - (need - avail));

        // eyebrow: genre and players
        float x = c.X, y = c.Y + topPad;
        string eyebrow = sel.Playable
            ? $"{sel.Info.Genre.ToString().ToUpperInvariant()}  ·  {sel.Info.MinPlayers}–{sel.Info.MaxPlayers} {Loc.T("player.players").ToUpperInvariant()}"
            : $"{sel.Info.Genre.ToString().ToUpperInvariant()}  ·  {Loc.T("common.comingsoon").ToUpperInvariant()}";
        float ea = Fx.EaseOutCubic(since / 0.35f);
        Raylib.DrawRectangle((int)x, (int)(y + 7), (int)(22 * ea), 2, accent);
        Theme.Text(Theme.Bold, eyebrow, x + 32 - (1 - ea) * 12, y, 13, Theme.Alpha(Theme.Trayek, ea));

        // the destination blind
        y += 30;
        DrawBlind(new Rectangle(x, y, MathF.Min(820, c.Width * 0.6f), 124));
        y += blindGap;

        // route stops, lit one after another like a passing angkot
        if (showStops) DrawStops(sel.Info.Route.ToString(), x, y, MathF.Min(820, c.Width * 0.6f), since, accent);
        y += stopsGap;

        // tagline
        float ta = Fx.EaseOutCubic((since - 0.25f) / 0.4f);
        if (showTagline) _ui.Paragraph(sel.Info.Tagline.ToString(), new Rectangle(x + (1 - ta) * 16, y, MathF.Min(640, c.Width * 0.5f), 60), 19, Theme.Alpha(Theme.Enamel, 0.88f * ta));
        y += tagGap;

        // actions
        float ba = Fx.EaseOutCubic((since - 0.35f) / 0.4f);
        float bx = x, by = y + (1 - ba) * 14;
        if (sel.Playable)
        {
            if (_ui.Button("playoff", Loc.T("player.playoffline") + "   ›", new Rectangle(bx, by, 290, 54), ButtonStyle.Primary)
                || (Raylib.IsKeyPressed(KeyboardKey.Enter) && !_ui.KeyboardCaptured && _wipeT < 0))
            {
                AudioEngine.Play(SoundIds.UiClick, 0.5f);
                Go(() => { _online = false; _screen = Screen.Setup; _pendingScene = null; }, sel.Info.RouteCode, sel.Info.Title.ToString().ToUpperInvariant());
            }
            bx += 306;
            if (_ui.Button("playon", Loc.T("player.playonline"), new Rectangle(bx, by, 200, 54)))
            { AudioEngine.Play(SoundIds.UiClick, 0.5f); Go(() => { _online = true; _screen = Screen.Connect; }, sel.Info.RouteCode, sel.Info.Title.ToString().ToUpperInvariant()); }
            bx += 216;
            bool hasSave = _db.ListSlots(sel.Info.Id).Count > 0;
            if (hasSave && _ui.Button("resume", Loc.T("menu.resume"), new Rectangle(bx, by, 160, 54), ButtonStyle.Ghost))
            { AudioEngine.Play(SoundIds.UiClick, 0.5f); Go(() => { _online = false; StartGame(sel, resume: true); }, sel.Info.RouteCode, sel.Info.Title.ToString().ToUpperInvariant()); }
        }
        else
        {
            var chip = new Rectangle(bx, by + 6, 170, 40);
            Raylib.DrawRectangleRounded(chip, 1, 8, Theme.Alpha(Theme.Enamel, 0.1f));
            Raylib.DrawRectangleRoundedLinesEx(chip, 1, 8, 1.5f, Theme.Alpha(Theme.Trayek, 0.7f));
            Theme.TextCentered(Theme.Bold, Loc.T("common.comingsoon"), chip, 15, Theme.Trayek);
            Theme.Text(Theme.Body, Loc.T("player.planned"), bx + 186, by + 16, 15, Theme.Alpha(Theme.Enamel, 0.6f));
        }

        DrawStrip(new Rectangle(c.X, stripTop, c.Width, 150));
    }

    private void SelectGame(int i)
    {
        int n = Games.Count;
        int next = Math.Clamp(i, 0, n - 1);
        if (next == _selected) return;
        _selected = next;
        AudioEngine.Play(SoundIds.UiClick, 0.3f);
    }

    /// <summary>The rol trayek: a backlit cloth blind that physically rolls past other destinations to the selected one.</summary>
    private void DrawBlind(Rectangle r)
    {
        int n = Games.Count;
        float dt = _ui.Dt;
        if (_reduceMotion || _opts.Automated) { _blindPos = _selected; _blindVel = 0; }
        else
        {
            // under-damped spring: overshoots a touch and settles, like a cloth roll catching on its stop
            float k = 140f, d = 17f;
            _blindVel += ((_selected - _blindPos) * k - _blindVel * d) * dt;
            _blindPos += _blindVel * dt;
        }
        // case and backlight
        Raylib.DrawRectangleRounded(new Rectangle(r.X - 6, r.Y - 6, r.Width + 12, r.Height + 12), 0.1f, 8, Theme.Alpha(Color.Black, 0.55f));
        Raylib.DrawRectangleRounded(r, 0.08f, 8, new Color(16, 14, 12, 235));
        Raylib.DrawRectangleGradientV((int)r.X, (int)r.Y, (int)r.Width, (int)(r.Height * 0.5f), Theme.Alpha(Theme.Enamel, 0.07f), Theme.Alpha(Theme.Enamel, 0));
        var code = new Rectangle(r.X + 14, r.Y + 14, r.Height - 28, r.Height - 28);
        float rowH = r.Height;
        var clip = new Rectangle(code.X + code.Width + 18, r.Y + 4, r.Width - code.Width - 46, r.Height - 8);
        float speed = MathF.Abs(_blindVel);
        Raylib.BeginScissorMode((int)r.X, (int)r.Y + 4, (int)r.Width, (int)r.Height - 8);
        int lo = Math.Max(0, (int)MathF.Floor(_blindPos) - 1), hi = Math.Min(n - 1, (int)MathF.Ceiling(_blindPos) + 1);
        for (int i = lo; i <= hi; i++)
        {
            float off = (i - _blindPos) * rowH;
            if (MathF.Abs(off) > rowH * 1.2f) continue;
            var info = Games[i].Info;
            string title = info.Title.ToString().ToUpperInvariant();
            float size = 76;
            float tw = Theme.Measure(Theme.Display, title, size).X;
            if (tw > clip.Width) size *= clip.Width / tw;
            float ty = r.Y + (rowH - size * 1.18f) / 2 + off;
            // motion blur while rolling
            if (speed > 2f)
            {
                float blur = MathF.Min(1, speed / 25f);
                Theme.Text(Theme.Display, title, clip.X, ty - 10 * blur, size, Theme.Alpha(Theme.Enamel, 0.18f * blur));
                Theme.Text(Theme.Display, title, clip.X, ty + 10 * blur, size, Theme.Alpha(Theme.Enamel, 0.18f * blur));
            }
            Theme.Text(Theme.Display, title, clip.X, ty, size, Theme.Enamel);
            // the route code chip rolls on its own drum, in sync
            var cr = new Rectangle(code.X, code.Y + off, code.Width, code.Height);
            Raylib.DrawRectangleRounded(cr, 0.14f, 6, Games[i].Playable ? Theme.Trayek : Theme.Mix(Theme.Trayek, Theme.Terpal, 0.55f));
            Theme.TextCentered(Theme.Display, info.RouteCode, cr, 52, Theme.Ink);
        }
        // separator seams between destinations on the cloth
        for (int i = lo; i <= hi + 1; i++)
        {
            float seam = r.Y + (i - _blindPos - 0.5f) * rowH + rowH / 2;
            if (seam > r.Y && seam < r.Y + r.Height) Raylib.DrawRectangle((int)r.X, (int)seam, (int)r.Width, 2, Theme.Alpha(Theme.Enamel, 0.12f));
        }
        Raylib.EndScissorMode();
        // cloth weave and drum shading
        for (float yy = r.Y + 4; yy < r.Y + r.Height - 4; yy += 4)
            Raylib.DrawRectangle((int)r.X, (int)yy, (int)r.Width, 1, Theme.Alpha(Color.Black, 0.07f));
        Raylib.DrawRectangleGradientV((int)r.X, (int)r.Y, (int)r.Width, 22, Theme.Alpha(Color.Black, 0.7f), Theme.Alpha(Color.Black, 0));
        Raylib.DrawRectangleGradientV((int)r.X, (int)(r.Y + r.Height - 22), (int)r.Width, 22, Theme.Alpha(Color.Black, 0), Theme.Alpha(Color.Black, 0.7f));
        Raylib.DrawRectangleRoundedLinesEx(r, 0.08f, 8, 2, Theme.Alpha(Theme.Enamel, 0.14f));
    }

    private void DrawStops(string route, float x, float y, float maxW, float since, Color accent)
    {
        var stops = route.Split('·', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (stops.Length == 0) return;
        var widths = stops.Select(s => Theme.Measure(Theme.Bold, s, 14).X).ToArray();
        float gap = 34, total = widths.Sum() + gap * (stops.Length - 1);
        float scale = total > maxW ? maxW / total : 1;
        float lineY = y + 6;
        float cx = x;
        var centers = new float[stops.Length];
        for (int i = 0; i < stops.Length; i++) { centers[i] = cx + 6; cx += widths[i] * scale + gap * scale; }
        float end = centers[^1];
        float drawn = Fx.EaseOutCubic(since / 0.9f);
        Raylib.DrawRectangle((int)centers[0], (int)lineY - 1, (int)((end - centers[0]) * drawn), 2, Theme.Alpha(Theme.Enamel, 0.35f));
        for (int i = 0; i < stops.Length; i++)
        {
            float a = Fx.EaseOutBack((since - 0.08f * i) / 0.35f);
            if (a <= 0) continue;
            Raylib.DrawCircleV(new Vector2(centers[i], lineY), 6.5f * a, Theme.MalamDeep);
            Raylib.DrawCircleV(new Vector2(centers[i], lineY), 4.5f * a, i == 0 ? Theme.Trayek : Theme.Enamel);
            Theme.Text(Theme.Bold, stops[i], centers[i] - 6, lineY + 12 + (1 - Math.Clamp(a, 0, 1)) * 8, 14 * scale, Theme.Alpha(Theme.Enamel, 0.82f * Math.Clamp(a, 0, 1)));
        }
        // the little angkot dot that keeps driving the route
        if (!_reduceMotion && stops.Length > 1 && drawn >= 1)
        {
            float u = (_ui.Time * 0.12f) % 1f;
            float px = centers[0] + (end - centers[0]) * u;
            Raylib.DrawCircleV(new Vector2(px, lineY), 9, Theme.Alpha(accent, 0.25f));
            Raylib.DrawCircleV(new Vector2(px, lineY), 3.5f, Theme.Trayek);
        }
    }

    private void DrawStrip(Rectangle r)
    {
        int n = Games.Count;
        float baseW = 214, selW = 300, h = 124, gap = 16;
        // keep the selected tile in view
        float selX = 0;
        for (int i = 0; i < _selected; i++) selX += baseW + gap;
        float target = Math.Clamp(selX - r.Width * 0.3f, 0, MathF.Max(0, n * (baseW + gap) + (selW - baseW) - r.Width));
        _stripScroll = _reduceMotion ? target : Fx.Approach(_stripScroll, target, 10, _ui.Dt);
        if (_ui.Hover(r) && _ui.Wheel != 0) SelectGame(_selected - Math.Sign(_ui.Wheel));

        Theme.Text(Theme.Mono, $"{_selected + 1:00} / {n:00}", r.X, r.Y, 13, Theme.Alpha(Theme.Enamel, 0.55f));
        string hint = "←  →   " + (Loc.Current == Language.Indonesian ? "pilih" : "choose") + "     Enter   " + (Loc.Current == Language.Indonesian ? "main" : "play");
        var hm = Theme.Measure(Theme.Mono, hint, 12);
        Theme.Text(Theme.Mono, hint, r.X + r.Width - hm.X, r.Y + 1, 12, Theme.Alpha(Theme.Enamel, 0.45f));

        var row = new Rectangle(r.X - 20, r.Y + 22, r.Width + 40, h + 20);
        _ui.PushClip(row);
        float x = r.X - _stripScroll;
        for (int i = 0; i < n; i++)
        {
            var g = Games[i];
            bool selected = i == _selected;
            float w = _ui.Anim("tile-w-" + i, selected ? selW : baseW, 12);
            var tr = new Rectangle(x, r.Y + 30, w, h);
            x += w + gap;
            if (tr.X > r.X + r.Width + 20 || tr.X + tr.Width < r.X - 20) continue;
            int wid = Ui.Id("tile" + i);
            bool hover = _ui.Hover(tr);
            float hv = _ui.Anim(wid, hover ? 1 : 0, 16);
            float lift = hv * 6 + (selected ? 2 : 0);
            var b = new Rectangle(tr.X, tr.Y - lift, tr.Width, tr.Height);
            _art.TryGet(g.Info.Id, out var tex, out var acc);
            if (selected) Fx.Glow(b, acc, 16, 0.4f, 0.08f);
            Raylib.DrawRectangleRounded(new Rectangle(b.X + 3, b.Y + 8, b.Width, b.Height), 0.08f, 6, Theme.Alpha(Color.Black, 0.45f));
            if (tex.Id != 0)
            {
                Raylib.BeginScissorMode((int)b.X, (int)b.Y, (int)b.Width, (int)b.Height);
                Fx.Cover(tex, b, 1.0f + hv * 0.06f, new Vector2(0.3f, 0), g.Playable ? Color.White : new Color(150, 156, 170, 255));
                Raylib.EndScissorMode();
            }
            else Raylib.DrawRectangleRounded(b, 0.08f, 6, Theme.Terpal);
            Raylib.DrawRectangleGradientV((int)b.X, (int)(b.Y + b.Height * 0.35f), (int)b.Width, (int)(b.Height * 0.65f) + 1, Theme.Alpha(Theme.MalamDeep, 0), Theme.Alpha(Theme.MalamDeep, 0.95f));
            if (!g.Playable)
            {
                Raylib.DrawRectangleRec(b, Theme.Alpha(Theme.MalamDeep, 0.35f));
                var soon = new Rectangle(b.X + b.Width - 92, b.Y + 10, 82, 22);
                Raylib.DrawRectangleRounded(soon, 1, 6, Theme.Alpha(Theme.Ink, 0.8f));
                Theme.TextCentered(Theme.Bold, Loc.Current == Language.Indonesian ? "SEGERA" : "SOON", soon, 11, Theme.Trayek);
            }
            var codeR = new Rectangle(b.X + 10, b.Y + b.Height - 36, 40, 26);
            Raylib.DrawRectangleRounded(codeR, 0.2f, 4, g.Playable ? Theme.Trayek : Theme.Mix(Theme.Trayek, Theme.Terpal, 0.5f));
            Theme.TextCentered(Theme.Display, g.Info.RouteCode, codeR, 18, Theme.Ink);
            string title = g.Info.Title.ToString();
            var tm = Theme.Measure(Theme.Bold, title, 14);
            if (tm.X > b.Width - 70) title = title[..Math.Max(4, (int)(title.Length * (b.Width - 80) / tm.X))] + "…";
            Theme.Text(Theme.Bold, title, codeR.X + codeR.Width + 10, codeR.Y + 4, 14, Theme.Enamel);
            if (selected)
            {
                Raylib.DrawRectangleRoundedLinesEx(b, 0.08f, 6, 3, Theme.Trayek);
                Raylib.DrawRectangle((int)b.X + 14, (int)(b.Y + b.Height + 8), (int)(b.Width - 28), 3, Theme.Trayek);
            }
            else if (hv > 0.01f) Raylib.DrawRectangleRoundedLinesEx(b, 0.08f, 6, 2, Theme.Alpha(Theme.Enamel, 0.6f * hv));
            if (hover) Raylib.SetMouseCursor(MouseCursor.PointingHand);
            if (hover && _ui.MousePressed && !selected) SelectGame(i);
            else if (hover && _ui.MousePressed && selected && g.Playable)
                Go(() => { _online = false; _screen = Screen.Setup; _pendingScene = null; }, g.Info.RouteCode, g.Info.Title.ToString().ToUpperInvariant());
        }
        _ui.PopClip();
    }

    /// <summary>A key-art game card for Discover: art, route code, title, genre; lifts and zooms on hover.</summary>
    private bool ArtCard(string id, Rectangle r, string artId, string code, string title, string sub, bool playable)
    {
        int wid = Ui.Id(id);
        bool hover = _ui.Hover(r);
        float hv = _ui.Anim(wid, hover ? 1 : 0, 16);
        var b = new Rectangle(r.X, r.Y - hv * 6, r.Width, r.Height);
        bool hasArt = _art.TryGet(artId, out var tex, out var acc);
        if (hv > 0.01f) Fx.Glow(b, acc, 14 * hv, 0.35f * hv, 0.06f);
        Raylib.DrawRectangleRounded(new Rectangle(b.X + 3, b.Y + 9, b.Width, b.Height), 0.06f, 6, Theme.Alpha(Color.Black, 0.45f));
        if (hasArt)
        {
            Raylib.BeginScissorMode((int)b.X, (int)b.Y, (int)b.Width, (int)b.Height);
            Fx.Cover(tex, b, 1.02f + hv * 0.07f, new Vector2(0.3f, -0.1f), playable ? Color.White : new Color(150, 156, 170, 255));
            Raylib.EndScissorMode();
        }
        else
        {
            Raylib.DrawRectangleRounded(b, 0.06f, 6, Theme.Terpal);
            for (float sx = b.X - b.Height; sx < b.X + b.Width; sx += 22)
                Fx.SlantBand(MathF.Max(b.X, sx), MathF.Min(b.X + b.Width, sx + 8), b.Y, b.Y + b.Height, 0, Theme.Alpha(Theme.Trayek, 0.04f));
        }
        Raylib.DrawRectangleGradientV((int)b.X, (int)(b.Y + b.Height * 0.3f), (int)b.Width, (int)(b.Height * 0.7f) + 1, Theme.Alpha(Theme.MalamDeep, 0), Theme.Alpha(Theme.MalamDeep, 0.96f));
        if (!playable)
        {
            var soon = new Rectangle(b.X + b.Width - 104, b.Y + 12, 92, 24);
            Raylib.DrawRectangleRounded(soon, 1, 6, Theme.Alpha(Theme.Ink, 0.8f));
            Theme.TextCentered(Theme.Bold, Loc.T("common.comingsoon").ToUpperInvariant(), soon, 10.5f, Theme.Trayek);
        }
        var cr = new Rectangle(b.X + 14, b.Y + b.Height - 62, 50, 34);
        Raylib.DrawRectangleRounded(cr, 0.2f, 4, playable ? Theme.Trayek : Theme.Mix(Theme.Trayek, Theme.Terpal, 0.5f));
        Theme.TextCentered(Theme.Display, code, cr, 22, Theme.Ink);
        Theme.Text(Theme.Display, title.ToUpperInvariant(), cr.X + cr.Width + 12, cr.Y - 2, 24, Theme.Enamel);
        float maxSub = b.Width - cr.Width - 40;
        if (Theme.Measure(Theme.Body, sub, 13).X > maxSub)
        {
            while (sub.Length > 4 && Theme.Measure(Theme.Body, sub + "…", 13).X > maxSub) sub = sub[..^1];
            sub = sub.TrimEnd(' ', '·') + "…";
        }
        Theme.Text(Theme.Body, sub, cr.X + cr.Width + 12, cr.Y + 26, 13, Theme.Alpha(Theme.Enamel, 0.7f));
        Raylib.DrawRectangleRoundedLinesEx(b, 0.06f, 6, hover ? 2.5f : 1, hover ? Theme.Trayek : Theme.Alpha(Theme.Enamel, 0.14f));
        if (hover) Raylib.SetMouseCursor(MouseCursor.PointingHand);
        return hover && _ui.MousePressed;
    }

    // ---- pause: a route of stops -------------------------------------------------------------------------
    private int _pauseFocus;

    private void DrawPause(Rectangle full)
    {
        if (_opts.Automated) _ui.SetAnim("pause-open", 1f);
        float open = _ui.Anim("pause-open", 1f, 11f);
        Raylib.DrawRectangleRec(full, Theme.Alpha(Theme.MalamDeep, 0.6f * open));
        Fx.Vignette(full, 0.6f * open, Color.Black);
        float pw = 470;
        float px = -pw + pw * Fx.EaseOutCubic(open);
        var p = new Rectangle(px, 0, pw, full.Height);
        Raylib.DrawRectangleRec(p, Theme.MalamDeep);
        Raylib.DrawRectangle((int)(p.X + p.Width - 3), 0, 3, (int)full.Height, Theme.Trayek);
        Raylib.DrawRectangleGradientH((int)(p.X + p.Width), 0, 40, (int)full.Height, Theme.Alpha(Color.Black, 0.35f * open), Theme.Alpha(Color.Black, 0));
        _ui.Block(p);

        var info = _game!.Session.Mode.Info;
        float x = p.X + 56, y = full.Height * 0.14f;
        var code = new Rectangle(x, y, 74, 56);
        Raylib.DrawRectangleRounded(code, 0.16f, 6, Theme.Trayek);
        Theme.TextCentered(Theme.Display, info.RouteCode, code, 34, Theme.Ink);
        Theme.Text(Theme.Bold, Loc.T("hud.paused").ToUpperInvariant(), x + 92, y + 4, 13, Theme.Trayek);
        string title = info.Title.ToString().ToUpperInvariant();
        float ts = 34;
        float tw = Theme.Measure(Theme.Display, title, ts).X;
        if (tw > pw - 160) ts *= (pw - 160) / tw;
        Theme.Text(Theme.Display, title, x + 92, y + 20, ts, Theme.Enamel);
        y += 86;
        string? status = _game.Session.Mode.Status(_game.Session);
        string? objective = _game.Session.Quests.Tracked is { } tq ? _game.Session.Quests.ObjectiveText(tq) : null;
        string sub = objective ?? status ?? "";
        if (sub.Length > 0) { _ui.Paragraph(sub, new Rectangle(x, y, pw - 112, 44), 14.5f, Theme.Alpha(Theme.Enamel, 0.7f)); }
        y += 64;

        (string Label, string Hint, Action Act)[] stops =
        [
            (Loc.T("menu.resume"), "Esc", () => _game.Paused = false),
            (Loc.T("menu.save"), "F5", QuickSave),
            (Loc.T("menu.load"), "F9", () => { QuickLoad(); _game.Paused = false; }),
            (Loc.T("menu.settings"), "", () => { _settingsReturn = Screen.Playing; _screen = Screen.Settings; }),
            (Loc.T("menu.mainmenu"), "", () => Go(EndGame, "AK", "AKAMSI")),
        ];
        if (Ui.Pressed(KeyboardKey.Down)) _pauseFocus = (_pauseFocus + 1) % stops.Length;
        if (Ui.Pressed(KeyboardKey.Up)) _pauseFocus = (_pauseFocus + stops.Length - 1) % stops.Length;
        float rowH = 58;
        float lineX = x + 8;
        Raylib.DrawRectangle((int)lineX - 1, (int)(y + rowH / 2), 2, (int)(rowH * (stops.Length - 1)), Theme.Alpha(Theme.Enamel, 0.22f));
        for (int i = 0; i < stops.Length; i++)
        {
            float appear = Fx.EaseOutCubic((open - 0.25f - i * 0.08f) / 0.4f);
            var r = new Rectangle(x - 20, y + i * rowH, pw - 92, rowH - 8);
            bool hover = _ui.Hover(r);
            if (hover) _pauseFocus = i;
            bool focus = _pauseFocus == i;
            float f = _ui.Anim("pause-f-" + i, focus ? 1 : 0, 16);
            if (f > 0.01f)
            {
                Raylib.DrawRectangleRounded(new Rectangle(r.X, r.Y, r.Width * (0.4f + 0.6f * f), r.Height), 0.3f, 8, Theme.Alpha(Theme.Enamel, 0.06f * f));
            }
            var dc = new Vector2(lineX, r.Y + r.Height / 2);
            Raylib.DrawCircleV(dc, 9 + 4 * f, Theme.Alpha(Theme.Trayek, 0.18f * f));
            Raylib.DrawCircleV(dc, 7, Theme.MalamDeep);
            Raylib.DrawCircleV(dc, 4.5f + 1.5f * f, i == 0 || focus ? Theme.Trayek : Theme.Enamel);
            float lx = x + 30 + f * 10 - (1 - appear) * 30;
            Theme.Text(i == 0 ? Theme.Display : Theme.Bold, i == 0 ? stops[i].Label.ToUpperInvariant() : stops[i].Label, lx, r.Y + (i == 0 ? 6 : 12), i == 0 ? 28 : 20,
                Theme.Alpha(Theme.Mix(Theme.Alpha(Theme.Enamel, 0.75f), Theme.Enamel, f), appear));
            if (stops[i].Hint.Length > 0)
            {
                var hm = Theme.Measure(Theme.Mono, stops[i].Hint, 12);
                var kr = new Rectangle(r.X + r.Width - hm.X - 22, r.Y + r.Height / 2 - 12, hm.X + 14, 24);
                Raylib.DrawRectangleRounded(kr, 0.3f, 6, Theme.Alpha(Theme.Enamel, 0.08f + 0.08f * f));
                Theme.TextCentered(Theme.Mono, stops[i].Hint, kr, 12, Theme.Alpha(Theme.Enamel, 0.7f * appear));
            }
            if (hover) Raylib.SetMouseCursor(MouseCursor.PointingHand);
            if ((hover && _ui.MousePressed) || (focus && Raylib.IsKeyPressed(KeyboardKey.Enter)))
            {
                AudioEngine.Play(SoundIds.UiClick, 0.45f);
                stops[i].Act();
                break;
            }
        }
        Theme.Text(Theme.Body, Loc.T("hud.emotes"), x, full.Height - 64, 12, Theme.Alpha(Theme.Enamel, 0.5f));
        Theme.Text(Theme.Body, AkamsiInfo.CreatedBy, x, full.Height - 40, 11.5f, Theme.Alpha(Theme.Enamel, 0.4f));
        if (!_game.Paused) _ui.SetAnim("pause-open", 0f);
    }
}
