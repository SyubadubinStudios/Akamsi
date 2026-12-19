using System.Numerics;
using System.Runtime.InteropServices;
using Akamsi.AI.Llm;
using Akamsi.Client;
using Akamsi.Core;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using Akamsi.Games;
using Akamsi.Rendering;
using Akamsi.UI;
using Raylib_cs;

namespace Akamsi.Studio;

public enum Tool { Select, Move, Rotate, Place, Path }
public enum RightTab { Inspector, Prompt, Script, World, Publish }

/// <summary>
/// Akamsi Studio. Layout: top bar (file, undo, tools, playtest), left (hierarchy / prefab palette), center 3D viewport,
/// right (inspector · Build with Prompt · scripts · world settings), status bar with the credit line.
/// </summary>
public sealed partial class StudioApp : IDisposable
{
    private const float TopH = 58, LeftW = 292, RightW = 452, StatusH = 30;

    private readonly RenderAssets _assets;
    private readonly WorldRenderer _renderer;
    private readonly Ui _ui = new();
    private readonly StudioOptions _opts;
    private readonly LlmSettings _llm;
    private EditorScene _scene;
    private readonly CameraRig _cam = new() { Distance = 34, Pitch = 0.62f, Yaw = 0.6f };
    private Vector3 _pivot;
    private Tool _tool = Tool.Select;
    private RightTab _tab = RightTab.Inspector;
    private int _selected = -1, _hovered = -1;
    private string? _placePrefab;
    private int _leftTab;
    private string _filter = "";
    private float _hierScroll, _paletteScroll;
    private GameView? _playtest;
    private Rectangle _viewRect;
    private RenderTexture2D _canvas;
    private string? _pendingCapture;
    private bool _quit;
    private string _openPath = "";

    public StudioApp(RenderAssets assets, StudioOptions opts)
    {
        _assets = assets;
        _opts = opts;
        _renderer = new WorldRenderer(assets);
        GameStrings.Register();
        StudioStrings.Register();
        Directory.CreateDirectory(ScenesDir);
        _llm = LlmSettings.Load(Path.Combine(AkamsiPaths.DataRoot, "llm.json"));
        _llm.EnsureDefaults();
        _llm.ImportFromEnvironment();
        _scene = opts.OpenPath is { } p && File.Exists(p)
            ? new EditorScene(SceneDocument.Load(p), null) { FilePath = p }
            : EditorScene.FromTemplate(opts.Template ?? "kampung-chaos");
        _openPath = Path.Combine(ScenesDir, "dunia-saya.akscene");
        LoadScriptEditor();
    }

    public static string ScenesDir => Path.Combine(AkamsiPaths.DataRoot, "scenes");

    // ================================================================== loop
    public int Run()
    {
        while (!Raylib.WindowShouldClose() && !_quit) Frame(MathF.Min(Raylib.GetFrameTime(), 0.05f));
        return 0;
    }

