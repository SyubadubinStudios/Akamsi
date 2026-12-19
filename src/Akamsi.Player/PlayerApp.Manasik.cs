using System.Numerics;
using Akamsi.Client.Audio;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using Akamsi.Games;
using Akamsi.Games.Manasik;
using Transform = Akamsi.Engine.Transform;

namespace Akamsi.Player;

/// <summary>
/// End-to-end test of the Manasik game: plays the whole umrah and the whole hajj by moving the player along the real
/// routes (tawaf circles, sa'i trips, the jamarat) and using the same interactions a player would. Optionally
/// captures documentation screenshots on the way.
/// </summary>
public sealed partial class PlayerApp
{
    private GameSession S => _game!.Session;
    private ManasikMode M => (ManasikMode)S.Mode;
    private string? _mshots;

    public int RunManasikTest(string? shotsDir)
    {
        if (shotsDir is not null)
        {
            _mshots = Path.GetFullPath(Path.IsPathRooted(shotsDir) ? shotsDir : Path.Combine(AkamsiPaths.RepoRoot, shotsDir));
            Directory.CreateDirectory(_mshots);
        }
        try
        {
            var (clips, bytes, ms) = AudioEngine.SelfTestSynthesizer();
            Console.WriteLine($"[manasik] ✓ offline audio synth ok ({clips} clips, {bytes / 1024} KB PCM in {ms} ms)");
            var entry = GameCatalog.Find(ManasikMode.Id) ?? throw new InvalidOperationException("manasik not in catalog");
            Frames(20);
            StartGame(entry);
            Frames(30);
            Expect(S.Dialogue.Open && S.Dialogue.ChoiceId is "" or "gender" || S.Dialogue.Open, "chooser dialogue opens");
            Shot("m01-pilih-program", 4);
            CloseDialogue();

            // ------------------------------------------------ UMRAH
            M.ChooseProgram(S, ManasikScenario.Umrah, female: false);
            Frames(6);
            Expect(M.Station == Station.Miqat && M.Progress.Step == 0, "umrah starts at the miqat");
            Console.WriteLine($"[manasik] miqat: {S.World.EntityCount} entities, {S.Terrain.Buildings.Count} buildings, crowd ok");
            CloseDialogue();
            Shot("m02-miqat", 60, cam: (2.6f, 9f, 0.32f));
            UseObject("tempat_wudhu", "ganti");
            CloseDialogue();
            Frames(160);
            Expect(M.Progress.Step == 1 && M.Progress.InIhram, "ihram worn");
            TalkTo("ustaz");
            ChooseUntilClosed("niat", 0);
            Expect(M.Progress.Step == 2, "niat umrah accepted");
            UseObject("", "bus");
            Frames(8);
            Expect(M.Station == Station.Haram && M.Progress.Step == 3, "travelled to Masjidil Haram");
            Console.WriteLine($"[manasik] haram: {S.World.EntityCount} entities, {S.Terrain.Buildings.Count} buildings, collision ok");
            CloseDialogue();
            Teleport(new Vector2(30, 17), MathF.Atan2(-30, -17));
            Shot("m03-haram-kabah", 40, cam: (MathF.Atan2(-30, -17) + 0.25f, 16f, 0.3f));
            if (Environment.GetEnvironmentVariable("AKAMSI_DEBUG_SHOTS") == "1") { Shot("dbg-haram-top", 20, cam: (-2.1f, 160f, 1.1f)); Shot("dbg-haram-side", 20, cam: (0.5f, 70f, 0.5f)); }
            DoTawaf("m04-tawaf");
            Expect(M.Progress.Step == 4, "tawaf 7 rounds counted");
            Teleport(ManasikScenes.MaqamIbrahim + Vector2.Normalize(ManasikScenes.MaqamIbrahim) * 5);
            Frames(420);
            Expect(M.Progress.Step == 5, "shalat behind Maqam Ibrahim");
            UseNearest("dispenser_zamzam");
            CloseDialogue();
            Expect(M.Progress.Step == 6, "zamzam");
            DoSai("m05-sai");
            Expect(M.Progress.Step == 7, "sa'i 7 trips counted");
            UseObject("kios_cukur", "cukur");
            ChooseUntilClosed("tahallul", 0);
            Expect(M.Progress.Finished, "umrah finished");
            Console.WriteLine($"[manasik] umrah complete: score {M.Progress.Score}, journal {M.Progress.Journal.Count} entries");

            // ------------------------------------------------ HAJJ
            EndGame();
            StartGame(entry);
            Frames(10);
            CloseDialogue();
            M.ChooseProgram(S, ManasikScenario.Haji, female: true);
            Frames(8);
            Expect(M.Station == Station.Arafah, "hajj starts at Arafah");
            CloseDialogue();
            Shot("m06-arafah", 60, cam: (0.28f, 16f, 0.28f));
            TalkTo("ustaz");
            ChooseUntilClosed("niat", 1);
            Expect(M.Progress.Step == 1, "niat haji accepted");
            S.Env.TimeOfDay = 18.2f; // late afternoon of the day of Arafah
            UseObject("tikar", "tikar");
            CloseDialogue();
            Frames(400);
            Expect(M.Progress.Step == 2, "wukuf until maghrib");
            UseObject("", "bus");
            Frames(8);
            Expect(M.Station == Station.Muzdalifah, "travelled to Muzdalifah");
            CloseDialogue();
            Shot("m07-muzdalifah", 40, cam: (1.4f, 9f, 0.3f));
            int piles = 0;
            foreach (var e in Collectibles()) { if (piles++ < 4) S.Collect(S.Player, e); }
            Frames(4);
            CloseDialogue();
            Expect(M.Progress.Step == 4 && S.Inventory.Count("kerikil") >= 28, "pebbles gathered");
            UseObject("tikar", "tikar");
            CloseDialogue();
            Frames(200);
            Expect(M.Progress.Step == 5, "mabit at Muzdalifah");
            UseObject("", "bus");
            Frames(8);
            Expect(M.Station == Station.Mina, "travelled to Mina");
            CloseDialogue();
            ThrowAt(ManasikScenes.JumrahAqabah, 7, "m08-jamarat");
            Expect(M.Progress.Step == 7, "jumrah aqabah 7 throws");
            UseObject("kios_cukur", "cukur");
            ChooseUntilClosed("tahallul", 0);
            Expect(M.Progress.Step == 8, "first tahallul");
            UseObject("", "bus");
            Frames(8);
            CloseDialogue();
            DoTawaf(null);
            Expect(M.Progress.Step == 10, "tawaf ifadah");
            DoSai(null);
            Expect(M.Progress.Step == 11, "hajj sa'i");
            UseObject("", "bus");
            Frames(8);
            CloseDialogue();
            Expect(M.Station == Station.Mina, "back to Mina for tashriq");
            if (S.Inventory.Count("kerikil") < 21) { TalkTo("ustaz"); CloseDialogue(); TalkTo("ustaz"); CloseDialogue(); TalkTo("ustaz"); CloseDialogue(); }
            ThrowAt(ManasikScenes.JumrahUla, 7, null);
            ThrowAt(ManasikScenes.JumrahWustha, 7, null);
            ThrowAt(ManasikScenes.JumrahAqabah, 7, null);
            Expect(M.Progress.Step == 13, "tashriq 21 throws in order");
            UseObject("", "bus");
            Frames(8);
            CloseDialogue();
            DoTawaf(null);
            Expect(M.Progress.Finished, "farewell tawaf: hajj finished");
            Console.WriteLine($"[manasik] hajj complete: score {M.Progress.Score}, quiz {M.Progress.QuizCorrect}/{M.Progress.QuizAsked}, journal {M.Progress.Journal.Count}");
            EndGame();
            Console.WriteLine("[manasik] all checks passed");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[manasik] FAIL — {ex.Message}");
            if (_game is not null) Console.WriteLine($"[manasik] state: station {M.Station}, step {M.Progress.Step}, laps {M.Laps}, trips {M.SaiTrips}, throws {M.Throws}");
            Log.Error("Manasik", ex.ToString());
            return 1;
        }
    }

