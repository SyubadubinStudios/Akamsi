using System.Globalization;
using System.Numerics;
using Akamsi.Core;
using Akamsi.Engine.Scene;
using Akamsi.UI;
using Raylib_cs;

namespace Akamsi.Studio;

public sealed partial class StudioApp
{
    private int _inspectedId = -2;
    private string _nameBuf = "", _propKey = "", _propVal = "", _scriptBuf = "";
    private readonly TextEditState _dialogueEdit = new();
    private bool _editOpen;
    private string _worldName = "", _worldDesc = "";

    // ================================================================== left: hierarchy / prefabs
    private void DrawLeft(Rectangle r)
    {
        Raylib.DrawRectangleRec(r, Theme.Malam);
        Raylib.DrawRectangle((int)(r.X + r.Width - 1), (int)r.Y, 1, (int)r.Height, Theme.Alpha(Theme.Enamel, 0.08f));
        _ui.Block(r);
        _leftTab = _ui.Tabs("lefttabs", [Loc.T("studio.hierarchy"), Loc.T("studio.prefabs")], _leftTab, new Rectangle(r.X + 12, r.Y + 12, r.Width - 24, 34));
        _ui.TextField("filter", ref _filter, new Rectangle(r.X + 12, r.Y + 56, r.Width - 24, 34), Loc.T("studio.search"));
        var list = new Rectangle(r.X + 6, r.Y + 100, r.Width - 12, r.Height - 106);
        _ui.PushClip(list);
        string f = _filter.Trim();
        const float rowH = 34;
        if (_leftTab == 0)
        {
            var items = _scene.Doc.Objects.Where(o => f.Length == 0 || _scene.DisplayName(o).Contains(f, StringComparison.OrdinalIgnoreCase) || o.Prefab.Contains(f, StringComparison.OrdinalIgnoreCase)).ToList();
            if (_ui.Hover(list)) _hierScroll -= _ui.Wheel * 60;
            _hierScroll = Math.Clamp(_hierScroll, 0, MathF.Max(0, items.Count * rowH - list.Height + 8));
            float y = list.Y - _hierScroll;
            foreach (var o in items)
            {
                if (y > list.Y - rowH && y < list.Y + list.Height)
                {
                    var def = PrefabCatalog.Get(o.Prefab);
                    Color dot = def?.Category switch
                    {
                        PrefabCategory.Character => Theme.Trayek,
                        PrefabCategory.Gameplay => Theme.BlirikBright,
                        PrefabCategory.Horror => Theme.Cabe,
                        PrefabCategory.Light => new Color(255, 214, 140, 255),
                        _ => Theme.Alpha(Theme.Enamel, 0.35f),
                    };
                    string trailing = o.Script is not null ? "C#" : $"#{o.Id}";
                    if (_ui.Row("h" + o.Id, _scene.DisplayName(o), new Rectangle(list.X + 6, y, list.Width - 12, rowH - 4), o.Id == _selected, trailing, dot))
                    {
                        _selected = o.Id;
                        _pivot = _scene.WorldPosition(o);
                        _tab = RightTab.Inspector;
                        LoadInspector();
                    }
                }
                y += rowH;
            }
            if (items.Count == 0) _ui.Paragraph(Loc.T("studio.emptyhier"), new Rectangle(list.X + 12, list.Y + 8, list.Width - 24, 80), 14, Theme.EnamelDim);
        }
        else
        {
            var groups = PrefabCatalog.All.Where(p => !p.EditorOnly || p.Id is "spawn_player")
                .Where(p => f.Length == 0 || p.Name.Contains(f, StringComparison.OrdinalIgnoreCase) || p.Id.Contains(f, StringComparison.OrdinalIgnoreCase))
                .GroupBy(p => p.Category).OrderBy(g => g.Key).ToList();
            float total = groups.Sum(g => 30 + g.Count() * rowH);
            if (_ui.Hover(list)) _paletteScroll -= _ui.Wheel * 60;
            _paletteScroll = Math.Clamp(_paletteScroll, 0, MathF.Max(0, total - list.Height + 8));
            float y = list.Y - _paletteScroll;
            foreach (var g in groups)
            {
                _ui.Eyebrow(Loc.T("studio.cat." + g.Key.ToString().ToLowerInvariant()), list.X + 12, y + 10);
                y += 30;
                foreach (var p in g)
                {
                    if (y > list.Y - rowH && y < list.Y + list.Height)
                        if (_ui.Row("p" + p.Id, p.Name, new Rectangle(list.X + 6, y, list.Width - 12, rowH - 4), _placePrefab == p.Id, p.Light is not null ? Loc.T("studio.light") : null))
                        {
                            _placePrefab = p.Id;
                            _tool = Tool.Place;
                        }
                    y += rowH;
                }
            }
        }
        _ui.PopClip();
    }