    private void Frame(float dt)
    {
        Raylib.SetMouseCursor(MouseCursor.Default);
        _ui.Begin(dt);
        bool offscreen = _opts.Automated;
        int cw = offscreen ? _opts.Width : Raylib.GetScreenWidth(), ch = offscreen ? _opts.Height : Raylib.GetScreenHeight();
        if (offscreen && (_canvas.Id == 0 || _canvas.Texture.Width != cw || _canvas.Texture.Height != ch))
        {
            if (_canvas.Id != 0) Raylib.UnloadRenderTexture(_canvas);
            _canvas = Raylib.LoadRenderTexture(cw, ch);
        }
        Ui.CanvasOverride = offscreen;
        Ui.Canvas = new Vector2(cw, ch);
        _viewRect = new Rectangle(LeftW, TopH, cw - LeftW - RightW, ch - TopH - StatusH);

        HandleDroppedFiles();
        HandleShortcuts();
        PumpPrompt();
        PumpPublish();
        PumpDiagnostics(dt);

        if (_playtest is not null)
        {
            _playtest.Update(_ui, dt);
            if (_playtest.Session.TravelTo is { } next)
            {
                var options = _playtest.Session.Options;
                _playtest.Dispose();
                var session = new GameSession(next, options);
                session.Load();
                _playtest = new GameView(session, _renderer, _ui);
            }
            _playtest.RenderWorld((int)_viewRect.Width, (int)_viewRect.Height, dt);
        }
        else
        {
            UpdateViewport(dt);
            var opt = new RenderOptions
            {
                ShowEditorMarkers = true, ShowGrid = _tool is Tool.Place or Tool.Path,
                Selected = _scene.ById.GetValueOrDefault(_selected), Hovered = _scene.ById.GetValueOrDefault(_hovered), PostProcess = true,
            };
            _renderer.RenderOffscreen(_scene.World, _scene.Terrain, _scene.Env, _cam, (int)_viewRect.Width, (int)_viewRect.Height, opt, dt);
        }

        Raylib.BeginDrawing();
        Raylib.ClearBackground(Theme.MalamDeep);
        if (offscreen) { Raylib.BeginTextureMode(_canvas); Raylib.ClearBackground(Theme.MalamDeep); }

        if (_playtest is not null) _playtest.Draw(_viewRect, dt);
        else
        {
            _renderer.Composite(_viewRect, _scene.Env, true);
            DrawViewportOverlay();
        }
        DrawTopBar(cw);
        DrawLeft(new Rectangle(0, TopH, LeftW, ch - TopH - StatusH));
        DrawRight(new Rectangle(cw - RightW, TopH, RightW, ch - TopH - StatusH));
        DrawStatus(new Rectangle(0, ch - StatusH, cw, StatusH));
        _ui.End();

        if (offscreen)
        {
            Raylib.EndTextureMode();
            Raylib.DrawTexturePro(_canvas.Texture, new Rectangle(0, 0, cw, -ch), new Rectangle(0, 0, Raylib.GetScreenWidth(), Raylib.GetScreenHeight()), Vector2.Zero, 0, Color.White);
            if (_pendingCapture is { } path)
            {
                var img = Raylib.LoadImageFromTexture(_canvas.Texture);
                Raylib.ImageFlipVertical(ref img);
                Raylib.ExportImage(img, path);
                Raylib.UnloadImage(img);
                _pendingCapture = null;
            }
        }
        Raylib.EndDrawing();
    }

    // ================================================================== top bar
    private void DrawTopBar(float width)
    {
        var bar = new Rectangle(0, 0, width, TopH);
        Raylib.DrawRectangleRec(bar, Theme.MalamDeep);
        Raylib.DrawRectangle(0, (int)TopH - 1, (int)width, 1, Theme.Alpha(Theme.Enamel, 0.08f));
        _ui.Block(bar);
        Theme.Text(Theme.Display, "AKAMSI", 18, 10, 30, Theme.Trayek);
        Theme.Text(Theme.Bold, "STUDIO", 132, 20, 13, Theme.Enamel);
        float x = 214;
        float y = 11, h = 36;
        bool B(string id, string label, float w, ButtonStyle st = ButtonStyle.Secondary, bool enabled = true, string? tip = null)
        {
            var r = new Rectangle(x, y, w, h);
            bool c = _ui.Button(id, label, r, st, enabled);
            if (tip is not null) _ui.Tooltip(r, tip);
            x += w + 8;
            return c;
        }
        if (B("tnew", Loc.T("studio.new"), 70, tip: "Ctrl+N")) NewScene(null);
        if (B("tkc", "KC", 46, ButtonStyle.Chip, tip: Loc.T("studio.template") + ": Kampung Chaos")) NewScene("kampung-chaos");
        if (B("tmj", "MJ", 46, ButtonStyle.Chip, tip: Loc.T("studio.template") + ": Malam Jumat")) NewScene("malam-jumat");
        if (B("tsave", Loc.T("menu.save"), 80, tip: "Ctrl+S")) Save();
        x += 6;
        if (B("tundo", Loc.T("studio.undo"), 80, enabled: _scene.CanUndo, tip: "Ctrl+Z")) { _scene.Undo(); SyncSelection(); }
        if (B("tredo", Loc.T("studio.redo"), 80, enabled: _scene.CanRedo, tip: "Ctrl+Y")) { _scene.Redo(); SyncSelection(); }
        x += 14;
        // right cluster first, so the tools can shrink to the space that is left (1280 px windows)
        float rx = width - 16;
        var lang = new Rectangle(rx - 80, y, 80, h);
        if (_ui.Button("tlang", Loc.Current == Language.Indonesian ? "ID · en" : "id · EN", lang, ButtonStyle.Chip)) Loc.Toggle();
        var play = new Rectangle(lang.X - 170, y, 160, h);
        if (_playtest is null)
        {
            if (_ui.Button("tplay", Loc.T("studio.playtest") + "  (F5)", play, ButtonStyle.Primary)) StartPlaytest();
        }
        else if (_ui.Button("tstop", Loc.T("studio.stop") + "  (F5)", play, ButtonStyle.Danger)) StopPlaytest();

        (Tool T, string Key, string Hot)[] tools = [(Tool.Select, "studio.tool.select", "Q"), (Tool.Move, "studio.tool.move", "W"), (Tool.Rotate, "studio.tool.rotate", "E"), (Tool.Path, "studio.tool.path", "R")];
        float toolW = Math.Clamp((play.X - 16 - x) / tools.Length - 6, 58, 92);
        foreach (var (t, key, hot) in tools)
        {
            var r = new Rectangle(x, y, toolW, h);
            if (_tool == t) Raylib.DrawRectangleRounded(r, 0.3f, 6, Theme.Blirik);
            if (_ui.Button("tool" + key, Loc.T(key), r, ButtonStyle.Ghost)) { _tool = t; _placePrefab = null; }
            _ui.Tooltip(r, $"{Loc.T(key)} ({hot})");
            x += toolW + 6;
        }

        // scene name between the tools and Play, only when it fits
        string title = (_scene.Dirty ? "• " : "") + _scene.Doc.Name;
        var tm = Theme.Measure(Theme.Bold, title, 15);
        float tx = play.X - tm.X - 18;
        if (tx >= x + 8) Theme.Text(Theme.Bold, title, tx, y + 9, 15, _scene.Dirty ? Theme.Trayek : Theme.EnamelDim);
    }