    private static void Expect(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException("expected: " + what);
        Console.WriteLine($"[manasik] ✓ {what}");
    }

    private void Shot(string name, int frames, (float Yaw, float Dist, float Pitch)? cam = null)
    {
        if (_mshots is not null) { int guard = 0; while (!M.LiveReady && guard++ < 800) { Thread.Sleep(10); Frames(1); } }
        if (cam is { } c) { _game!.Camera.Yaw = c.Yaw; _game.Camera.Distance = c.Dist; _game.Camera.Pitch = c.Pitch; }
        if (_mshots is not null) _captureTo = Path.Combine(_mshots, $"{name}{(Loc.Current == Language.English ? "-en" : "")}.png");
        Frames(frames);
    }

    private void CloseDialogue()
    {
        int guard = 0;
        while (S.Dialogue.Open && !S.Dialogue.ShowingChoices && guard++ < 50) S.Dialogue.Next();
        if (S.Dialogue.Open && !S.Dialogue.ShowingChoices) S.Dialogue.Close();
        if (S.Dialogue.ShowingChoices && S.Dialogue.ChoiceId is "gender" or "program" or "quiz") S.Dialogue.Close();
        Frames(1);
    }

    private void ChooseUntilClosed(string choiceId, int index)
    {
        int guard = 0;
        while (S.Dialogue.Open && guard++ < 60)
        {
            if (S.Dialogue.ShowingChoices) { if (S.Dialogue.ChoiceId != choiceId) { S.Dialogue.Close(); break; } S.ChooseDialogueOption(index); }
            else S.Dialogue.Next();
        }
        CloseDialogue();
    }

    private Entity FindObject(string prefab, string? place)
    {
        foreach (var (id, e) in S.BySceneId)
        {
            var o = S.Scene.Find(id);
            if ((prefab.Length == 0 || o?.Prefab == prefab) && o is not null && (place is null || o.Properties.GetValueOrDefault("place") == place) && S.World.IsAlive(e)) return e;
        }
        return Entity.Null;
    }

