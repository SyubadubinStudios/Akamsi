using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using static Akamsi.Games.GameKit;

namespace Akamsi.Games.PendekarJalanan;

/// <summary>
/// Pendekar Jalanan: a comedic silat beat 'em up. The fictional "Geng Sandal Jepit" keeps knocking over the night
/// market's stalls. Fight three waves and their boss Bang Jago with silat strikes (left click) and the tiger step dodge
/// (Q). Defeated goons sit down dizzy and run home; nobody gets hurt. Guru Silat restores your spirit between waves.
/// </summary>
public sealed class PendekarJalananMode : IGameMode
{
    public const string Id = "pendekar-jalanan";
    private const string Q = "pasar-malam-aman";
    private static readonly int[] WaveSizes = [3, 4, 5];

    public GameInfo Info { get; } = new(Id, "PJ",
        new Line("Pendekar Jalanan", "Street Pendekar"),
        new Line("Gang Sempit · Pasar Malam · Pelabuhan", "Alley · Night Market · Harbor"),
        new Line("Jaga pasar malam dari Geng Sandal Jepit dengan jurus silat. Kalahkan, jangan lukai.", "Protect the night market from the Flip-Flop Gang with silat. Defeat them, never hurt them."),
        new Line("Beat 'em Up", "Beat 'em Up"), 1, 4, true, Night: true);

    private readonly Brawl _brawl = new();
    private Foe? _boss;
    private int _wave = -1;
    private readonly Dictionary<Foe, int> _waveOf = new();
    private float _breather = 6, _dashCooldown;
    private bool _secondaryLast, _done;
    private readonly Vector3[] _gates = [new(-30, 0, 6), new(30, 0, -4), new(0, 0, 34)];

    public Brawl Fight => _brawl;
    public int Wave => _wave;
    public Foe? Boss => _boss;
    public bool Done => _done;

    public SceneDocument CreateScene()
    {
        var d = new SceneDocument
        {
            Name = "Pendekar Jalanan", Author = "Syubadubin Studios", Genre = "Beat 'em Up",
            Description = "Pasar malam di dekat pelabuhan.",
            Environment = { TimeOfDay = 20.3f, TimeFlows = false, Sky = SkyPreset.Malam, FogDensity = 0.009f },
            Terrain = { Size = 110, Seed = 4242, HillHeight = 2.4f, FlatRadius = 46, Theme = "pasar", WaterLevel = -0.55f },
        };
        // Bustling paved night-market alun-alun plaza + harbor waterfront along north edge!
        d.Terrain.Areas.Add(new TerrainArea { Kind = "konblok", Ring = RectRing(0, 1f, 32f, 14f), FlattenTo = 0.05f });
        d.Terrain.Areas.Add(new TerrainArea { Kind = "water", Ring = RectRing(0, 46f, 54f, 10f) });
        d.Road(-44, 0, 44, 0, 7.5f, "asphalt");
        d.Road(0, -34, 0, 35, 5.5f, "asphalt");
        d.Put("spawn_player", 0, -18);
        for (int i = -3; i <= 3; i++)
        {
            if (i == 0) continue;
            string stall = Math.Abs(i) <= 2 ? "lapak_pasar_malam" : "warung";
            d.Put(stall, i * 9, 8, MathF.PI, 1, T("Lapak", "Stall")).Prop("place", "lapak" + (i + 3));
            d.Put("lampu_jalan", i * 9 + (i > 0 ? 3.5f : -3.5f), 5.2f);
        }
        d.Put("lampu_pasar_malam", -14, 0, MathF.PI / 2, 1f);
        d.Put("lampu_pasar_malam", 0, 4.8f, 0, 1f);
        d.Put("lampu_pasar_malam", 14, 0, MathF.PI / 2, 1f);
        d.Put("lampu_pasar_malam", 0, -12f, 0, 1f);
        d.Put("lampu_pasar_malam", 0, 12.5f, 0, 1f);
        d.Put("dermaga_kayu", 16, 36, 0, 1f, "Dermaga Pelabuhan");
        d.Put("dermaga_kayu", -16, 36, 0, 1f, "Dermaga Nelayan");
        d.Put("gerobak_bakso", -6, -6, 0.4f, 1, "Gerobak Bakso Pak Kumis");
        d.Put("wajan_gorengan", 9, -5.8f, -0.5f, 1, "Gorengan Pasar Malam");
        d.Put("meja_kursi", 6, -9.5f, 0);
        d.Put("meja_kursi", 11, -9.5f, 0.5f);
        d.Put("bunga_kampung", -4.8f, 15f); d.Put("bunga_kampung", 4.8f, 15f);
        d.Put("bunga_kampung", -18, -14); d.Put("bunga_kampung", -29, -14);
        d.Put("spanduk", -6.5f, 16.5f, MathF.PI, 1, "Pasar Malam Rakyat");
        d.Put("obor", -4.8f, 18.5f); d.Put("obor", 4.8f, 18.5f);
        d.Put("rumah_kampung", -26, -20, 0.3f, 1, "Padepokan Silat").Prop("place", "padepokan");
        d.Put("patung_silat", -20.5f, -19, 0.5f, 1f, "Patung Latihan Silat");
        d.Put("patung_silat", -23.5f, -14.5f, 0.9f, 1f, "Patung Latihan Silat");
        d.Put("npc", -22, -16, 0.6f, 1, "Guru Silat Mbah Karto").Prop("character", "guru_silat");
        d.Put("npc", -9, 5, MathF.PI, 1, "Mbak Lastri").Prop("character", "pedagang_lastri");
        d.Put("angkot", 26, -22, 1.2f);
        d.Put("motor_bebek", 14, -12, 2.4f);
        d.Scatter("pohon_kelapa", 14, 30, 50, 91);
        d.Scatter("rumput_liar", 36, 16, 44, 93, 0.85f, 1.35f, 0);
        d.Scatter("sampah", 8, 6, 26, 92, 0.8f, 1.1f, 2);
        return d;
    }