    private void DrawStatus(Rectangle r)
    {
        Raylib.DrawRectangleRec(r, Theme.MalamDeep);
        _ui.Block(r);
        var st = _renderer.Stats;
        string left = $"{(_scene.Dirty ? "• " : "")}{_scene.Doc.Name} · {_scene.Doc.Objects.Count} {Loc.T("studio.objects")} · {_scene.Doc.Scripts.Count} {Loc.T("studio.scripts")} · {Raylib.GetFPS()} FPS · draw {st.DrawCalls} · inst {st.Instances} · " +
                      (Akamsi.Native.NativeKernels.IsNativeAvailable ? "native Rust" : "managed C#");
        Theme.Text(Theme.Mono, left, r.X + 14, r.Y + 8, 12, Theme.Alpha(Theme.Enamel, 0.6f));
        string credit = AkamsiInfo.CreatedBy;
        var m = Theme.Measure(Theme.Body, credit, 12);
        Theme.Text(Theme.Body, credit, r.X + r.Width - m.X - 14, r.Y + 8, 12, Theme.Alpha(Theme.Enamel, 0.55f));
    }

    // ================================================================== file ops
    private void NewScene(string? template)
    {
        StopPlaytest();
        var fresh = EditorScene.FromTemplate(template);
        _scene.Replace(fresh.Doc, template, null);
        _selected = -1;
        _pivot = Vector3.Zero;
        LoadScriptEditor();
        _ui.Toasts.Show(Loc.T("studio.created", _scene.Doc.Name));
    }

    private void Save()
    {
        string path = _scene.FilePath ?? Path.Combine(ScenesDir, Slug(_scene.Doc.Name) + ".akscene");
        CommitScriptEditor();
        _scene.Doc.Save(path);
        _scene.FilePath = path;
        _scene.MarkSaved();
        _ui.Toasts.Show(Loc.T("studio.saved", Path.GetFileName(path)));
    }

    private void Open(string path)
    {
        try
        {
            StopPlaytest();
            _scene.Replace(SceneDocument.Load(path), null, path);
            _selected = -1;
            LoadScriptEditor();
            _ui.Toasts.Show(Loc.T("studio.opened", Path.GetFileName(path)));
        }
        catch (Exception ex) { _ui.Toasts.Show(ex.Message, accent: Theme.Cabe); }
    }

    private static string Slug(string s)
    {
        var chars = s.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
        string slug = new string(chars).Trim('-');
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Length == 0 ? "dunia" : slug;
    }

    // ================================================================== playtest
    private void StartPlaytest()
    {
        if (_playtest is not null) return;
        CommitScriptEditor();
        var doc = _scene.Doc.Clone();
        var entry = _scene.TemplateId is null ? null : GameCatalog.Find(_scene.TemplateId);
        IGameMode mode = entry?.Create is { } create ? create() : new SandboxMode(doc);
        var session = new GameSession(mode, SessionOptions.DefaultOffline());
        try
        {
            session.Load(doc);
        }
        catch (Exception ex)
        {
            _ui.Toasts.Show(ex.Message, accent: Theme.Cabe);
            session.Dispose();
            return;
        }
        _playtest = new GameView(session, _renderer, _ui);
        if (session.ScriptResult is { Success: false } sr)
            _ui.Toasts.Show(Loc.T("studio.scripterrors", sr.Diagnostics.Count(d => d.IsError)), 4, Theme.Cabe);
    }

