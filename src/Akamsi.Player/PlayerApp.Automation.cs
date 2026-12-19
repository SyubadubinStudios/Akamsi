using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Gameplay;
using Akamsi.Games;
using Raylib_cs;
using Transform = Akamsi.Engine.Transform;

namespace Akamsi.Player;

public sealed partial class PlayerApp
{
    private string? _captureTo;
    private const float FixedDt = 1f / 60f;

    private void Frames(int n, Action? each = null)
    {
        for (int i = 0; i < n; i++)
        {
            each?.Invoke();
            FrameCapturing(FixedDt, i == n - 1 ? _captureTo : null);
        }
        _captureTo = null;
    }

    private void FrameCapturing(float dt, string? capturePath)
    {
        if (capturePath is not null) _pendingCapture = capturePath;
        Frame(dt);
    }

    /// <summary>Runs each playable game headless for a while, exercising AI, physics, interaction, scripts, save/load.</summary>
    public int RunSmokeTest()
    {
        int failures = 0;
        Frames(30); // launcher
        _screen = Screen.Setup;
        Frames(10);
        foreach (var g in Games.Where(g => g.Playable))
        {
            try
            {
                StartGame(g);
                var s = _game!.Session;
                Frames(240, () =>
                {
                    // walk forward and occasionally interact so input paths run
                    Raylib.SetMousePosition(800, 450);
                });
                // talk to the nearest character with dialogue
                Entity npc = Entity.Null;
                s.World.Query<CharacterRef, Interactable>((Entity e, ref CharacterRef c, ref Interactable i) => { if (npc == Entity.Null && i.Enabled) npc = e; });
                if (npc != Entity.Null) s.Interact(s.Player, npc);
                Frames(30);
                if (s.Dialogue.Open) { while (s.Dialogue.Open && !s.Dialogue.ShowingChoices && s.Dialogue.Next()) { } if (s.Dialogue.ShowingChoices) s.ChooseDialogueOption(0); }
                s.CommandCompanions(AiCommand.Fetch);
                Frames(240);
                var before = s.CaptureSave().ToJson();
                SaveService.Save(_db, s, 9);
                if (!SaveService.Load(_db, s, 9)) throw new InvalidOperationException("save slot 9 did not load");
                _db.DeleteSlot(g.Info.Id, 9);
                int faulted = s.Scripts.Instances.Count(i => i.Faulted);
                if (faulted > 0) throw new InvalidOperationException($"{faulted} script(s) faulted");
                Console.WriteLine($"[smoke] {g.Info.Id}: OK — {s.World.EntityCount} entities, AI {s.Ai.ActiveAgents}+{s.Ai.AbstractAgents}, physics {s.Physics.BodyCount}, " +
                                  $"draw calls {_renderer.Stats.DrawCalls}, save {before.Length} bytes, quests {s.Quests.States.Count}");
                EndGame();
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine($"[smoke] {g.Info.Id}: FAIL — {ex}");
                Log.Error("Smoke", ex.ToString());
                EndGame();
            }
        }
        _screen = Screen.Credits;
        _credits.Reset();
        Frames(20);
        Console.WriteLine(failures == 0 ? "[smoke] all games passed" : $"[smoke] {failures} game(s) failed");
        return failures == 0 ? 0 : 1;
    }