    public void Register(GameSession s)
    {
        s.Characters.Add(new CharacterDef
        {
            Id = "guru_silat", Name = "Mbah Karto", Title = new("Guru Silat", "Silat Master"), Personality = Personality.Santai, Kind = AgentKind.Villager,
            Look = Look(0x15140F, 0x15140F, HairStyle.Blangkon, OutfitStyle.Batik, BodyShape.Elder, 2, 4, 0xD8473A),
            Lines = [new("Silat itu bukan buat pamer. Buat melindungi.", "Silat isn't for showing off. It's for protecting."),
                     new("Klik kiri: pukulan. Q: langkah harimau buat menghindar.", "Left click: strike. Q: tiger step to dodge.")],
            Persona = "Guru silat tua yang lucu, rendah hati, dan mengajarkan bela diri untuk melindungi.",
        });
        s.Characters.Add(new CharacterDef
        {
            Id = "pedagang_lastri", Name = "Mbak Lastri", Title = new("Penjual Martabak", "Martabak Seller"), Personality = Personality.TukangGosip, Kind = AgentKind.Merchant,
            Look = Look(0xD8473A, 0x2A3B5A, HairStyle.Hijab, OutfitStyle.Apron, BodyShape.Average, 1, 1),
            Lines = [new("Geng Sandal Jepit itu lagi! Martabakku jatuh tiga kali minggu ini!", "The Flip-Flop Gang again! My martabak fell three times this week!")],
            Persona = "Pedagang martabak cerewet yang menyemangati pendekar.",
        });
        s.Quests.Define(new QuestDef
        {
            Id = Q, Title = new("Pasar Malam Aman", "A Safe Night Market"), RewardCoins = 100,
            Objectives =
            [
                new(new("Hadapi gelombang 1 Geng Sandal Jepit", "Face wave 1 of the Flip-Flop Gang"), 3),
                new(new("Hadapi gelombang 2", "Face wave 2"), 4),
                new(new("Hadapi gelombang 3", "Face wave 3"), 5),
                new(new("Kalahkan Bang Jago", "Defeat Bang Jago")),
            ],
        });
    }

