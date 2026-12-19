using System.Diagnostics;
using System.Numerics;
using Akamsi.AI;
using Akamsi.AI.Llm;
using Akamsi.Client;
using Akamsi.Client.Audio;
using Akamsi.Core;
using Akamsi.Engine;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using Akamsi.Games;
using Akamsi.Games.KampungChaos;
using Akamsi.Offline;
using Akamsi.Rendering;
using Akamsi.UI;
using Raylib_cs;
using Transform = Akamsi.Engine.Transform;

namespace Akamsi.Player;

public enum Screen { Home, Discover, Setup, Connect, Playing, Settings, Credits }

/// <summary>
/// The Player application: launcher with a live 3D kampung behind route-board game cards, AI team setup,
/// gameplay, pause/save, settings and the scrolling credits.
/// </summary>
public sealed partial class PlayerApp : IDisposable
{
    private readonly RenderAssets _assets;
    private readonly PlayerOptions _opts;
    private readonly Ui _ui = new();
    private readonly WorldRenderer _renderer;
    private readonly SaveDatabase _db;
    private readonly LlmSettings _llm;
    private readonly CreditsRoll _credits = new();
    private Screen _screen = Screen.Home;
    private Screen _settingsReturn = Screen.Home;
    private GameView? _backdrop;
    private GameView? _game;
    private int _selected;
    private bool _quit;
    private float _backdropYaw;
    private readonly List<(string Path, SceneDocument Doc)> _creatorScenes = [];

    // Setup state
    private readonly List<CompanionSetup> _team = [.. SessionOptions.DefaultOffline().Companions];
    private int _aiPlayers = 2;
    private Difficulty _aiDifficulty = Difficulty.Normal;
    private bool _genDialogue;
    private string _playerName = "Kamu";
    private string _host = "127.0.0.1";
    private bool _online;
    // online discovery (optional; set AKAMSI_PLATFORM_URL or pass --platform <url>)
    private readonly Akamsi.Client.Platform.PlatformClient? _platformClient;
    private IReadOnlyList<Akamsi.Client.Platform.OnlineExperience> _onlineList = [];
    private Task<IReadOnlyList<Akamsi.Client.Platform.OnlineExperience>>? _discoverTask;
    private Task<Akamsi.Engine.Scene.SceneDocument?>? _downloadTask;
    private string _downloadTitle = "";
    private float _discoverAge, _discoverScroll;
    private bool _discoverFirst = true;
    private SceneDocument? _pendingScene;

    // Settings
    private bool _reduceMotion;
    private float _uiScale = 1f;
    private float _sensitivity = 0.0045f;
    private float _volume = 0.80f;

    public PlayerApp(RenderAssets assets, PlayerOptions opts)
    {
        _assets = assets;
        _opts = opts;
        _renderer = new WorldRenderer(assets);
        Directory.CreateDirectory(AkamsiPaths.DataRoot);
        _db = new SaveDatabase(Path.Combine(AkamsiPaths.DataRoot, "akamsi.db"));
        _llm = LlmSettings.Load(Path.Combine(AkamsiPaths.DataRoot, "llm.json"));
        _llm.EnsureDefaults();
        _llm.ImportFromEnvironment();
        LoadSettings();
        if (opts.English) Loc.Current = Language.English;
        string? platformUrl = opts.Platform ?? Akamsi.Client.Platform.PlatformClient.ConfiguredUrl;
        if (platformUrl is not null && (opts.Platform is not null || !opts.Automated)) _platformClient = new Akamsi.Client.Platform.PlatformClient(platformUrl);
        GameStrings.Register();
        PlayerStrings.Register();
        LoadCreatorScenes();
    }

    // ================================================================== settings persistence
    private void LoadSettings()
    {
        Loc.Current = _db.Get("settings", "lang", "id") == "en" ? Language.English : Language.Indonesian;
        _reduceMotion = _db.Get("settings", "reduceMotion", "0") == "1";
        _uiScale = float.TryParse(_db.Get("settings", "uiScale", "1"), System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : 1f;
        _sensitivity = float.TryParse(_db.Get("settings", "mouse", "0.0045"), System.Globalization.CultureInfo.InvariantCulture, out var m) ? m : 0.0045f;
        _volume = float.TryParse(_db.Get("settings", "volume", "0.8"), System.Globalization.CultureInfo.InvariantCulture, out var v) ? Math.Clamp(v, 0f, 1f) : 0.80f;
        _genDialogue = _db.Get("settings", "genDialogue", "0") == "1";
        _playerName = _db.Get("settings", "name", "Kamu");
        Theme.Scale = _uiScale;
        AudioEngine.MasterVolume = _volume;
    }

    private void SaveSettings()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        _db.Set("settings", "lang", Loc.Current == Language.English ? "en" : "id");
        _db.Set("settings", "reduceMotion", _reduceMotion ? "1" : "0");
        _db.Set("settings", "uiScale", _uiScale.ToString(inv));
        _db.Set("settings", "mouse", _sensitivity.ToString(inv));
        _db.Set("settings", "volume", _volume.ToString(inv));
        _db.Set("settings", "genDialogue", _genDialogue ? "1" : "0");
        _db.Set("settings", "name", _playerName);
    }

