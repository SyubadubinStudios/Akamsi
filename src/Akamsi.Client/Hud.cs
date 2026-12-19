using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Gameplay;
using Akamsi.Networking;
using Akamsi.UI;
using Raylib_cs;
using Transform = Akamsi.Engine.Transform;

namespace Akamsi.Client;

/// <summary>
/// In-game HUD. Layout: quest board top-left (a small route-board strip carrying the game's code), clock and
/// connection pill top-right, AI team bottom-left, bag bottom-right, prompts and dialogue bottom-center.
/// Every AI participant carries the green "AI" chip on its name tag.
/// </summary>
public sealed class Hud(GameView view, Ui ui)
{
    public Ui Ui => ui;
    private readonly List<HudMeter> _meters = [];
    private readonly List<HudPanel> _panels = [];
    private byte[]? _mapBytes;
    private Texture2D _mapTex;
    private readonly List<(Vector2 Pos, float Dist, string Name, string? Title, bool Ai, Entity E)> _tags = [];

    public void Draw(Rectangle r, float dt)
    {
        var s = view.Session;
        _meters.Clear();
        s.Mode.GetMeters(s, _meters);
        DrawWorldLabels(s, r);
        DrawQuestBoard(s, r);
        DrawTopRight(s, r);
        _panels.Clear();
        s.Mode.GetPanels(s, _panels);
        float sideY = r.Y + 140;
        if (s.Mode.Map(s) is { } map) sideY = DrawMap(s, map, r, sideY) + 12;
        DrawPanels(r, sideY);
        DrawTeam(s, r);
        DrawBag(s, r);
        if (s.Dialogue.Open) DrawDialogue(s, r);
        else if (s.InteractPrompt is { } prompt) DrawPrompt(prompt, r);
        if (s.ScreenFade > 0) Raylib.DrawRectangleRec(r, Theme.Alpha(Theme.MalamDeep, s.ScreenFade));
        if (view.ShowDebug) DrawDebug(s, r);
    }

    // ---------------------------------------------------------------- name tags & bubbles
    private void DrawWorldLabels(GameSession s, Rectangle r)
    {
        _tags.Clear();
        var cam = view.Renderer.Camera.Position;
        var renderer = view.Renderer;
        s.World.Query<Transform, Actor>((Entity e, ref Transform t, ref Actor a) =>
        {
            if (e == s.Player || a.Faction == Faction.Ghost) return;
            if (s.World.TryGet<Renderable>(e, out var rr) && rr.Hidden) return;
            float d = Vector3.Distance(cam, t.Position);
            bool team = a.Faction is Faction.Companion or Faction.Bot;
            if (d > (team ? 30 : 14)) return;
            var head = t.Position + new Vector3(0, 2.15f, 0);
            if (!renderer.IsInFront(head)) return;
            var p = renderer.WorldToScreen(head, r);
            string name = s.World.TryGet<Named>(e, out var n) ? n.Value : "";
            if (name.Length == 0) return; // unnamed crowd members carry no tag
            string? title = s.World.TryGet<CharacterRef>(e, out var cr) ? s.Characters.Get(cr.Id)?.Title.ToString() : null;
            _tags.Add((p, d, name, title, team && a.IsAi, e));
        });
        foreach (var (p, d, name, title, ai, e) in _tags.OrderByDescending(t => t.Dist))
        {
            float a = Math.Clamp(1.4f - d / 22f, 0.35f, 1f);
            float size = 14;
            var m = Theme.Measure(Theme.Bold, name, size);
            float w = m.X + 16 + (ai ? 32 : 0);
            var box = new Rectangle(p.X - w / 2, p.Y - 22, w, 22);
            Raylib.DrawRectangleRounded(box, 1f, 8, Theme.Alpha(Theme.Ink, 0.62f * a));
            Theme.Text(Theme.Bold, name, box.X + 8, box.Y + 3, size, Theme.Alpha(Theme.Enamel, a));
            if (ai) Ui.AiChip(box.X + box.Width - 31, box.Y + 3, 1f);
            if (title is not null && d < 9)
            {
                var tm = Theme.Measure(Theme.Body, title, 12);
                Theme.Text(Theme.Body, title, p.X - tm.X / 2, box.Y + 24, 12, Theme.Alpha(Theme.Enamel, 0.75f * a));
            }
        }
        foreach (var b in s.Bubbles.Items)
        {
            if (!s.World.IsAlive(b.Entity)) continue;
            var t = s.World.Get<Transform>(b.Entity);
            var head = t.Position + new Vector3(0, 2.5f, 0);
            if (!renderer.IsInFront(head) || Vector3.Distance(cam, head) > 40) continue;
            float alpha = Math.Clamp((b.Until - s.Time) * 2.5f, 0, 1);
            Ui.SpeechBubble(renderer.WorldToScreen(head, r) - new Vector2(0, 20), b.Text, alpha, b.Speaker, b.IsAi);
        }
    }

