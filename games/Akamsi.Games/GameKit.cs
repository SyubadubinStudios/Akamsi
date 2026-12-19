using System.Globalization;
using System.Numerics;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Gameplay;

namespace Akamsi.Games;

/// <summary>
/// Shared helpers for the built-in games: bilingual text, kinematic movers for simple actors (foes, customers,
/// racers), a child-safe brawl model (opponents are "defeated" into a dizzy sit-down and run off, never hurt), and
/// save helpers.
/// </summary>
public static class GameKit
{
    public static bool Id => Loc.Current == Language.Indonesian;
    public static string T(string id, string en) => Id ? id : en;

    public static string Who(GameSession s, Entity e) =>
        e == s.Player ? T("Kamu", "You") : s.World.TryGet<Named>(e, out var n) ? n.Value : "AI";

    public static Vector3 Pos(GameSession s, Entity e) => s.World.Get<Transform>(e).Position;

    /// <summary>Moves an actor toward a point at <paramref name="speed"/>, sliding around obstacles, and drives its walk animation.</summary>
    public static bool MoveToward(GameSession s, Entity e, Vector3 target, float speed, float dt, float stopAt = 0.3f)
    {
        ref var t = ref s.World.Get<Transform>(e);
        ref var b = ref s.World.Get<CharacterBody>(e);
        var to = target - t.Position;
        to.Y = 0;
        float d = to.Length();
        if (d <= stopAt) { b.Velocity = Vector3.Zero; b.AnimSpeed01 = MathX.Lerp(b.AnimSpeed01, 0, MathX.Damp(8, dt)); return true; }
        var dir = to / d;
        var p = t.Position + dir * MathF.Min(d, speed * dt);
        s.Collision.Resolve(ref p, b.Radius, p.Y, b.Height);
        t.Position = s.Terrain.Snap(p);
        b.Yaw = MathX.LerpAngle(b.Yaw, MathX.YawTowards(Vector3.Zero, dir), MathX.Damp(10, dt));
        t.SetYaw(b.Yaw);
        b.Velocity = dir * speed;
        b.AnimSpeed01 = MathX.Clamp01(speed / 5.2f);
        return false;
    }

    public static void Face(GameSession s, Entity e, Vector3 target, float dt)
    {
        ref var t = ref s.World.Get<Transform>(e);
        ref var b = ref s.World.Get<CharacterBody>(e);
        b.Yaw = MathX.LerpAngle(b.Yaw, MathX.YawTowards(t.Position, target), MathX.Damp(8, dt));
        t.SetYaw(b.Yaw);
    }

    public static float[] RectRing(float cx, float cz, float hw, float hd) =>
        [cx - hw, cz - hd, cx + hw, cz - hd, cx + hw, cz + hd, cx - hw, cz + hd];

    public static string F(float v) => v.ToString(CultureInfo.InvariantCulture);
    public static float PF(Dictionary<string, string> st, string k, float def = 0) => st.TryGetValue(k, out var v) && float.TryParse(v, CultureInfo.InvariantCulture, out float f) ? f : def;
    public static int PI(Dictionary<string, string> st, string k, int def = 0) => st.TryGetValue(k, out var v) && int.TryParse(v, out int i) ? i : def;

    public static Appearance Look(int shirt, int pants, HairStyle hair = HairStyle.Short, OutfitStyle outfit = OutfitStyle.Casual, BodyShape body = BodyShape.Average, int skin = 1, int hairColor = 0, int accent = 0xF5C542, byte accessory = 0) => new()
    {
        Skin = Looks.Skins[Math.Clamp(skin, 0, Looks.Skins.Length - 1)], Hair = Looks.Hairs[Math.Clamp(hairColor, 0, Looks.Hairs.Length - 1)],
        Shirt = Looks.Hex((uint)shirt), Pants = Looks.Hex((uint)pants), Accent = Looks.Hex((uint)accent), HairStyle = hair, Outfit = outfit, Body = body, Accessory = accessory,
    };
}