    private void LoadCreatorScenes()
    {
        _creatorScenes.Clear();
        string dir = Path.Combine(AkamsiPaths.DataRoot, "scenes");
        if (!Directory.Exists(dir)) return;
        foreach (var f in Directory.EnumerateFiles(dir, "*.akscene").Take(24))
        {
            try { _creatorScenes.Add((f, SceneDocument.Load(f))); }
            catch (Exception ex) { Log.Warn("Player", $"Skipping {Path.GetFileName(f)}: {ex.Message}"); }
        }
    }

    // ================================================================== game lifecycle
    private IReadOnlyList<GameEntry> Games => GameCatalog.All;

    /// <summary>The launcher shows key art when it exists; the live 3D kampung is the fallback.</summary>
    private bool HasKeyArt => _art.TryGet(Games[Math.Clamp(_selected, 0, Games.Count - 1)].Info.Id, out _, out _);

    private void EnsureBackdrop()
    {
        if (_backdrop is not null) return;
        var session = new GameSession(new KampungChaosMode(), new SessionOptions { Headless = true, Seed = 3 });
        session.Load();
        session.Env.TimeOfDay = 16.8f; // golden hour
        session.Env.TimeFlows = false;
        session.Env.Recompute();
        session.World.Get<Renderable>(session.Player).Hidden = true;
        _backdrop = new GameView(session, _renderer, _ui, isBackdrop: true) { InputEnabled = false };
        _backdrop.Camera.Distance = 26;
        _backdrop.Camera.Pitch = 0.28f;
    }

    private void StartGame(GameEntry entry, SceneDocument? scene = null, bool resume = false)
    {
        _game?.Dispose();
        _ui.Toasts.Clear();
        var options = new SessionOptions
        {
            Companions = [.. _team], AiPlayers = _aiPlayers, AiDifficulty = _aiDifficulty, PlayerName = _playerName,
            GenerativeDialogue = _genDialogue, DialogueProvider = _genDialogue ? LlmProviderFactory.Create(_llm.Selected) : null,
        };
        IGameMode mode = scene is not null ? new SandboxMode(scene) : entry.Create!();
        var session = new GameSession(mode, options);
        session.Load(scene);
        _game = new GameView(session, _renderer, _ui) { MouseSensitivity = _sensitivity };
        _game.Camera.ReduceMotion = _reduceMotion;
        if (resume && SaveService.Load(_db, session, 1)) _ui.Toasts.Show(Loc.T("hud.loaded"));
        if (_online)
        {
            var (host, port) = ParseHost(_host);
            _game.ConnectOnline(host, port, _playerName);
        }
        _screen = Screen.Playing;
        Log.Info("Player", $"Started {mode.Info.Id} (online={_online}, companions={_team.Count}, aiPlayers={_aiPlayers}).");
    }

    /// <summary>A mode asked to move to another scene (e.g. the next manasik station): same options, new session.</summary>
    private void TravelTo(IGameMode next)
    {
        var options = _game!.Session.Options;
        _game.Dispose();
        var session = new GameSession(next, options);
        session.Load();
        _game = new GameView(session, _renderer, _ui) { MouseSensitivity = _sensitivity };
        _game.Camera.ReduceMotion = _reduceMotion;
        Log.Info("Player", $"Travelled to {next.Info.Id}.");
    }

    private static (string Host, int Port) ParseHost(string s)
    {
        int colon = s.LastIndexOf(':');
        if (colon > 0 && int.TryParse(s[(colon + 1)..], out int port)) return (s[..colon], port);
        return (s, Akamsi.Networking.Protocol.DefaultPort);
    }

    private void EndGame()
    {
        _game?.Dispose();
        _ui.Toasts.Clear();
        _game = null;
        _screen = Screen.Home;
    }

    // ================================================================== main loop
    public int Run()
    {
        if (_opts.Game is { } gid && GameCatalog.Find(gid) is { Playable: true } g)
        {
            _selected = Games.ToList().IndexOf(g);
            if (_opts.Connect is { } c) { _online = true; _host = c; }
            StartGame(g);
        }
        else if (_opts.ScenePath is { } sp && File.Exists(sp)) StartGame(Games[0], SceneDocument.Load(sp));
        else if (_opts.Connect is { } c) { _online = true; _host = c; _screen = Screen.Connect; }

        while (!Raylib.WindowShouldClose() && !_quit)
        {
            float dt = MathF.Min(Raylib.GetFrameTime(), 0.05f);
            Frame(dt);
        }
        SaveSettings();
        return 0;
    }