    public void Start(GameSession s)
    {
        s.AmbienceProfile = SoundIds.Profiles.Kampung;
        s.Quests.Start(Q);
        if (s.World.Has<Appearance>(s.Player))
        {
            ref var pa = ref s.World.Get<Appearance>(s.Player);
            pa.Accessory = 8; // Pendekar crimson Silat ikat kepala headband
            pa.Accent = Looks.Hex(0xD82822);
        }
        _brawl.FoeDefeated += f =>
        {
            s.PlaySound(SoundIds.Whistle, Pos(s, f.E), 0.5f, 1.3f);
            if (f == _boss) { s.Quests.Advance(Q, 1, onlyStage: 3); _done = true; Cheer(s); }
            else if (_waveOf.TryGetValue(f, out int w)) s.Quests.Advance(Q, 1, onlyStage: w);
        };
        _brawl.PlayerFainted += () => s.ShowToast(T("Kamu terduduk lemas... Mbah Karto memberimu teh hangat.", "You sit down, worn out... Mbah Karto hands you warm tea."));
        s.ShowToast(T("Klik kiri: pukulan silat · Q: langkah harimau", "Left click: silat strike · Q: tiger step"));
    }

    private static Appearance Goon(FastRandom rng) => Look(rng.Pick([0xE05A2B, 0x3D7DD8, 0x8C4FD1, 0x2F9E6E]), 0x2A2A30, rng.Pick([HairStyle.Spiky, HairStyle.Short, HairStyle.Bald]), OutfitStyle.Casual, rng.Pick([BodyShape.Average, BodyShape.Slim, BodyShape.Stout]), rng.Range(0, 4), 0, rng.Pick([0xD83828, 0xF29F24, 0x8C4FD1, 0x2088D8]), 9);

    public void Update(GameSession s, float dt)
    {
        if (!s.World.IsAlive(s.Player)) return;
        _brawl.Update(s, dt, 2.4f, 1f, SoundIds.UiClick);

        // tiger step: a quick dodge in the movement (or facing) direction
        _dashCooldown -= dt;
        bool sec = s.LastInput.Secondary;
        if (sec && !_secondaryLast && _dashCooldown <= 0)
        {
            ref var t = ref s.World.Get<Transform>(s.Player);
            var b = s.World.Get<CharacterBody>(s.Player);
            var dir = b.Velocity.LengthSquared() > 0.1f ? Vector3.Normalize(b.Velocity with { Y = 0 }) : MathX.Forward(b.Yaw);
            var p = t.Position + dir * 3.2f;
            s.Collision.Resolve(ref p, b.Radius, p.Y, b.Height);
            t.Position = s.Terrain.Snap(p);
            _dashCooldown = 1.2f;
            s.PlaySound(SoundIds.UiClick, p, 0.4f, 0.7f);
        }
        _secondaryLast = sec;

        if (_done) return;
        int alive = _brawl.Active;
        if (alive == 0)
        {
            _breather -= dt;
            if (_breather <= 0) NextWave(s);
        }
    }

    private void NextWave(GameSession s)
    {
        // the wave comes from the quest stage, so saves and reloads always resume the right wave
        if (s.Quests.IsComplete(Q)) { _done = true; return; }
        _wave = Math.Max(0, s.Quests.Stage(Q));
        _breather = 7;
        if (_wave < WaveSizes.Length)
        {
            int count = Math.Max(1, WaveSizes[_wave] - s.Quests.States[Q].Progress);
            for (int i = 0; i < count; i++)
            {
                var gate = _gates[(i + _wave) % _gates.Length];
                var f = _brawl.Spawn(s, gate + new Vector3(i * 1.5f, 0, i % 2 * 1.5f), Goon(s.Rng), "Geng Sandal Jepit", 2 + _wave * 0.5f, 2.6f + _wave * 0.25f);
                f.Aggro = 60;
                _waveOf[f] = _wave;
            }
            s.ShowToast(T($"Gelombang {_wave + 1}: Geng Sandal Jepit datang!", $"Wave {_wave + 1}: the Flip-Flop Gang is here!"));
        }
        else if (_boss is null || _boss.Gone)
        {
            _boss = _brawl.Spawn(s, _gates[2], Look(0x111111, 0x5B3A1F, HairStyle.Spiky, OutfitStyle.Jacket, BodyShape.Stout, 1, 0, 0xD82822, 9), "Bang Jago", 12, 2.4f, boss: true);
            _boss.Aggro = 60;
            s.Bubbles.Show(_boss.E, T("Siapa yang berani ganggu anak buahku?!", "Who dares mess with my crew?!"), s.Time, 3.5f, "Bang Jago");
            s.ShakeRequest = 0.5f;
        }
    }