/// <summary>An opponent in a child-safe brawl. At zero spirit it sits down dizzy, then leaves (no injury, no blood).</summary>
public sealed class Foe
{
    public Entity E;
    public float Spirit = 3, MaxSpirit = 3, Stun, Cooldown, Speed = 2.6f, Reach = 1.5f, Damage = 0.08f, Aggro = 14f;
    public Vector3 Home;
    public bool Down, Boss, Gone;
    public float DownTimer;
    public string Name = "";
}

/// <summary>Player-vs-foes melee shared by Legenda Nusantara and Pendekar Jalanan.</summary>
public sealed class Brawl
{
    public readonly List<Foe> Foes = [];
    public float PlayerSpirit = 1f;
    public int Combo, BestCombo, Defeated;
    public float ComboTimer, FaintTimer, AttackCooldown;
    private bool _primaryLast;
    public event Action<Foe>? FoeDefeated;
    public event Action? PlayerFainted;

    public Foe Spawn(GameSession s, Vector3 at, Appearance look, string name, float spirit, float speed, bool boss = false)
    {
        var e = s.SpawnCharacter(s.Terrain.Snap(at), 0, look, name, Faction.Ghost, isAi: false);
        var f = new Foe { E = e, Spirit = spirit, MaxSpirit = spirit, Speed = speed, Home = at, Boss = boss, Name = name, Damage = boss ? 0.14f : 0.07f, Reach = boss ? 2.1f : 1.5f };
        Foes.Add(f);
        return f;
    }

    public int Active => Foes.Count(f => !f.Down && !f.Gone);

    public void Update(GameSession s, float dt, float strikeRange = 2.3f, float strikePower = 1f, string strikeSound = SoundIds.UiClick)
    {
        var pp = GameKit.Pos(s, s.Player);
        ref var pb = ref s.World.Get<CharacterBody>(s.Player);
        AttackCooldown -= dt;
        ComboTimer -= dt;
        if (ComboTimer <= 0) Combo = 0;
        if (FaintTimer > 0)
        {
            FaintTimer -= dt;
            s.ScreenFade = MathX.Clamp01(FaintTimer > 1f ? (2 - FaintTimer) : FaintTimer);
            if (FaintTimer <= 0) { PlayerSpirit = 1; s.ScreenFade = 0; }
            return;
        }
        PlayerSpirit = MathF.Min(1, PlayerSpirit + dt * 0.02f);

        // player strike on the primary button's rising edge
        bool primary = s.LastInput.Primary;
        if (primary && !_primaryLast) Strike(s, strikeRange, strikePower, strikeSound);
        _primaryLast = primary;

        // helpers (companions, AI players) chip in when close
        foreach (var helper in s.Companions.Concat(s.AiPlayers))
        {
            if (!s.World.IsAlive(helper)) continue;
            var hp = GameKit.Pos(s, helper);
            foreach (var f in Foes)
            {
                if (f.Down || f.Gone) continue;
                if (MathX.DistanceXZ(GameKit.Pos(s, f.E), hp) < 2.0f) { f.Spirit -= dt * 0.35f; if (f.Spirit <= 0) Defeat(s, f); break; }
            }
        }

        foreach (var f in Foes)
        {
            if (f.Gone) continue;
            ref var fb = ref s.World.Get<CharacterBody>(f.E);
            if (f.Down)
            {
                f.DownTimer -= dt;
                if (f.DownTimer < 2.5f)
                {
                    // runs off sheepishly, then disappears
                    var away = GameKit.Pos(s, f.E) + Vector3.Normalize(GameKit.Pos(s, f.E) - pp + new Vector3(0.01f, 0, 0)) * 6;
                    GameKit.MoveToward(s, f.E, away, 4.5f, dt);
                }
                if (f.DownTimer <= 0) { f.Gone = true; s.World.Get<Renderable>(f.E).Hidden = true; s.World.Get<Transform>(f.E).Position += new Vector3(0, -50, 0); }
                continue;
            }
            f.Cooldown -= dt;
            if (f.Stun > 0) { f.Stun -= dt; fb.AnimSpeed01 = 0; continue; }
            var fp = GameKit.Pos(s, f.E);
            float dist = MathX.DistanceXZ(fp, pp);
            if (dist > f.Aggro) { GameKit.MoveToward(s, f.E, f.Home, f.Speed * 0.5f, dt, 0.8f); continue; }
            if (dist > f.Reach) GameKit.MoveToward(s, f.E, pp, f.Speed, dt, f.Reach * 0.9f);
            else
            {
                GameKit.Face(s, f.E, pp, dt);
                fb.AnimSpeed01 = 0;
                if (f.Cooldown <= 0)
                {
                    f.Cooldown = f.Boss ? 1.4f : 1.8f;
                    CharacterMotor.PlayEmote(ref fb, Emotes.Laugh, 0.5f);
                    PlayerSpirit -= f.Damage;
                    s.ShakeRequest = MathF.Max(s.ShakeRequest, 0.25f);
                    if (PlayerSpirit <= 0) { FaintTimer = 2f; PlayerFainted?.Invoke(); }
                }
            }
        }
    }