    // ================================================================== right panel
    private void DrawRight(Rectangle r)
    {
        Raylib.DrawRectangleRec(r, Theme.Malam);
        Raylib.DrawRectangle((int)r.X, (int)r.Y, 1, (int)r.Height, Theme.Alpha(Theme.Enamel, 0.08f));
        _ui.Block(r);
        string[] tabs = [Loc.T("studio.inspector"), Loc.T("studio.tab.prompt"), Loc.T("studio.script"), Loc.T("studio.world"), Loc.T("studio.publish")];
        _tab = (RightTab)_ui.Tabs("righttabs", tabs, (int)_tab, new Rectangle(r.X + 12, r.Y + 12, r.Width - 24, 34));
        var body = new Rectangle(r.X + 16, r.Y + 60, r.Width - 32, r.Height - 72);
        switch (_tab)
        {
            case RightTab.Inspector: DrawInspector(body); break;
            case RightTab.Prompt: DrawPrompt(body); break;
            case RightTab.Script: DrawScripts(body); break;
            case RightTab.World: DrawWorld(body); break;
            case RightTab.Publish: DrawPublish(body); break;
        }
        // An edit "session" ends when nothing is being dragged or typed: the next change starts a new undo step.
        if (!_ui.MouseDown && _ui.Focus == 0) _editOpen = false;
    }

    /// <summary>Records one undo step for a run of inspector edits (one slider drag, one typing session).</summary>
    private void BeginEdit()
    {
        if (_editOpen) return;
        _scene.Checkpoint();
        _editOpen = true;
    }

    private void LoadInspector()
    {
        var o = _scene.Doc.Find(_selected);
        _inspectedId = o?.Id ?? -1;
        _nameBuf = o?.Name ?? "";
        _scriptBuf = o?.Script ?? "";
        _dialogueEdit.Text = (o?.Dialogue ?? "").Replace('|', '\n');
        _propKey = _propVal = "";
    }

