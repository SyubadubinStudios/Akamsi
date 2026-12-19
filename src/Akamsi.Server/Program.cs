using Akamsi.Core;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using Akamsi.Games;
using Akamsi.Networking;

// Akamsi dedicated server.
//   AkamsiServer [--game <id>] [--scene <file.akscene>] [--port 27015] [--max-seconds N]
// The world is simulated headless; clients only send input and the server owns positions (server-authoritative).
string gameId = "kampung-chaos";
string? scenePath = null;
int port = Protocol.DefaultPort;
double maxSeconds = 0;
for (int i = 0; i < args.Length; i++)
{
    string? Next() => i + 1 < args.Length ? args[++i] : null;
    switch (args[i].ToLowerInvariant())
    {
        case "--game": gameId = Next() ?? gameId; break;
        case "--scene": scenePath = Next(); break;
        case "--port": port = int.TryParse(Next(), out int p) ? p : port; break;
        case "--max-seconds": maxSeconds = double.TryParse(Next(), System.Globalization.CultureInfo.InvariantCulture, out double s) ? s : 0; break;
        case "--help" or "-h":
            Console.WriteLine("AkamsiServer [--game <id>] [--scene <file>] [--port 27015] [--max-seconds N]");
            Console.WriteLine("Games: " + string.Join(", ", GameCatalog.All.Where(g => g.Playable).Select(g => g.Info.Id)));
            return 0;
    }
}

Console.WriteLine($"{AkamsiInfo.ProductName} Server v{AkamsiInfo.Version} — {AkamsiInfo.CreatedBy}");
GameStrings.Register();
SceneDocument? scene = scenePath is not null && File.Exists(scenePath) ? SceneDocument.Load(scenePath) : null;
IGameMode mode;
if (scene is not null) mode = new SandboxMode(scene);
else if (GameCatalog.Find(gameId) is { Playable: true } entry) mode = entry.Create!();
else { Console.Error.WriteLine($"Unknown or unplayable game '{gameId}'."); return 2; }

var session = new GameSession(mode, new SessionOptions { Headless = true, Companions = [], AiPlayers = 0 });
session.Load(scene);
using var server = new GameServer(scene?.Name ?? mode.Info.Id, session.Terrain, session.Collision, session.SpawnPoint)
{
    ChatFilter = t => ChatFilter.Clean(t),
};
if (!server.Start(port)) return 1;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
if (maxSeconds > 0) cts.CancelAfter(TimeSpan.FromSeconds(maxSeconds));
Console.WriteLine($"Serving '{server.SceneName}' on UDP {port}. Ctrl+C to stop.");
server.Run(cts.Token);
Console.WriteLine($"Stopped after {server.Tick} ticks.");
return 0;