    private void Frame(float dt)
    {
        Raylib.SetMouseCursor(MouseCursor.Default);
        Ui.ReduceMotion = _reduceMotion;
        _ui.Begin(dt);
        UpdateWipe(dt);
        if (Raylib.IsKeyPressed(KeyboardKey.F11)) Raylib.ToggleBorderlessWindowed();
        if (Raylib.IsKeyPressed(KeyboardKey.F12)) Screenshot();
        if (_screen == Screen.Playing && _game is not null)
        {
            if (!_game.Paused) _ui.SetAnim("pause-open", 0f);
            if (Raylib.IsKeyPressed(KeyboardKey.Escape) && !_ui.KeyboardCaptured)
            {
                if (_game.Session.Dialogue.Open) _game.Session.Dialogue.Close();
                else _game.Paused = !_game.Paused;
            }
            if (Raylib.IsKeyPressed(KeyboardKey.F5)) QuickSave();
            if (Raylib.IsKeyPressed(KeyboardKey.F9)) QuickLoad();
            _game.Update(_ui, dt);
            if (_game.Session.TravelTo is { } next) TravelTo(next);
        }
        else if (!HasKeyArt)
        {
            EnsureBackdrop();
            _backdropYaw += dt * (_reduceMotion ? 0.01f : 0.04f);
            _backdrop!.Camera.Yaw = _backdropYaw;
            _backdrop.Update(_ui, dt);
            _backdrop.Camera.Follow(new Vector3(0, 2, 2), dt, _backdrop.Session.Terrain);
        }

        // Automated runs draw into a fixed-size offscreen canvas so captures never depend on the OS window size.
        bool offscreen = _opts.Automated;
        int cw = offscreen ? _opts.Width : Raylib.GetScreenWidth(), ch = offscreen ? _opts.Height : Raylib.GetScreenHeight();
        if (offscreen && (_canvas.Id == 0 || _canvas.Texture.Width != cw || _canvas.Texture.Height != ch))
        {
            if (_canvas.Id != 0) Raylib.UnloadRenderTexture(_canvas);
            _canvas = Raylib.LoadRenderTexture(cw, ch);
        }
        Ui.CanvasOverride = offscreen;
        Ui.Canvas = new Vector2(cw, ch);
        var full = new Rectangle(0, 0, cw, ch);
        var activeView = _screen == Screen.Playing && _game is not null ? _game : HasKeyArt ? null : _backdrop;
        activeView?.RenderWorld(cw, ch, dt);

        Raylib.BeginDrawing();
        Raylib.ClearBackground(Theme.Malam);
        if (offscreen) { Raylib.BeginTextureMode(_canvas); Raylib.ClearBackground(Theme.Malam); }
        if (_screen == Screen.Playing && _game is not null)
        {
            _game.Draw(full, dt);
            if (_game.Paused) DrawPause(full);
        }
        else DrawShell(full, dt);
        DrawWipe(full);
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
        else if (_pendingCapture is { } path)
        {
            Rlgl.DrawRenderBatchActive(); // flush 2D batch so the HUD is in the framebuffer
            var img = Raylib.LoadImageFromScreen();
            Raylib.ExportImage(img, path);
            Raylib.UnloadImage(img);
            _pendingCapture = null;
            _ui.Toasts.Show(Loc.T("player.screenshot"));
        }
        Raylib.EndDrawing();
    }

    private RenderTexture2D _canvas;
    private string? _pendingCapture;

    private void QuickSave()
    {
        if (_game is null) return;
        SaveService.Save(_db, _game.Session, 1);
        _db.AddOfflineCoins(_game.Session.Mode.Info.Id, 0);
        _ui.Toasts.Show(Loc.T("hud.saved"));
    }

    private void QuickLoad()
    {
        if (_game is null) return;
        if (SaveService.Load(_db, _game.Session, 1)) _ui.Toasts.Show(Loc.T("hud.loaded"));
        else _ui.Toasts.Show(Loc.T("player.nosave"), accent: Theme.Cabe);
    }

    private void Screenshot()
    {
        string dir = Path.Combine(AkamsiPaths.DataRoot, "screenshots");
        Directory.CreateDirectory(dir);
        _pendingCapture = Path.Combine(dir, $"akamsi_{DateTime.Now:yyyyMMdd_HHmmss}.png");
    }

    private void LaunchStudio()
    {
        string exe = OperatingSystem.IsWindows() ? "AkamsiStudio.exe" : "AkamsiStudio";
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, exe),
            Path.Combine(AkamsiPaths.RepoRoot, "src", "Akamsi.Studio", "bin", "Release", "net10.0", exe),
            Path.Combine(AkamsiPaths.RepoRoot, "src", "Akamsi.Studio", "bin", "Debug", "net10.0", exe),
        ];
        var found = candidates.FirstOrDefault(File.Exists);
        if (found is null) { _ui.Toasts.Show(Loc.T("player.nostudio"), accent: Theme.Cabe); return; }
        Process.Start(new ProcessStartInfo(found) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(found)! });
        _ui.Toasts.Show(Loc.T("player.studioopen"));
    }

    public void Dispose()
    {
        _game?.Dispose();
        _backdrop?.Dispose();
        _art.Dispose();
        _platformClient?.Dispose();
        if (_canvas.Id != 0) Raylib.UnloadRenderTexture(_canvas);
        _renderer.Dispose();
        _db.Dispose();
    }
}
