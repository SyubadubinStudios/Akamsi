using Akamsi.Rendering;

namespace Akamsi.Studio;

public sealed class StudioOptions
{
    public int Width = 1600, Height = 900;
    public string? OpenPath, Template, CaptureDir;
    public bool SmokeTest, English;
    public QualityLevel Quality = QualityLevel.High;
    public string? DataDir;
    public bool Automated => SmokeTest || CaptureDir is not null;

    public static StudioOptions Parse(string[] args)
    {
        var o = new StudioOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            switch (a)
            {
                case "--smoke-test": o.SmokeTest = true; break;
                case "--capture-screenshots": o.CaptureDir = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? Next() : "docs/screenshots"; break;
                case "--template": o.Template = Next(); break;
                case "--lang": o.English = Next() == "en"; break;
                case "--data-dir": o.DataDir = Next(); break;
                case "--quality": o.Quality = Enum.TryParse<QualityLevel>(Next(), true, out var q) ? q : QualityLevel.High; break;
                case "--size":
                    var parts = (Next() ?? "").Split('x');
                    if (parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h)) { o.Width = w; o.Height = h; }
                    break;
                case "--help" or "-h":
                    Console.WriteLine("AkamsiStudio [scene.akscene] [--template kampung-chaos|malam-jumat|blank] [--lang en] [--size 1600x900] [--quality low|medium|high] [--data-dir DIR] [--smoke-test] [--capture-screenshots DIR]");
                    Environment.Exit(0);
                    break;
                default:
                    if (!a.StartsWith("--") && a.EndsWith(".akscene", StringComparison.OrdinalIgnoreCase)) o.OpenPath = a;
                    break;
            }
        }
        if (o.Template == "blank") o.Template = null;
        return o;
    }
}