    /// <summary>The player's strike: an arc in front that knocks back and dizzies. Returns true if anything was hit.</summary>
    public bool Strike(GameSession s, float strikeRange = 2.3f, float strikePower = 1f, string strikeSound = SoundIds.UiClick)
    {
        if (AttackCooldown > 0 || FaintTimer > 0) return false;
        var pp = GameKit.Pos(s, s.Player);
        ref var pb = ref s.World.Get<CharacterBody>(s.Player);
        AttackCooldown = 0.38f;
        CharacterMotor.PlayEmote(ref pb, Emotes.Cheer, 0.35f);
        s.PlaySound(strikeSound, pp, 0.6f, 1.2f);
        var fwd = MathX.Forward(pb.Yaw);
        bool hit = false;
        foreach (var f in Foes)
        {
            if (f.Down || f.Gone) continue;
            var fp = GameKit.Pos(s, f.E);
            var to = fp - pp; to.Y = 0;
            float d = to.Length();
            if (d > strikeRange || (d > 0.4f && Vector3.Dot(to / d, fwd) < 0.25f)) continue;
            hit = true;
            f.Spirit -= strikePower * (Combo >= 3 ? 1.5f : 1f);
            f.Stun = 0.55f;
            ref var ft = ref s.World.Get<Transform>(f.E);
            var kp = ft.Position + (d > 0.01f ? to / d : fwd) * (f.Boss ? 0.6f : 1.6f);
            s.Collision.Resolve(ref kp, 0.38f, kp.Y, 1.75f);
            ft.Position = s.Terrain.Snap(kp);
            if (f.Spirit <= 0) Defeat(s, f);
        }
        if (hit) { Combo++; BestCombo = Math.Max(BestCombo, Combo); ComboTimer = 1.6f; s.ShakeRequest = MathF.Max(s.ShakeRequest, 0.15f); }
        return hit;
    }

    private void Defeat(GameSession s, Foe f)
    {
        f.Down = true;
        f.DownTimer = 4.5f;
        Defeated++;
        ref var fb = ref s.World.Get<CharacterBody>(f.E);
        CharacterMotor.PlayEmote(ref fb, Emotes.Shrug, 2f);
        s.Bubbles.Show(f.E, GameKit.T(s.Rng.Pick(["Ampun, ampun!", "Pusing...", "Aku tobat deh!", "Lain kali aja!"]), s.Rng.Pick(["I give up!", "So dizzy...", "I'll behave!", "Another time!"])), s.Time, 2.5f, f.Name);
        FoeDefeated?.Invoke(f);
    }

    public Foe? Nearest(GameSession s, Vector3 from, float range)
    {
        Foe? best = null;
        float bd = range;
        foreach (var f in Foes)
        {
            if (f.Down || f.Gone) continue;
            float d = MathX.DistanceXZ(GameKit.Pos(s, f.E), from);
            if (d < bd) { bd = d; best = f; }
        }
        return best;
    }
}