    /// <summary>Renders the documentation screenshot set at the window size (default 1600×900).</summary>
    public int RunScreenshotSuite(string dir)
    {
        dir = Path.GetFullPath(Path.IsPathRooted(dir) ? dir : Path.Combine(AkamsiPaths.RepoRoot, dir));
        Directory.CreateDirectory(dir);
        string Shot(string name) => _captureTo = Path.Combine(dir, $"{name}{(Loc.Current == Language.English ? "-en" : "")}.png");

        _screen = Screen.Home;
        _selected = 0;
        Frames(90);
        Shot("01-launcher"); Frames(2);

        // the "angkot lewat" transition caught mid-pass, and the launcher on Manasik
        _wipeCode = "MJ"; _wipeTitle = "MALAM JUMAT"; _wipeAction = null; _wipeT = 0.40f;
        Shot("01b-transition"); Frames(1);
        _wipeT = -1;
        _selected = 2;
        Frames(90);
        Shot("01c-launcher-manasik"); Frames(2);
        _selected = 1;
        Frames(90);
        Shot("01d-launcher-malam-jumat"); Frames(2);
        _selected = 0;
        Frames(30);

        _screen = Screen.Discover;
        Frames(5);
        if (_platformClient is not null) { int g = 0; while ((_discoverTask is not null || _discoverFirst) && g++ < 300) { Thread.Sleep(10); Frames(1); } _discoverScroll = 10000; Frames(3); }
        Shot("02-discover"); Frames(2);

        _screen = Screen.Setup;
        Frames(5);
        Shot("03-ai-team-setup"); Frames(2);

        // Kampung Chaos gameplay near the warung
        StartGame(GameCatalog.Find("kampung-chaos")!);
        var s = _game!.Session;
        Place(s, new Vector3(4, 0, -2), 0.6f);
        _game.Camera.Yaw = 0.9f; _game.Camera.Distance = 8.5f; _game.Camera.Pitch = 0.3f;
        Frames(200);
        foreach (var c in s.Companions) s.Bubbles.Show(c, GameStrings.Variant("bark.joke", s.Rng), s.Time, 6, s.World.Get<Named>(c).Value, true);
        Frames(3);
        Shot("04-kampung-chaos"); Frames(2);

        // Dialogue with Pak RT
        var rt = FindCharacter(s, "pak_rt");
        if (rt != Entity.Null)
        {
            var rp = s.World.Get<Transform>(rt).Position;
            Place(s, rp + new Vector3(0.5f, 0, -2.6f), 0);
            _game.Camera.Yaw = 0.35f; _game.Camera.Distance = 5.5f;
            Frames(30);
            s.Interact(s.Player, rt);
            Frames(90);
            Shot("05-dialogue"); Frames(2);
            s.Dialogue.Close();
        }

        // Golden hour wide shot with debug overlay (performance story)
        s.Env.TimeOfDay = 17.6f; s.Env.Recompute();
        _game.Camera.Distance = 22; _game.Camera.Pitch = 0.45f;
        _game.ShowDebug = true;
        Frames(60);
        Shot("06-golden-hour-debug"); Frames(2);
        _game.ShowDebug = false;
        _game.Paused = true;
        Frames(3);
        Shot("07-pause"); Frames(2);
        EndGame();

        // Malam Jumat with flashlight and pocong
        StartGame(GameCatalog.Find("malam-jumat")!);
        s = _game!.Session;
        Place(s, new Vector3(-4, 0, 6), 0.2f);
        s.FlashlightOn = true;
        _game.Camera.Yaw = 0.2f; _game.Camera.Distance = 6.5f; _game.Camera.Pitch = 0.22f;
        var pocong = FindByName(s, "Pocong");
        Frames(120, () =>
        {
            if (pocong != Entity.Null)
            {
                var pp = s.World.Get<Transform>(s.Player).Position;
                ref var t = ref s.World.Get<Transform>(pocong);
                t.Position = s.Terrain.Snap(pp + MathX.Forward(s.World.Get<CharacterBody>(s.Player).Yaw) * 6.5f + new Vector3(1.5f, 0, 0));
            }
        });
        Shot("08-malam-jumat"); Frames(2);
        EndGame();

        _screen = Screen.Credits;
        _credits.Reset();
        Frames(260);
        Shot("09-credits"); Frames(2);
        _screen = Screen.Settings;
        Frames(5);
        Shot("10-settings"); Frames(2);
        Console.WriteLine($"[screenshots] written to {dir}");
        return 0;
    }

    private static void Place(GameSession s, Vector3 pos, float yaw)
    {
        ref var t = ref s.World.Get<Transform>(s.Player);
        t.Position = s.Terrain.Snap(pos);
        ref var b = ref s.World.Get<CharacterBody>(s.Player);
        b.Yaw = yaw;
        int i = 0;
        foreach (var c in s.Companions.Concat(s.AiPlayers))
        {
            s.World.Get<Transform>(c).Position = s.Terrain.Snap(pos + new Vector3(-1.6f + i * 1.4f, 0, -1.8f - (i % 2)));
            i++;
        }
    }

    private static Entity FindCharacter(GameSession s, string id)
    {
        Entity found = Entity.Null;
        s.World.Query<CharacterRef>((Entity e, ref CharacterRef c) => { if (c.Id == id) found = e; });
        return found;
    }

    private static Entity FindByName(GameSession s, string name) => s.FindByName(name);
}