    private void UseObject(string prefab, string? place, bool nearest = false)
    {
        var e = nearest ? NearestOf(prefab) : FindObject(prefab, place);
        if (e == Entity.Null) e = NearestOf(prefab);
        if (e == Entity.Null) throw new InvalidOperationException($"no {prefab} ({place}) in scene");
        var at = S.World.Get<Transform>(e).Position;
        Teleport(new Vector2(at.X + 2.5f, at.Z + 2.5f));
        Frames(2);
        S.Interact(S.Player, e);
        Frames(2);
    }

    private void UseNearest(string prefab) => UseObject(prefab, null, nearest: true);

    private Entity NearestOf(string prefab)
    {
        var pp = S.World.Get<Transform>(S.Player).Position;
        Entity best = Entity.Null;
        float bd = float.MaxValue;
        foreach (var (id, e) in S.BySceneId)
        {
            if (S.Scene.Find(id)?.Prefab != prefab || !S.World.IsAlive(e)) continue;
            float d = Vector3.DistanceSquared(S.World.Get<Transform>(e).Position, pp);
            if (d < bd) { bd = d; best = e; }
        }
        return best;
    }

    private void TalkTo(string characterId)
    {
        Entity npc = Entity.Null;
        S.World.Query<CharacterRef, Transform>((Entity e, ref CharacterRef c, ref Transform t) => { if (c.Id == characterId) npc = e; });
        if (npc == Entity.Null) throw new InvalidOperationException($"{characterId} not found");
        S.Interact(S.Player, npc);
        Frames(2);
    }

    private List<Entity> Collectibles()
    {
        var list = new List<Entity>();
        S.World.Query<Collectible>((Entity e, ref Collectible c) => { if (!c.Collected) list.Add(e); });
        return list;
    }

    private void Teleport(Vector2 p, float? yaw = null)
    {
        ref var t = ref S.World.Get<Transform>(S.Player);
        ref var b = ref S.World.Get<CharacterBody>(S.Player);
        t.Position = S.Terrain.Snap(new Vector3(p.X, 0, p.Y));
        b.Velocity = Vector3.Zero;
        if (yaw is { } y) { b.Yaw = y; t.SetYaw(y); }
    }

    private void DoTawaf(string? shot)
    {
        const float R = 22;
        float a0 = MathF.Atan2(-ManasikScenes.HajarAswad.Y, ManasikScenes.HajarAswad.X);
        Vector2 At(float a) => new(MathF.Cos(a) * R, -MathF.Sin(a) * R);
        Teleport(At(a0 - 0.05f));
        Frames(3);
        float a = a0 - 0.05f;
        int frame = 0;
        while (M.Laps < 7 && M.Progress.Current?.Kind == RiteKind.Tawaf && frame < 2400)
        {
            a += 0.045f;
            var p = At(a);
            var next = At(a + 0.1f);
            Teleport(p, MathF.Atan2(next.X - p.X, next.Y - p.Y));
            if (shot is not null && frame == 70) { Shot(shot, 1, cam: (a + 2.6f, 11f, 0.3f)); }
            else Frames(1);
            frame++;
            CloseDialogueIfToastless();
        }
        Frames(3);
    }

    private void CloseDialogueIfToastless() { if (S.Dialogue.Open && !S.Dialogue.ShowingChoices) { S.Dialogue.Close(); } }

    private void DoSai(string? shot)
    {
        var safa = ManasikScenes.Safa;
        var marwah = ManasikScenes.Marwah;
        Teleport(Vector2.Lerp(safa, marwah, 0.01f));
        Frames(4);
        int frame = 0;
        for (int trip = 0; trip < 7 && M.Progress.Current?.Kind == RiteKind.Sai; trip++)
        {
            var (from, to) = trip % 2 == 0 ? (safa, marwah) : (marwah, safa);
            for (int i = 0; i <= 90; i++)
            {
                var p = Vector2.Lerp(from, to, Math.Clamp(i / 90f * 1.0f, 0.01f, 0.99f));
                Teleport(p, MathF.Atan2(to.X - from.X, to.Y - from.Y));
                if (shot is not null && frame == 40) Shot(shot, 1, cam: (MathF.Atan2(to.X - from.X, to.Y - from.Y) + 0.35f, 9f, 0.14f));
                else Frames(1);
                frame++;
                CloseDialogueIfToastless();
            }
        }
        Frames(3);
    }

    private void ThrowAt(Vector2 jamrah, int count, string? shot)
    {
        var axis = new Vector2(MathF.Cos(ManasikScenes.JamaratYaw), -MathF.Sin(ManasikScenes.JamaratYaw));
        var side = new Vector2(-axis.Y, axis.X);
        var stand = jamrah + side * 7;
        Teleport(stand, MathF.Atan2(-side.X, -side.Y));
        Frames(4);
        for (int i = 0; i < count; i++)
        {
            M.AutoThrow(S);
            if (shot is not null && i == 2) Shot(shot, 6, cam: (MathF.Atan2(-side.X, -side.Y) - 0.58f, 15f, 0.24f));
            else Frames(6);
            CloseDialogueIfToastless();
        }
        Frames(30);
    }
}
