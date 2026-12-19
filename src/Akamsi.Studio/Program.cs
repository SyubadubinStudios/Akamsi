using Akamsi.Client.Audio;
using Akamsi.Core;
using Akamsi.Rendering;
using Akamsi.Studio;
using Akamsi.UI;
using Raylib_cs;

var opts = StudioOptions.Parse(args);
if (opts.DataDir is not null) AkamsiPaths.Override(dataRoot: opts.DataDir);
Log.Initialize(Path.Combine(AkamsiPaths.DataRoot, "logs"), "studio.log");
if (opts.English) Loc.Current = Language.English;

var flags = ConfigFlags.Msaa4xHint | ConfigFlags.ResizableWindow;
if (!opts.Automated) flags |= ConfigFlags.VSyncHint;
if (opts.Automated) flags |= ConfigFlags.HiddenWindow;
Raylib.SetConfigFlags(flags);
Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
Raylib.InitWindow(opts.Width, opts.Height, $"Akamsi Studio {AkamsiInfo.Version}");
if (opts.Automated) Raylib.SetWindowMinSize(1280, 720); else WindowFit.Apply(1280, 720);
Raylib.SetExitKey(KeyboardKey.Null);
if (!opts.Automated) Raylib.SetTargetFPS(120);

int exit = 0;
try
{
    Theme.Load();
    AudioEngine.Initialize(opts.Automated);
    using var assets = new RenderAssets(opts.Quality);
    using var app = new StudioApp(assets, opts);
    exit = opts switch
    {
        { SmokeTest: true } => app.RunSmokeTest(),
        { CaptureDir: not null } => app.RunScreenshotSuite(opts.CaptureDir),
        _ => app.Run(),
    };
}
catch (Exception ex)
{
    Log.Error("Studio", ex.ToString());
    Console.Error.WriteLine(ex);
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