    // ---------------------------------------------------------------- quest board
    private void DrawQuestBoard(GameSession s, Rectangle r)
    {
        string? questId = s.Quests.Tracked;
        var def = questId is null ? null : s.Quests.Def(questId);
        float x = r.X + 18, y = r.Y + 18, w = 360;
        float h = 74 + _meters.Count * 34 + (s.Mode.Status(s) is null ? 0 : 26);
        var panel = new Rectangle(x, y, w, h);
        Raylib.DrawRectangleRounded(panel, 0.12f, 8, Theme.Alpha(Theme.Malam, 0.82f));
        // route code tab (signature, in miniature)
        var code = new Rectangle(x + 10, y + 10, 52, 40);
        Raylib.DrawRectangleRounded(code, 0.2f, 6, Theme.Trayek);
        Theme.TextCentered(Theme.Display, s.Mode.Info.RouteCode, code, 26, Theme.Ink);
        Theme.Text(Theme.Bold, (def?.Title.ToString() ?? s.Mode.Info.Title.ToString()).ToUpperInvariant(), x + 74, y + 10, 13, Theme.Trayek);
        string objective = questId is null ? s.Mode.Info.Tagline.ToString() : s.Quests.ObjectiveText(questId) ?? "";
        var lines = Theme.Wrap(Theme.Body, objective, 16, w - 86);
        for (int i = 0; i < Math.Min(2, lines.Count); i++) Theme.Text(Theme.Body, lines[i], x + 74, y + 28 + i * 20, 16, Theme.Enamel);
        float my = y + 70;
        foreach (var m in _meters)
        {
            Theme.Text(Theme.Body, m.Label, x + 14, my, 13, Theme.EnamelDim);
            if (m.ValueText is { } vt) { var vm = Theme.Measure(Theme.Mono, vt, 12); Theme.Text(Theme.Mono, vt, x + w - 14 - vm.X, my, 12, Theme.Enamel); }
            var bar = new Rectangle(x + 14, my + 17, w - 28, 8);
            Raylib.DrawRectangleRounded(bar, 1, 6, Theme.Alpha(Theme.Enamel, 0.12f));
            Color c = m.Tone switch { MeterTone.Good => Theme.BlirikBright, MeterTone.Warning => Theme.Trayek, MeterTone.Danger => Theme.Cabe, _ => Theme.Enamel };
            if (m.Tone == MeterTone.Danger && (int)(ui.Time * 4) % 2 == 0) c = Theme.Mix(c, Theme.Enamel, 0.3f);
            Raylib.DrawRectangleRounded(new Rectangle(bar.X, bar.Y, bar.Width * Math.Clamp(m.Value01, 0, 1), bar.Height), 1, 6, c);
            my += 34;
        }
        if (s.Mode.Status(s) is { } status)
            Theme.Text(Theme.Bold, status, x + 14, my + 2, 14, Theme.Alpha(Theme.Enamel, 0.9f));
    }

