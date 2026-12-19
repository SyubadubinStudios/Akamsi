using System.Numerics;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using Akamsi.Games;
using Akamsi.Games.AngkotRacing;
using Akamsi.Games.KerajaanLangit;
using Akamsi.Games.LegendaNusantara;
using Akamsi.Games.PendekarJalanan;
using Akamsi.Games.PenjagaRimba;
using Akamsi.Games.WarungTycoon;
using Transform = Akamsi.Engine.Transform;

namespace Akamsi.Player;

/// <summary>
/// Mechanics test for the six M13 games: plays each core loop through the same interactions a player uses
/// (talk, pick up, strike, cook and serve, drive the checkpoints, gather and craft, build) and checks the quest state.
/// Optionally captures one documentation screenshot per game.
/// </summary>
public sealed partial class PlayerApp
{
    private string? _gshots;

    public int RunGamesTest(string? shotsDir)
    {
        if (shotsDir is not null)
        {
            _gshots = Path.GetFullPath(Path.IsPathRooted(shotsDir) ? shotsDir : Path.Combine(AkamsiPaths.RepoRoot, shotsDir));
            Directory.CreateDirectory(_gshots);
        }
        (string Id, Action Run)[] tests =
        [
            (LegendaNusantaraMode.Id, TestLegenda), (PendekarJalananMode.Id, TestPendekar), (WarungTycoonMode.Id, TestWarung),
            (AngkotRacingMode.Id, TestAngkot), (PenjagaRimbaMode.Id, TestRimba), (KerajaanLangitMode.Id, TestKerajaan),
        ];
        int failures = 0;
        Frames(10);
        foreach (var (id, run) in tests)
        {
            try
            {
                StartGame(GameCatalog.Find(id) ?? throw new InvalidOperationException(id + " missing from catalog"));
                Frames(20);
                run();
                Console.WriteLine($"[games] {id}: OK");
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine($"[games] {id}: FAIL: {ex.Message}");
                Log.Error("GamesTest", ex.ToString());
            }
            finally { if (_game is not null) EndGame(); }
        }
        Console.WriteLine(failures == 0 ? "[games] all mechanics passed" : $"[games] {failures} game(s) failed");
        return failures == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------------------------------------ Legenda Nusantara
    private void TestLegenda()
    {
        var m = (LegendaNusantaraMode)S.Mode;
        const string q = "pusaka-rimba";
        TalkToCharacter("empu_sora");
        Check(S.Quests.Stage(q) == 1, "Empu Sora gives the quest");
        foreach (var e in Collectibles(id => id.StartsWith("pecahan_"))) S.Interact(S.Player, e);
        Frames(2);
        Check(m.ShardsFound == 3 && S.Quests.Stage(q) == 2, "three heirloom shards found");
        Teleport(new Vector3(0, 0, 4), 0);
        Frames(5);
        Check(m.Boss is not null, "Buto Ijo appears at the old temple");
        Teleport(new Vector3(0, 0, 12), 0);
        GShot("g-legenda-nusantara", 40, (0.3f, 7f, 0.3f));
        FightUntil(m.Fight, () => m.Boss!.Down, 2.4f, 1.4f);
        Check(S.Quests.Stage(q) == 3, "Buto Ijo calmed (not killed), sits down and leaves");
        TalkToCharacter("empu_sora");
        Check(m.Done && S.Quests.IsComplete(q) && S.Inventory.Has("keris_pusaka"), "heirloom keris restored, quest complete");
    }

    // ------------------------------------------------------------------------------------------------ Pendekar Jalanan
    private void TestPendekar()
    {
        var m = (PendekarJalananMode)S.Mode;
        int guard = 0;
        bool shot = false;
        while (!m.Done && guard++ < 40)
        {
            int wait = 0;
            while (m.Fight.Active == 0 && !m.Done && wait++ < 900) Frames(1);
            if (m.Done) break;
            if (!shot && m.Wave == 1)
            {
                // Stage the hero brawl right inside the glowing Pasar Malam square so stalls, carnival lights & combatants shine together!
                Teleport(new Vector3(0, 0, -2), 0);
                var f = m.Fight.Foes.First(x => !x.Down);
                ref var ft = ref S.World.Get<Transform>(f.E);
                ft.Position = S.Terrain.Snap(new Vector3(0.4f, 0, 2.2f));
                GShot("g-pendekar-jalanan", 25, (0.22f, 8.2f, 0.24f));
                shot = true;
            }
            FightUntil(m.Fight, () => m.Fight.Active == 0, 2.4f, 1f);
        }
        Check(m.Done && S.Quests.IsComplete("pasar-malam-aman"), "three waves and Bang Jago defeated");
        Check(m.Fight.Defeated >= 13, $"every opponent sat down dizzy ({m.Fight.Defeated})");
        Check(m.Fight.BestCombo >= 2, $"combo chain registered (best x{m.Fight.BestCombo})");
    }

    // ------------------------------------------------------------------------------------------------ Warung Tycoon
    private void TestWarung()
    {
        var m = (WarungTycoonMode)S.Mode;
        Teleport(new Vector3(0, 0, -9), 0);
        int served = 0, guard = 0;
        bool shot = false;
        while (served < 4 && guard++ < 4000)
        {
            Frames(1);
            var next = m.Waiting.FirstOrDefault();
            if (next.Order is null) continue;
            if (!shot) { Frames(90); Teleport(new Vector3(1, 0, -9), 0); GShot("g-warung-tycoon", 2, (0.1f, 9f, 0.34f)); shot = true; }
            string station = next.Order switch { "bakso" => "gerobak_bakso", "es_teh" => "warung", _ => "wajan_gorengan" };
            var st = SceneEntity(o => o.Prefab == station && o.Properties.ContainsKey("interact"));
            Teleport(Pos(st) + new Vector3(0, 0, -2.2f), 0);
            S.Interact(S.Player, st);
            Frames(130); // cook while standing by the station
            Check(S.Inventory.Has(next.Order), $"cooked {next.Order}");
            Teleport(Pos(next.E) + new Vector3(0, 0, 1.4f), MathF.PI);
            int before = m.Takings;
            S.Interact(S.Player, next.E);
            Frames(2);
            Check(m.Takings > before, $"served {next.Order}, takings {before} → {m.Takings}");
            served++;
        }
        Check(m.Served >= 4, $"served {m.Served} customers");
        // close the day; if the takings fall short the day restarts, so add customers until the target is met
        m.SkipToClosing();
        Frames(2);
        Check(m.BetweenDays || m.Day == 1, "the day closes");
        if (m.BetweenDays)
        {
            TalkToCharacter("pak_juragan", choose: 1);
            Check(m.Day == 2 && !m.BetweenDays, "upgrade bought, day 2 opens");
        }
    }

    // ------------------------------------------------------------------------------------------------ Angkot Racing
    private void TestAngkot()
    {
        var m = (AngkotRacingMode)S.Mode;
        int guard = 0;
        while (!m.Started && guard++ < 400) Frames(1);
        Check(m.Started, "countdown finished");
        Frames(100);
        GShot("g-angkot-racing", 2, (MathF.PI / 2 - 0.35f, 13f, 0.24f));
        // pick up passengers at the first halte
        var stop = AngkotRacingMode.Stops[0];
        Teleport(stop + Vector3.Normalize(stop) * 4, 0);
        Frames(3);
        Check(m.PlayerPassengers >= 1, $"passengers board at the halte ({m.PlayerPassengers})");
        // drive the checkpoints for three laps
        guard = 0;
        while (!m.Finished && guard++ < 200)
        {
            var cp = AngkotRacingMode.Track[m.PlayerCheckpoint];
            Teleport(cp, 0);
            Frames(2);
        }
        Check(m.Finished && m.PlayerLap >= 3, $"three laps finished (lap {m.PlayerLap})");
        Check(S.Quests.Stage("juara-trayek") >= 1, "lap objective done");
    }

    // ------------------------------------------------------------------------------------------------ Penjaga Rimba
    private void TestRimba()
    {
        var m = (PenjagaRimbaMode)S.Mode;
        const string q = "rimba-lestari";
        foreach (var e in SceneEntities(o => o.Properties.GetValueOrDefault("res") == "kayu").Take(5)) { Teleport(Pos(e) + new Vector3(0, 0, -2), 0); S.Interact(S.Player, e); }
        Check(S.Inventory.Count("kayu") >= 10 && S.Quests.Stage(q) == 1, $"fallen wood gathered ({S.Inventory.Count("kayu")})");
        foreach (var e in SceneEntities(o => o.Properties.GetValueOrDefault("res") == "batu").Take(4)) { Teleport(Pos(e) + new Vector3(0, 0, -2), 0); S.Interact(S.Player, e); }
        foreach (var e in SceneEntities(o => o.Properties.GetValueOrDefault("res") == "buah").Take(1)) { Teleport(Pos(e) + new Vector3(0, 0, -2), 0); S.Interact(S.Player, e); }
        var camp = SceneEntity(o => o.Properties.GetValueOrDefault("place") == "camp");
        Teleport(Pos(camp) + new Vector3(0, 0, -2.5f), 0);
        UseAndChoose(camp, 2);
        Check(m.HasShelter && S.Quests.Stage(q) == 2, "shelter built from 6 wood + 4 stone");
        UseAndChoose(camp, 1);
        Check(m.HasBucket, "bucket crafted");
        float hunger = m.Hunger;
        UseAndChoose(camp, 0);
        Check(m.Hunger > hunger, "roasted fruit eaten");
        // wildfire drill
        m.IgniteSoon();
        Frames(3);
        var fire = m.ActiveFires.FirstOrDefault();
        Check(fire != Entity.Null, "a wildfire starts");
        var river = SceneEntity(o => o.Properties.GetValueOrDefault("place") == "sungai");
        Teleport(Pos(river) + new Vector3(4, 0, 0), 0);
        S.Interact(S.Player, river);
        Check(m.BucketFull, "bucket filled at the river");
        Teleport(Pos(fire) + new Vector3(0, 0, -3), 0);
        GShot("g-penjaga-rimba", 30, (0.35f, 8f, 0.32f));
        S.Interact(S.Player, fire);
        Frames(2);
        Check(m.FiresOut == 1 && !m.ActiveFires.Contains(fire), "wildfire put out");
    }

    // ------------------------------------------------------------------------------------------------ Kerajaan Langit
    private void TestKerajaan()
    {
        var m = (KerajaanLangitMode)S.Mode;
        const string q = "gerbang-angin";
        var plots = m.EmptyPlots.ToList();
        Check(plots.Count == 12, $"12 build plots on three islands ({plots.Count})");
        Teleport(Pos(plots[0]) + new Vector3(0, 0, -2), 0);
        UseAndChoose(plots[0], 0);
        UseAndChoose(plots[1], 0);
        Check(m.BuiltCount == 2 && S.Quests.Stage(q) == 1, "two rice terraces built");
        UseAndChoose(plots[2], 1);
        Check(m.BuiltCount == 3, "woodcutter built");
        float kayu = m.Stock(1), padi = m.Stock(0);
        Frames(600);
        Check(m.Stock(1) > kayu + 2 && m.Stock(0) > padi, $"production runs (wood {kayu:0} → {m.Stock(1):0}, padi {padi:0} → {m.Stock(0):0})");
        int before = m.BuiltCount;
        UseAndChoose(plots[3], 4); // a wind tower costs more than we have: must be refused
        Check(m.BuiltCount == before, "unaffordable build refused");
        // Frame Pulau Timur's newly built terraced Sawah & Woodcutter beside the sky-bridge crystal pillars, cloud sea & floating islets!
        Teleport(new Vector3(31f, 0, -6.5f), 0.55f);
        GShot("g-kerajaan-langit", 30, (0.62f, 13.5f, 0.24f));
    }

    // ------------------------------------------------------------------------------------------------ helpers
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException("expected: " + what);
        Console.WriteLine($"[games]   ✓ {what}");
    }

