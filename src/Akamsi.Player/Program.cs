using Akamsi.Client.Audio;
using Akamsi.Core;
using Akamsi.Player;
using Akamsi.Rendering;
using Akamsi.UI;
using Raylib_cs;

var opts = PlayerOptions.Parse(args);
if (opts.DataDir is not null) AkamsiPaths.Override(dataRoot: opts.DataDir);
Log.Initialize(Path.Combine(AkamsiPaths.DataRoot, "logs"), "player.log");
if (opts.English) Loc.Current = Language.English;

var flags = ConfigFlags.Msaa4xHint | ConfigFlags.ResizableWindow;
if (!opts.Automated) flags |= ConfigFlags.VSyncHint;
if (opts.Automated) flags |= ConfigFlags.HiddenWindow;
Raylib.SetConfigFlags(flags);
Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
Raylib.InitWindow(opts.Width, opts.Height, $"{AkamsiInfo.ProductLongName} {AkamsiInfo.Version}");
if (opts.Automated) Raylib.SetWindowMinSize(1024, 640); else WindowFit.Apply(1024, 640);
Raylib.SetExitKey(KeyboardKey.Null);
if (!opts.Automated) Raylib.SetTargetFPS(opts.FpsCap);

int exit = 0;
try
{
    Theme.Load();
    AudioEngine.Initialize(opts.Automated);
    using var assets = new RenderAssets(opts.Quality);
    using var app = new PlayerApp(assets, opts);
    exit = opts switch
    {
        { SmokeTest: true } => app.RunSmokeTest(),
        { ManasikTest: true } => app.RunManasikTest(opts.ManasikShots),
        { GamesTest: true } => app.RunGamesTest(opts.GamesShots),
        { CaptureDir: not null } => app.RunScreenshotSuite(opts.CaptureDir),
        _ => app.Run(),
    };
}
catch (Exception ex)
{
    Log.Error("Player", ex.ToString());
    exit = 1;
}
finally
{
    AudioEngine.Shutdown();
    Theme.Unload();
    Raylib.CloseWindow();
    Log.Shutdown();
}
return exit;