    private void DrawInspector(Rectangle b)
    {
        var o = _scene.Doc.Find(_selected);
        if (o is null)
        {
            _ui.Eyebrow(Loc.T("studio.inspector"), b.X, b.Y);
            _ui.Paragraph(Loc.T("studio.noselection"), new Rectangle(b.X, b.Y + 26, b.Width, 120), 15, Theme.EnamelDim);
            DrawShortcutsCard(new Rectangle(b.X, b.Y + 140, b.Width, 250));
            return;
        }
        if (_inspectedId != o.Id) LoadInspector();
        var def = PrefabCatalog.Get(o.Prefab);
        float y = b.Y;
        _ui.Eyebrow($"{def?.Name ?? o.Prefab} · #{o.Id}", b.X, y);
        y += 24;
        Label(Loc.T("studio.name"), b.X, y);
        if (_ui.TextField("insp.name", ref _nameBuf, new Rectangle(b.X, y + 20, b.Width, 34), _scene.DisplayName(o), maxLength: 48))
        { BeginEdit(); o.Name = _nameBuf; _scene.Rebuild(); }
        y += 64;

        float x = o.Position.X, z = o.Position.Z, oy = o.Position.Y, yawDeg = o.Yaw * 180 / MathF.PI, scale = o.Scale;
        float limit = (_scene.Doc.Terrain.Size - 1) * _scene.Doc.Terrain.CellSize * 0.5f - 2;
        float half = (b.Width - 12) / 2;
        bool moved = false;
        moved |= _ui.Slider("insp.x", "X", new Rectangle(b.X, y, half, 44), ref x, -limit, limit, "0.0");
        moved |= _ui.Slider("insp.z", "Z", new Rectangle(b.X + half + 12, y, half, 44), ref z, -limit, limit, "0.0");
        y += 52;
        moved |= _ui.Slider("insp.y", Loc.T("studio.height"), new Rectangle(b.X, y, half, 44), ref oy, -2, 12, "0.00");
        moved |= _ui.Slider("insp.yaw", Loc.T("studio.tool.rotate"), new Rectangle(b.X + half + 12, y, half, 44), ref yawDeg, -180, 180, "0");
        y += 52;
        moved |= _ui.Slider("insp.scale", Loc.T("studio.scale"), new Rectangle(b.X, y, b.Width, 44), ref scale, 0.2f, 5f, "0.00");
        y += 54;
        if (moved)
        {
            BeginEdit();
            o.Position = new Vector3(x, oy, z);
            o.Yaw = yawDeg * MathF.PI / 180;
            o.Scale = scale;
            _scene.Rebuild();
        }

        // tint swatches: kampung palette (paint colors seen on real houses and stalls)
        Label(Loc.T("studio.tint"), b.X, y);
        Vector3[] swatches = [Vector3.One, new(1f, 0.86f, 0.7f), new(0.7f, 0.9f, 0.78f), new(0.72f, 0.84f, 1f), new(1f, 0.75f, 0.72f), new(1f, 0.95f, 0.6f), new(0.85f, 0.78f, 0.95f)];
        for (int i = 0; i < swatches.Length; i++)
        {
            var s = swatches[i];
            var sr = new Rectangle(b.X + i * 40, y + 20, 32, 26);
            Raylib.DrawRectangleRounded(sr, 0.3f, 6, new Color((byte)(s.X * 230), (byte)(s.Y * 230), (byte)(s.Z * 230), (byte)255));
            if (Vector3.Distance(o.Tint, s) < 0.01f) Raylib.DrawRectangleRoundedLinesEx(sr, 0.3f, 6, 2, Theme.Trayek);
            if (_ui.Hover(sr) && _ui.MousePressed) { _scene.Checkpoint(); o.Tint = s; _scene.Rebuild(); }
        }
        y += 58;

        // dialogue lines (one per line; stored '|' separated)
        Label(Loc.T("studio.dialogue"), b.X, y);
        if (_ui.TextArea("insp.dlg", _dialogueEdit, new Rectangle(b.X, y + 20, b.Width, 96), placeholder: Loc.T("studio.dialoguehint")))
        {
            BeginEdit();
            string text = _dialogueEdit.Text.Replace("\r", "").Trim('\n');
            o.Dialogue = text.Length == 0 ? null : text.Replace('\n', '|');
        }
        y += 126;

        Label(Loc.T("studio.behaviour"), b.X, y);
        if (_ui.TextField("insp.script", ref _scriptBuf, new Rectangle(b.X, y + 20, b.Width, 34), Loc.T("studio.behaviourhint"), maxLength: 64))
        { BeginEdit(); o.Script = _scriptBuf.Trim().Length == 0 ? null : _scriptBuf.Trim(); }
        y += 64;

        // properties
        Label(Loc.T("studio.properties"), b.X, y);
        y += 22;
        foreach (var (k, v) in o.Properties.ToList())
        {
            Theme.Text(Theme.Mono, k, b.X + 4, y + 6, 13, Theme.Trayek);
            Theme.Text(Theme.Mono, v.Length > 26 ? v[..26] + "…" : v, b.X + 130, y + 6, 13, Theme.Enamel);
            if (_ui.Button("pdel" + k, "×", new Rectangle(b.X + b.Width - 28, y, 28, 26), ButtonStyle.Ghost))
            { _scene.Checkpoint(); o.Properties.Remove(k); _scene.Rebuild(); }
            y += 28;
        }
        _ui.TextField("insp.pk", ref _propKey, new Rectangle(b.X, y, 120, 32), "place", maxLength: 32);
        _ui.TextField("insp.pv", ref _propVal, new Rectangle(b.X + 126, y, b.Width - 126 - 70, 32), Loc.T("studio.value"), maxLength: 200);
        if (_ui.Button("insp.padd", Loc.T("studio.add"), new Rectangle(b.X + b.Width - 64, y, 64, 32), ButtonStyle.Chip, _propKey.Trim().Length > 0))
        {
            _scene.Checkpoint();
            o.Properties[_propKey.Trim()] = _propVal;
            _propKey = _propVal = "";
            _scene.Rebuild();
        }
        y += 46;

        if (_ui.Button("insp.focus", Loc.T("studio.focus"), new Rectangle(b.X, y, 96, 36))) _pivot = _scene.WorldPosition(o);
        if (_ui.Button("insp.dup", Loc.T("studio.duplicate"), new Rectangle(b.X + 104, y, 118, 36))) Duplicate();
        if (_ui.Button("insp.del", Loc.T("studio.delete"), new Rectangle(b.X + b.Width - 100, y, 100, 36), ButtonStyle.Danger)) DeleteSelected();
    }