    // ---------------------------------------------------------------- clock / connection / coins
    private void DrawTopRight(GameSession s, Rectangle r)
    {
        float x = r.X + r.Width - 18;
        string clock = s.Env.Clock;
        var cm = Theme.Measure(Theme.Display, clock, 30);
        Theme.Text(Theme.Display, clock, x - cm.X, r.Y + 14, 30, Theme.Enamel);
        bool idn = Loc.Current == Language.Indonesian;
        string day = (s.Env.IsNight ? (idn ? "Malam" : "Night") : (idn ? "Siang" : "Day")) + " · " + (idn ? $"Hari {s.Env.Day}" : $"Day {s.Env.Day}");
        var dm = Theme.Measure(Theme.Body, day, 13);
        Theme.Text(Theme.Body, day, x - dm.X, r.Y + 54, 13, Theme.EnamelDim);

        bool online = view.Net is { Status: ClientStatus.Connected };
        string pill = online ? Loc.T("hud.online", view.Net!.Remotes.Count + 1, view.Net.PingMs) : Loc.T("hud.offline");
        var pm = Theme.Measure(Theme.Bold, pill, 12.5f);
        var pr = new Rectangle(x - pm.X - 30, r.Y + 76, pm.X + 30, 24);
        Raylib.DrawRectangleRounded(pr, 1, 8, Theme.Alpha(Theme.Malam, 0.82f));
        Raylib.DrawCircle((int)pr.X + 12, (int)(pr.Y + 12), 4, online ? Theme.BlirikBright : Theme.Trayek);
        Theme.Text(Theme.Bold, pill, pr.X + 22, pr.Y + 5, 12.5f, Theme.Enamel);

        string coins = $"{s.Coins}";
        var km = Theme.Measure(Theme.Display, coins, 22);
        Theme.Text(Theme.Display, coins, x - km.X, r.Y + 106, 22, Theme.Trayek);
        var kl = Theme.Measure(Theme.Body, Loc.T("hud.coins"), 12);
        Theme.Text(Theme.Body, Loc.T("hud.coins"), x - km.X - kl.X - 8, r.Y + 114, 12, Theme.EnamelDim);
    }

