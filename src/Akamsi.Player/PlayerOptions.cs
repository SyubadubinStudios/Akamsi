using Akamsi.Rendering;

namespace Akamsi.Player;

/// <summary>Command-line options. Run with --help for the list.</summary>
public sealed class PlayerOptions
{
    public int Width = 1600, Height = 900, FpsCap = 120;
    public bool SmokeTest;
    public string? CaptureDir;
    public bool ManasikTest;
    public string? ManasikShots;
    public bool GamesTest;
    public string? GamesShots;
    public string? Game;
    public string? ScenePath;
    public string? Connect;
    public string? Platform;
    public bool English;
    public string? DataDir;
    public QualityLevel Quality = QualityLevel.High;
    public bool Automated => SmokeTest || CaptureDir is not null || ManasikTest || GamesTest;

    public static PlayerOptions Parse(string[] args)
    {
        var o = new PlayerOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string? Next() => i + 1 < args.Length ? args[++i] : null;
            switch (a.ToLowerInvariant())
            {
                case "--smoke-test": o.SmokeTest = true; break;
                case "--capture-screenshots": o.CaptureDir = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? Next() : "docs/screenshots"; break;
                case "--manasik-test": o.ManasikTest = true; o.ManasikShots = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? Next() : null; break;
                case "--games-test": o.GamesTest = true; o.GamesShots = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? Next() : null; break;
                case "--game": o.Game = Next(); break;
                case "--scene": o.ScenePath = Next(); break;
                case "--connect": o.Connect = Next(); break;
                case "--platform": o.Platform = Next(); break;
                case "--lang": o.English = Next()?.StartsWith("en", StringComparison.OrdinalIgnoreCase) == true; break;
                case "--data-dir": o.DataDir = Next(); break;
                case "--quality": o.Quality = Enum.TryParse<QualityLevel>(Next(), true, out var q) ? q : QualityLevel.High; break;
                case "--size":
                    var parts = Next()?.Split('x');
                    if (parts is { Length: 2 } && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h)) { o.Width = w; o.Height = h; }
                    break;
                case "--help" or "-h" or "/?":
                    Console.WriteLine("""
                        Akamsi Player
                          --game <id>                          start a game directly (offline, default AI team), e.g. kampung-chaos
                          --scene <file.akscene>              play a creator scene in sandbox mode
                          --connect <host[:port]>             join a dedicated server
                          --platform <url>                    browse online worlds from an Akamsi platform (or AKAMSI_PLATFORM_URL)
                          --lang en                           English UI (default: Bahasa Indonesia)
                          --quality <low|medium|high>         graphics quality
                          --size 1600x900                     window size
                          --data-dir <path>                   saves/logs/settings location
                          --smoke-test                        run every playable game headless, exit 0 on success
                          --capture-screenshots [dir]         render the docs screenshot set (default docs/screenshots)
                          --manasik-test [dir]                play the whole umrah and hajj end to end (optional screenshots)
                          --games-test [dir]                  play the core loop of the six M13 games (optional screenshots)
                        """);
                    Environment.Exit(0);
                    break;
            }
        }
        return o;
    }
}