    private void DrawShortcutsCard(Rectangle r)
    {
        _ui.Panel(r, rim: true, fill: Theme.Terpal);
        _ui.Eyebrow(Loc.T("studio.shortcuts"), r.X + 16, r.Y + 14);
        (string K, string V)[] rows =
        [
            ("RMB + drag", Loc.T("studio.sc.orbit")), ("RMB + WASD", Loc.T("studio.sc.fly")), ("MMB", Loc.T("studio.sc.pan")),
            ("Q W E R", Loc.T("studio.sc.tools")), ("Ctrl", Loc.T("studio.sc.snap")), ("Ctrl+D / Del", Loc.T("studio.sc.dupdel")),
            ("Ctrl+Z / Ctrl+Y", Loc.T("studio.undo") + " / " + Loc.T("studio.redo")), ("F5", Loc.T("studio.playtest")),
        ];
        float y = r.Y + 40;
        foreach (var (k, v) in rows)
        {
            Theme.Text(Theme.Mono, k, r.X + 16, y, 13, Theme.Trayek);
            Theme.Text(Theme.Body, v, r.X + 170, y, 13, Theme.Enamel);
            y += 24;
        }
    }

    private static void Label(string text, float x, float y) => Theme.Text(Theme.Bold, text, x, y, 13, Theme.EnamelDim);