    // ---------------------------------------------------------------- minimap & info cards
    private float DrawMap(GameSession s, HudMap map, Rectangle r, float y)
    {
        const float size = 236;
        var box = new Rectangle(r.X + r.Width - 18 - size, y, size, size);
        Raylib.DrawRectangleRounded(new Rectangle(box.X - 4, box.Y - 4, size + 8, size + 8), 0.06f, 8, Theme.Alpha(Theme.Malam, 0.86f));
        if (!s.World.IsAlive(s.Player)) return box.Y + size;
        var pp = s.World.Get<Transform>(s.Player).Position;
        float yaw = s.World.Get<CharacterBody>(s.Player).Yaw;
        float R = map.ViewRadius, half = size / 2;
        var center = new Vector2(box.X + half, box.Y + half);
        Func<Vector3, Vector2> toScreen;
        Raylib.BeginScissorMode((int)box.X, (int)box.Y, (int)size, (int)size);
        if (map.Png is { } png && map.WorldToUv is { } uvOf)
        {
            if (!ReferenceEquals(png, _mapBytes))
            {
                if (_mapBytes is not null) Raylib.UnloadTexture(_mapTex);
                var img = Raylib.LoadImageFromMemory(".png", png);
                _mapTex = Raylib.LoadTextureFromImage(img);
                Raylib.SetTextureFilter(_mapTex, TextureFilter.Bilinear);
                Raylib.UnloadImage(img);
                _mapBytes = png;
            }
            var uv = uvOf(pp);
            var uvR = uvOf(pp + new Vector3(R, 0, 0));
            float du = MathF.Max(1e-4f, MathF.Abs(uvR.X - uv.X));
            var src = new Rectangle((uv.X - du) * _mapTex.Width, (uv.Y - du) * _mapTex.Height, du * 2 * _mapTex.Width, du * 2 * _mapTex.Height);
            Raylib.DrawTexturePro(_mapTex, src, box, Vector2.Zero, 0, Color.White);
            toScreen = w => { var u = uvOf(w); return center + new Vector2((u.X - uv.X) / du, (u.Y - uv.Y) / du) * half; };
        }
        else
        {
            // Rich 100% offline cartographic minimap rendered directly from baked OpenStreetMap geometry (zero API key needed!)
            Raylib.DrawRectangleRec(box, new Color(0xE8, 0xDF, 0xCC, 0xF5));
            toScreen = w => center + new Vector2(w.X - pp.X, w.Z - pp.Z) / R * half;

            // 1. Baked OSM areas (courtyards, plazas, parking, rocky hills, greenery, water)
            if (s.Terrain.Geo is { } geo)
            {
                foreach (var a in geo.Areas)
                {
                    if (a.Ring.Length < 6) continue;
                    Color fill = a.Kind switch
                    {
                        "marble" or "haram" or "haram_courtyard" => new Color(0xF7, 0xF4, 0xEC, 0xFF),
                        "plaza" or "jamarat" => new Color(0xDC, 0xD3, 0xBE, 0xFF),
                        "parking" => new Color(0xC6, 0xC4, 0xBE, 0xFF),
                        "grass" => new Color(0xB4, 0xCA, 0x9C, 0xFF),
                        "rock" => new Color(0xC8, 0xB8, 0xA2, 0xFF),
                        "water" => new Color(0x88, 0xB8, 0xD0, 0xFF),
                        _ => new Color(0xDF, 0xD5, 0xBE, 0xFF),
                    };
                    var c2 = Akamsi.Engine.Geo.GeoGeometry.Centroid(a.Ring);
                    if (MathF.Abs(c2.X - pp.X) > R * 2.5f && MathF.Abs(c2.Y - pp.Z) > R * 2.5f) continue;
                    var sc = toScreen(new Vector3(c2.X, 0, c2.Y));
                    int n = a.Ring.Length / 2;
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        var p0 = toScreen(new Vector3(a.Ring[j * 2], 0, a.Ring[j * 2 + 1]));
                        var p1 = toScreen(new Vector3(a.Ring[i * 2], 0, a.Ring[i * 2 + 1]));
                        Raylib.DrawTriangle(sc, p1, p0, fill);
                        Raylib.DrawTriangle(sc, p0, p1, fill);
                    }
                }

                // 2. Baked OSM roads & pedestrian walkways
                foreach (var ln in geo.Lines)
                {
                    if (ln.Points.Length < 4) continue;
                    Color rcol = ln.Kind == "asphalt" ? new Color(0x8C, 0x8A, 0x84, 0xD0)
                        : ln.Kind == "water" ? new Color(0x52, 0x92, 0xB8, 0xE0)
                        : new Color(0xBE, 0xB4, 0x9E, 0xC0);
                    float thick = Math.Clamp(ln.Width / R * half * 0.85f, 1.2f, 6.5f);
                    for (int k = 0; k + 3 < ln.Points.Length; k += 2)
                    {
                        var a = toScreen(new Vector3(ln.Points[k], 0, ln.Points[k + 1]));
                        var b = toScreen(new Vector3(ln.Points[k + 2], 0, ln.Points[k + 3]));
                        Raylib.DrawLineEx(a, b, thick, rcol);
                    }
                }
            }

            // 3. Building footprints (mosques highlighted in warm sandstone gold, others in slate taupe)
            var bLine = Theme.Alpha(Theme.Ink, 0.55f);
            foreach (var b in s.Terrain.Buildings)
            {
                var ring = b.Ring;
                if (ring.Length < 6) continue;
                var bc = Akamsi.Engine.Geo.GeoGeometry.Centroid(ring);
                if (MathF.Abs(bc.X - pp.X) > R * 2.2f && MathF.Abs(bc.Y - pp.Z) > R * 2.2f) continue;
                bool isMosque = b.Kind is "mosque" or "religious";
                Color bFill = isMosque ? new Color(0xD8, 0xC6, 0x9E, 0xC8) : new Color(0xB8, 0xAF, 0x9D, 0xC8);
                int n = ring.Length / 2;
                if (b.Holes is null && n <= 24)
                {
                    var sc = toScreen(new Vector3(bc.X, 0, bc.Y));
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        var p0 = toScreen(new Vector3(ring[j * 2], 0, ring[j * 2 + 1]));
                        var p1 = toScreen(new Vector3(ring[i * 2], 0, ring[i * 2 + 1]));
                        Raylib.DrawTriangle(sc, p1, p0, bFill);
                        Raylib.DrawTriangle(sc, p0, p1, bFill);
                    }
                }
                for (int i = 0, j = n - 1; i < n; j = i++)
                    Raylib.DrawLineV(toScreen(new Vector3(ring[j * 2], 0, ring[j * 2 + 1])), toScreen(new Vector3(ring[i * 2], 0, ring[i * 2 + 1])), bLine);
                if (b.Holes is not null)
                    foreach (var hole in b.Holes)
                    {
                        int hn = hole.Length / 2;
                        for (int i = 0, j = hn - 1; i < hn; j = i++)
                            Raylib.DrawLineV(toScreen(new Vector3(hole[j * 2], 0, hole[j * 2 + 1])), toScreen(new Vector3(hole[i * 2], 0, hole[i * 2 + 1])), bLine);
                    }
            }
        }
        foreach (var m in map.Markers)
        {
            var p = toScreen(m.World);
            p = Vector2.Clamp(p, new Vector2(box.X + 8, box.Y + 8), new Vector2(box.X + size - 8, box.Y + size - 8));
            Color c = m.Tone switch { MeterTone.Good => Theme.BlirikBright, MeterTone.Warning => Theme.Trayek, MeterTone.Danger => Theme.Cabe, _ => Theme.Enamel };
            Raylib.DrawCircleV(p, 6, Theme.Ink);
            Raylib.DrawCircleV(p, 4.5f, c);
            if (m.Label.Length > 0)
            {
                var lm = Theme.Measure(Theme.Bold, m.Label, 11);
                float lx = Math.Clamp(p.X - lm.X / 2, box.X + 2, box.X + size - lm.X - 2);
                Raylib.DrawRectangleRounded(new Rectangle(lx - 3, p.Y - 22, lm.X + 6, 15), 0.5f, 4, Theme.Alpha(Theme.Ink, 0.7f));
                Theme.Text(Theme.Bold, m.Label, lx, p.Y - 21, 11, Theme.Enamel);
            }
        }
        // the player: an arrow pointing along the facing (north up)
        var f = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw));
        var side = new Vector2(-f.Y, f.X);
        Raylib.DrawTriangle(center + f * 9, center - f * 6 - side * 6, center - f * 6 + side * 6, Theme.Cabe);
        Raylib.DrawTriangle(center + f * 9, center - f * 6 + side * 6, center - f * 6 - side * 6, Theme.Cabe);
        Raylib.EndScissorMode();
        Theme.Text(Theme.Bold, "U / N", box.X + 8, box.Y + 6, 11, Theme.Alpha(Theme.Ink, 0.75f));
        var am = Theme.Measure(Theme.Body, map.Attribution, 10.5f);
        Theme.Text(Theme.Body, map.Attribution, box.X + size - am.X, box.Y + size + 6, 10.5f, Theme.EnamelDim);
        return box.Y + size + 20;
    }

    private void DrawPanels(Rectangle r, float y)
    {
        const float w = 300;
        float x = r.X + r.Width - 18 - w;
        foreach (var p in _panels)
        {
            var lines = new List<string>();
            foreach (var l in p.Lines) lines.AddRange(Theme.Wrap(Theme.Body, l, 13.5f, w - 28));
            float h = 34 + lines.Count * 18 + (p.Footer is null ? 0 : 20) + 8;
            if (y + h > r.Y + r.Height - 120) break;
            var box = new Rectangle(x, y, w, h);
            Raylib.DrawRectangleRounded(box, 0.08f, 8, Theme.Alpha(Theme.Malam, 0.82f));
            Color accent = p.Tone switch { MeterTone.Good => Theme.BlirikBright, MeterTone.Warning => Theme.Trayek, MeterTone.Danger => Theme.Cabe, _ => Theme.Trayek };
            Raylib.DrawRectangleRounded(new Rectangle(x, y + 8, 4, h - 16), 1, 4, accent);
            Theme.Text(Theme.Bold, p.Title.ToUpperInvariant(), x + 14, y + 10, 12.5f, accent);
            float ly = y + 32;
            foreach (var l in lines) { Theme.Text(Theme.Body, l, x + 14, ly, 13.5f, Theme.Enamel); ly += 18; }
            if (p.Footer is { } foot) Theme.Text(Theme.Body, foot, x + 14, ly + 2, 10.5f, Theme.EnamelDim);
            y += h + 10;
        }
    }

    // ---------------------------------------------------------------- AI team
    private void DrawTeam(GameSession s, Rectangle r)
    {
        var team = s.Companions.Concat(s.AiPlayers).Where(s.World.IsAlive).ToList();
        if (team.Count == 0) return;
        float rowH = 30, w = 300;
        float h = 36 + team.Count * rowH + 24;
        var panel = new Rectangle(r.X + 18, r.Y + r.Height - h - 18, w, h);
        Raylib.DrawRectangleRounded(panel, 0.1f, 8, Theme.Alpha(Theme.Malam, 0.78f));
        ui.Eyebrow(Loc.T("hud.companions"), panel.X + 14, panel.Y + 12);
        float y = panel.Y + 34;
        foreach (var e in team)
        {
            var ai = s.World.Get<AiAgent>(e);
            string name = s.World.Get<Named>(e).Value;
            Ui.AiChip(panel.X + 14, y + 4, 0.9f);
            Theme.Text(Theme.Bold, name, panel.X + 44, y + 2, 14, Theme.Enamel);
            string detail = ai.Kind == AgentKind.Companion
                ? $"{Loc.T(AiNames.Key(ai.Role))} · {Loc.T(AiNames.Key(ai.Command))}"
                : $"{Loc.T(AiNames.Key(ai.Personality))} · {Loc.T(AiNames.Key(ai.Difficulty))}";
            var dm = Theme.Measure(Theme.Body, detail, 12);
            Theme.Text(Theme.Body, detail, panel.X + w - 14 - dm.X, y + 4, 12, Theme.EnamelDim);
            if (ai.Fear > 0.4f) Raylib.DrawCircle((int)(panel.X + 40 + Theme.Measure(Theme.Bold, name, 14).X + 10), (int)(y + 10), 3, Theme.Cabe);
            y += rowH;
        }
        Theme.Text(Theme.Body, Loc.T("hud.commands"), panel.X + 14, y + 2, 11, Theme.Alpha(Theme.Enamel, 0.55f));
    }

    // ---------------------------------------------------------------- bag
    private void DrawBag(GameSession s, Rectangle r)
    {
        var items = s.Inventory.Items.Where(kv => kv.Value > 0).ToList();
        if (items.Count == 0) return;
        float slot = 56, gap = 8;
        float w = items.Count * (slot + gap) - gap;
        float x = r.X + r.Width - 18 - w, y = r.Y + r.Height - 18 - slot;
        ui.Eyebrow(Loc.T("hud.inventory"), x, y - 18);
        foreach (var (id, count) in items)
        {
            var box = new Rectangle(x, y, slot, slot);
            Raylib.DrawRectangleRounded(box, 0.2f, 8, Theme.Alpha(Theme.Malam, 0.82f));
            var def = s.Items.Get(id);
            Theme.TextCentered(Theme.Bold, def?.Icon ?? "•", new Rectangle(x, y - 6, slot, slot), 22, Theme.Trayek);
            string label = def?.Name.ToString() ?? id;
            if (label.Length > 9) label = label[..8] + "…";
            Theme.TextCentered(Theme.Body, label, new Rectangle(x, y + slot - 20, slot, 16), 10.5f, Theme.EnamelDim);
            if (count > 1)
            {
                var c = new Rectangle(x + slot - 20, y - 6, 24, 18);
                Raylib.DrawRectangleRounded(c, 1, 6, Theme.Trayek);
                Theme.TextCentered(Theme.Bold, count.ToString(), c, 11.5f, Theme.Ink);
            }
            x += slot + gap;
        }
    }

    // ---------------------------------------------------------------- prompt & dialogue
    private static void DrawPrompt(string prompt, Rectangle r)
    {
        var m = Theme.Measure(Theme.Bold, prompt, 17);
        var box = new Rectangle(r.X + (r.Width - m.X) / 2 - 18, r.Y + r.Height - 150, m.X + 36, 38);
        Raylib.DrawRectangleRounded(box, 1, 10, Theme.Alpha(Theme.Ink, 0.8f));
        Theme.Text(Theme.Bold, prompt, box.X + 18, box.Y + 9, 17, Theme.Enamel);
    }

    private void DrawDialogue(GameSession s, Rectangle r)
    {
        var d = s.Dialogue;
        float w = MathF.Min(820, r.Width - 80), h = 168;
        var box = new Rectangle(r.X + (r.Width - w) / 2, r.Y + r.Height - h - 30, w, h);
        Raylib.DrawRectangleRounded(new Rectangle(box.X + 3, box.Y + 6, box.Width, box.Height), 0.1f, 8, Theme.Alpha(Theme.MalamDeep, 0.6f));
        Raylib.DrawRectangleRounded(box, 0.1f, 8, Theme.Alpha(Theme.Malam, 0.95f));
        Theme.BlirikRim(box, 0.1f, 2.5f);
        // speaker plate on a route-board strip
        string speaker = d.SpeakerName.ToUpperInvariant();
        var sm = Theme.Measure(Theme.Display, speaker, 22);
        var plate = new Rectangle(box.X + 22, box.Y - 18, sm.X + 28 + (d.SpeakerIsAi ? 34 : 0), 36);
        Raylib.DrawRectangleRounded(plate, 0.25f, 6, Theme.Trayek);
        Theme.Text(Theme.Display, speaker, plate.X + 14, plate.Y + 5, 22, Theme.Ink);
        if (d.SpeakerIsAi) Ui.AiChip(plate.X + plate.Width - 36, plate.Y + 10);
        if (d.SpeakerTitle.Length > 0) Theme.Text(Theme.Body, d.SpeakerTitle, plate.X + plate.Width + 12, box.Y + 2, 13, Theme.EnamelDim);

        int reveal = Math.Min(d.Current.Length, (int)d.Reveal);
        string shown = d.Current[..reveal];
        ui.Paragraph(shown, new Rectangle(box.X + 26, box.Y + 32, box.Width - 52, 80), 19, Theme.Enamel);
        if (d.Generating) Theme.Text(Theme.Mono, "…", box.X + box.Width - 40, box.Y + 30, 16, Theme.Trayek);
        if (d.CurrentIsGenerated) Theme.Text(Theme.Body, Loc.T("dlg.generated"), box.X + box.Width - 110, box.Y + 10, 11, Theme.BlirikBright);

        if (d.ShowingChoices)
        {
            float bx = box.X + 26, by = box.Y + h - 52;
            for (int i = 0; i < d.Choices.Length; i++)
            {
                string label = $"{i + 1}. {d.Choices[i]}";
                float bw = Theme.Measure(Theme.Body, label, 16).X + 36;
                if (ui.Button("dlgc" + i, label, new Rectangle(bx, by, bw, 38), i == 0 ? ButtonStyle.Primary : ButtonStyle.Secondary)
                    || Raylib.IsKeyPressed(KeyboardKey.One + i))
                {
                    s.ChooseDialogueOption(i);
                    break;
                }
                bx += bw + 10;
            }
        }
        else
        {
            if (ui.Button("dlgnext", Loc.T("dlg.next") + "  ›", new Rectangle(box.X + box.Width - 140, box.Y + h - 52, 118, 38), ButtonStyle.Primary))
                d.Next();
        }
        ui.Block(box);
    }

    private void DrawDebug(GameSession s, Rectangle r)
    {
        var st = view.Renderer.Stats;
        string text =
            $"FPS {Raylib.GetFPS()}  ·  entitas {s.World.EntityCount}  ·  draw {st.DrawCalls}  ·  instance {st.Instances}  ·  karakter {st.Characters}  ·  culled {st.Culled}\n" +
            $"terrain chunk {st.TerrainChunks}  ·  lampu {st.Lights}  ·  AI aktif {s.Ai.ActiveAgents} / abstrak {s.Ai.AbstractAgents}  ·  fisika {s.Physics.BodyCount}  ·  native {(Akamsi.Native.NativeKernels.IsNativeAvailable ? "Rust" : "C#")}  ·  GC {GC.GetTotalMemory(false) / 1048576} MB";
        var box = new Rectangle(r.X + (r.Width - 900) / 2, r.Y + 12, 900, 48);
        Raylib.DrawRectangleRounded(box, 0.2f, 6, Theme.Alpha(Theme.Ink, 0.8f));
        int i = 0;
        foreach (var line in text.Split('\n')) Theme.Text(Theme.Mono, line, box.X + 12, box.Y + 6 + 18 * i++, 12.5f, Theme.Enamel);
    }
}