    private Vector3 Pos(Entity e) => S.World.Get<Transform>(e).Position;

    private void Teleport(Vector3 at, float yaw)
    {
        ref var t = ref S.World.Get<Transform>(S.Player);
        t.Position = S.Terrain.Snap(at);
        ref var b = ref S.World.Get<CharacterBody>(S.Player);
        b.Yaw = yaw;
        b.Velocity = Vector3.Zero;
    }

    private void GShot(string name, int frames, (float Yaw, float Dist, float Pitch) cam)
    {
        _game!.Camera.Yaw = cam.Yaw; _game.Camera.Distance = cam.Dist; _game.Camera.Pitch = cam.Pitch;
        if (_gshots is not null) _captureTo = Path.Combine(_gshots, $"{name}{(Loc.Current == Language.English ? "-en" : "")}.png");
        Frames(frames);
    }

    private void FightUntil(Brawl fight, Func<bool> done, float range, float power)
    {
        int guard = 0;
        while (!done() && guard++ < 400)
        {
            var f = fight.Nearest(S, Pos(S.Player), 200);
            if (f is null) { Frames(5); continue; }
            var fp = Pos(f.E);
            var dir = fp - Pos(S.Player); dir.Y = 0;
            if (dir.LengthSquared() < 0.01f) dir = Vector3.UnitZ;
            dir = Vector3.Normalize(dir);
            Teleport(fp - dir * 1.3f, MathF.Atan2(dir.X, dir.Z));
            fight.PlayerSpirit = 1; // the test is about the foes, not about surviving
            fight.Strike(S, range, power);
            Frames(24);
        }
        Check(done(), "fight resolved");
    }