    private void StopPlaytest()
    {
        if (_playtest is null) return;
        _playtest.Dispose();
        _playtest = null;
    }

    // ================================================================== input
    private void HandleShortcuts()
    {
        if (_ui.KeyboardCaptured) return;
        bool ctrl = Ui.Ctrl;
        if (Raylib.IsKeyPressed(KeyboardKey.F5)) { if (_playtest is null) StartPlaytest(); else StopPlaytest(); }
        if (_playtest is not null)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Escape)) StopPlaytest();
            return;
        }
        if (ctrl && Raylib.IsKeyPressed(KeyboardKey.S)) Save();
        if (ctrl && Raylib.IsKeyPressed(KeyboardKey.N)) NewScene(null);
        if (ctrl && Raylib.IsKeyPressed(KeyboardKey.Z)) { _scene.Undo(); SyncSelection(); }
        if (ctrl && Raylib.IsKeyPressed(KeyboardKey.Y)) { _scene.Redo(); SyncSelection(); }
        if (ctrl && Raylib.IsKeyPressed(KeyboardKey.D)) Duplicate();
        if (!ctrl)
        {
            if (Raylib.IsKeyPressed(KeyboardKey.Q)) _tool = Tool.Select;
            if (Raylib.IsKeyPressed(KeyboardKey.W) && !Raylib.IsMouseButtonDown(MouseButton.Right)) _tool = Tool.Move;
            if (Raylib.IsKeyPressed(KeyboardKey.E) && !Raylib.IsMouseButtonDown(MouseButton.Right)) _tool = Tool.Rotate;
            if (Raylib.IsKeyPressed(KeyboardKey.R)) _tool = Tool.Path;
            if (Raylib.IsKeyPressed(KeyboardKey.F) && _scene.Doc.Find(_selected) is { } sel) _pivot = _scene.WorldPosition(sel);
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Delete)) DeleteSelected();
        if (Raylib.IsKeyPressed(KeyboardKey.Escape)) { _placePrefab = null; if (_tool == Tool.Place) _tool = Tool.Select; }
    }

    private unsafe void HandleDroppedFiles()
    {
        if (!Raylib.IsFileDropped()) return;
        var list = Raylib.LoadDroppedFiles();
        var paths = new List<string>();
        for (int i = 0; i < list.Count; i++) paths.Add(Marshal.PtrToStringUTF8((nint)list.Paths[i]) ?? "");
        Raylib.UnloadDroppedFiles(list);
        foreach (var p in paths.Where(File.Exists))
        {
            string ext = Path.GetExtension(p).ToLowerInvariant();
            if (ext == ".akscene") { Open(p); continue; }
            if (ext == ".cs" && _tab == RightTab.Script) { AddScriptFromFile(p); continue; }
            AttachFile(p); // images, PDFs, stories, notes, scripts → Build with Prompt references
            _tab = RightTab.Prompt;
        }
    }

    // ================================================================== edits
    private void SyncSelection()
    {
        if (_scene.Doc.Find(_selected) is null) _selected = -1;
        LoadScriptEditor();
    }

    private void DeleteSelected()
    {
        if (_scene.Doc.Find(_selected) is not { } o) return;
        _scene.Checkpoint();
        _scene.Doc.Objects.Remove(o);
        _scene.Rebuild();
        _selected = -1;
    }

    private void Duplicate()
    {
        if (_scene.Doc.Find(_selected) is not { } o) return;
        _scene.Checkpoint();
        var copy = _scene.Doc.Add(o.Prefab, o.Position + new Vector3(2.5f, 0, 0), o.Yaw, o.Scale, o.Name.Length > 0 ? o.Name + " (2)" : null);
        copy.Tint = o.Tint; copy.Dialogue = o.Dialogue; copy.Script = o.Script;
        foreach (var kv in o.Properties) copy.Properties[kv.Key] = kv.Value;
        _scene.Rebuild();
        _selected = copy.Id;
    }

    public void Dispose()
    {
        _promptCts?.Cancel();
        StopPlaytest();
        _platform?.Dispose();
        if (_canvas.Id != 0) Raylib.UnloadRenderTexture(_canvas);
        _renderer.Dispose();
    }
}