    private static void Cheer(GameSession s)
    {
        s.World.Query<CharacterBody, Actor>((Entity e, ref CharacterBody b, ref Actor a) => { if (a.Faction != Faction.Ghost) CharacterMotor.PlayEmote(ref b, Emotes.Cheer, 3f); });
        s.ShowToast(T("Pasar malam aman! Bang Jago janji jadi tukang parkir yang jujur.", "The night market is safe! Bang Jago promises to become an honest parking attendant."));
    }

    public bool OnInteract(GameSession s, Entity actor, Entity target)
    {
        if (actor != s.Player || !s.World.TryGet<CharacterRef>(target, out var c) || c.Id != "guru_silat") return false;
        s.Dialogue.Begin(target, "Mbah Karto", T("Guru Silat", "Silat Master"), false);
        _brawl.PlayerSpirit = 1;
        s.Dialogue.Say(_done
            ? T("Hebat, Cu. Ingat: pendekar sejati menang tanpa membuat lawan malu.", "Well done, child. Remember: a true pendekar wins without shaming the opponent.")
            : T("Minum dulu teh jahenya. Semangatmu pulih! Rangkai pukulan untuk kombo, makin kuat.", "Have some ginger tea. Your spirit is restored! Chain strikes for combos, they hit harder."));
        return true;
    }

    public void GetMeters(GameSession s, List<HudMeter> meters)
    {
        meters.Add(new HudMeter(T("Semangat", "Spirit"), _brawl.PlayerSpirit, _brawl.PlayerSpirit < 0.3f ? MeterTone.Danger : MeterTone.Good));
        meters.Add(new HudMeter(T("Langkah Harimau", "Tiger Step"), 1 - MathX.Clamp01(_dashCooldown / 1.2f), MeterTone.Neutral));
        if (_boss is { Down: false, Gone: false } b) meters.Add(new HudMeter("Bang Jago", b.Spirit / b.MaxSpirit, MeterTone.Warning));
    }

    public string? Status(GameSession s)
    {
        if (_done) return T($"Menang! Kombo terbaik x{_brawl.BestCombo}", $"Victory! Best combo x{_brawl.BestCombo}");
        if (_brawl.Combo >= 2) return T($"Kombo x{_brawl.Combo}!", $"Combo x{_brawl.Combo}!");
        if (_brawl.Active == 0) return T($"Gelombang berikut dalam {MathF.Ceiling(MathF.Max(0, _breather))} detik", $"Next wave in {MathF.Ceiling(MathF.Max(0, _breather))} s");
        return T($"Lawan tersisa: {_brawl.Active}", $"Opponents left: {_brawl.Active}");
    }

    public Vector3? NearestThreat(GameSession s, Vector3 from, float range) => _brawl.Nearest(s, from, range) is { } f ? Pos(s, f.E) : null;

    public bool TryCustomGoal(GameSession s, Entity agent, ref AiAgent ai, in Transform t, out Vector3 target)
    {
        target = default;
        if (ai.Kind is not (AgentKind.Companion or AgentKind.AiPlayer) || _brawl.Nearest(s, t.Position, 30) is not { } f) return false;
        target = Pos(s, f.E);
        return true;
    }

    public void Save(Dictionary<string, string> st) { st["wave"] = _wave.ToString(); st["done"] = _done ? "1" : "0"; }
    public void Load(Dictionary<string, string> st) { _done = st.GetValueOrDefault("done") == "1"; }
}