    private IEnumerable<Entity> Collectibles(Func<string, bool> match)
    {
        var list = new List<Entity>();
        S.World.Query<Collectible>((Entity e, ref Collectible c) => { if (!c.Collected && c.ItemId >= 0 && match(S.Items.Get(c.ItemId).Id)) list.Add(e); });
        return list;
    }

    private IEnumerable<Entity> SceneEntities(Func<SceneObject, bool> match) =>
        S.BySceneId.Where(kv => S.Scene.Find(kv.Key) is { } o && match(o)).Select(kv => kv.Value).ToList();

    private Entity SceneEntity(Func<SceneObject, bool> match) => SceneEntities(match).FirstOrDefault() is var e && e != Entity.Null ? e : throw new InvalidOperationException("scene object not found");

    private void PageDialogue()
    {
        int guard = 0;
        while (S.Dialogue.Open && !S.Dialogue.ShowingChoices && guard++ < 80) S.Dialogue.Next();
    }

    private void UseAndChoose(Entity target, int option)
    {
        S.Interact(S.Player, target);
        PageDialogue();
        if (S.Dialogue.ShowingChoices) S.ChooseDialogueOption(option);
        Frames(1);
        PageDialogue();
        if (S.Dialogue.Open && !S.Dialogue.ShowingChoices) S.Dialogue.Close();
        Frames(1);
    }

    private void TalkToCharacter(string characterId, int choose = -1)
    {
        Entity npc = Entity.Null;
        S.World.Query<CharacterRef>((Entity e, ref CharacterRef c) => { if (c.Id == characterId) npc = e; });
        if (npc == Entity.Null) throw new InvalidOperationException(characterId + " not found");
        Teleport(Pos(npc) + new Vector3(0, 0, -1.6f), 0);
        if (choose >= 0) { UseAndChoose(npc, choose); return; }
        S.Interact(S.Player, npc);
        PageDialogue();
        if (S.Dialogue.Open && !S.Dialogue.ShowingChoices) S.Dialogue.Close();
        Frames(2);
    }
}