    // ================================================================== world tab
    private void DrawWorld(Rectangle b)
    {
        var d = _scene.Doc;
        if (_worldName.Length == 0 && _ui.Focus == 0) { _worldName = d.Name; _worldDesc = d.Description; }
        float y = b.Y;
        Label(Loc.T("studio.worldname"), b.X, y);
        if (_ui.TextField("w.name", ref _worldName, new Rectangle(b.X, y + 20, b.Width, 34), maxLength: 60)) { BeginEdit(); d.Name = _worldName; }
        y += 62;
        Label(Loc.T("studio.description"), b.X, y);
        if (_ui.TextField("w.desc", ref _worldDesc, new Rectangle(b.X, y + 20, b.Width, 34), maxLength: 240)) { BeginEdit(); d.Description = _worldDesc; }
        y += 66;

        _ui.Eyebrow(Loc.T("studio.environment"), b.X, y);
        y += 24;
        var e = d.Environment;
        float tod = e.TimeOfDay, fog = e.FogDensity * 1000, rain = e.Rain, dayLen = e.DayLengthMinutes;
        bool changed = false;
        changed |= _ui.Slider("w.tod", Loc.T("studio.timeofday"), new Rectangle(b.X, y, b.Width, 44), ref tod, 0, 23.99f, "00.0");
        y += 52;
        float half = (b.Width - 12) / 2;
        changed |= _ui.Slider("w.fog", Loc.T("studio.fog"), new Rectangle(b.X, y, half, 44), ref fog, 0, 40, "0");
        changed |= _ui.Slider("w.rain", Loc.T("studio.rain"), new Rectangle(b.X + half + 12, y, half, 44), ref rain, 0, 1, "0.00");
        y += 52;
        changed |= _ui.Slider("w.day", Loc.T("studio.daylength"), new Rectangle(b.X, y, half, 44), ref dayLen, 2, 120, "0");
        bool flows = e.TimeFlows;
        if (_ui.Toggle("w.flows", Loc.T("studio.timeflows"), new Rectangle(b.X + half + 12, y + 8, half, 32), ref flows)) { BeginEdit(); e.TimeFlows = flows; }
        y += 54;
        if (changed)
        {
            BeginEdit();
            e.TimeOfDay = tod; e.FogDensity = fog / 1000; e.Rain = rain; e.DayLengthMinutes = dayLen;
            _scene.Rebuild();
        }
        var skies = Enum.GetValues<SkyPreset>();
        float cw = (b.Width - (skies.Length - 1) * 6) / skies.Length;
        for (int i = 0; i < skies.Length; i++)
        {
            var cr = new Rectangle(b.X + i * (cw + 6), y, cw, 32);
            if (e.Sky == skies[i]) Raylib.DrawRectangleRounded(cr, 0.4f, 6, Theme.Blirik);
            if (_ui.Button("sky" + i, skies[i].ToString(), cr, ButtonStyle.Chip))
            {
                _scene.Checkpoint();
                e.Sky = skies[i];
                (e.TimeOfDay, e.Rain) = skies[i] switch
                {
                    SkyPreset.Pagi => (7.5f, 0f), SkyPreset.Siang => (12.5f, 0f), SkyPreset.Sore => (17.2f, 0f),
                    SkyPreset.Malam => (21.5f, 0f), SkyPreset.Hujan => (15f, 0.8f), _ => (e.TimeOfDay, e.Rain),
                };
                _scene.Rebuild();
            }
        }
        y += 50;

        _ui.Eyebrow(Loc.T("studio.terrain"), b.X, y);
        y += 24;
        var t = d.Terrain;
        float hill = t.HillHeight, flat = t.FlatRadius, water = t.WaterLevel;
        bool tchanged = false;
        tchanged |= _ui.Slider("t.hill", Loc.T("studio.hills"), new Rectangle(b.X, y, half, 44), ref hill, 0, 14, "0.0");
        tchanged |= _ui.Slider("t.flat", Loc.T("studio.flat"), new Rectangle(b.X + half + 12, y, half, 44), ref flat, 8, 120, "0");
        y += 52;
        tchanged |= _ui.Slider("t.water", Loc.T("studio.water"), new Rectangle(b.X, y, half, 44), ref water, -4, 2, "0.0");
        if (_ui.Button("t.seed", Loc.T("studio.reroll", t.Seed.ToString(CultureInfo.InvariantCulture)), new Rectangle(b.X + half + 12, y + 8, half, 36)))
        {
            _scene.Checkpoint();
            t.Seed = (uint)Random.Shared.Next(1, 99999);
            _scene.Rebuild();
        }
        y += 56;
        if (tchanged)
        {
            BeginEdit();
            t.HillHeight = hill; t.FlatRadius = flat; t.WaterLevel = water;
            _scene.Rebuild();
        }
        Theme.Text(Theme.Body, Loc.T("studio.paths", t.Paths.Count), b.X, y + 8, 14, Theme.EnamelDim);
        if (_ui.Button("t.clearpaths", Loc.T("studio.clearpaths"), new Rectangle(b.X + b.Width - 150, y, 150, 34), ButtonStyle.Ghost, t.Paths.Count > 0))
        {
            _scene.Checkpoint();
            t.Paths.Clear();
            _scene.Rebuild();
        }
        y += 48;

        if (d.StoryNotes.Count > 0)
        {
            _ui.Eyebrow(Loc.T("studio.story"), b.X, y);
            y += 22;
            foreach (var note in d.StoryNotes.TakeLast(4))
                y += _ui.Paragraph("· " + note, new Rectangle(b.X, y, b.Width, 200), 13, Theme.Enamel) + 6;
        }
    }
}
