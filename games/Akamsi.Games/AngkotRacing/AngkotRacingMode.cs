using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using static Akamsi.Games.GameKit;

namespace Akamsi.Games.AngkotRacing;

/// <summary>
/// Angkot Racing: arcade racing round the kampung loop. Drive your angkot through the checkpoints for three laps
/// against AI drivers (always labeled AI), pick up passengers waiting at the halte for bonus points, and hold Shift
/// to floor it. Driving is arcade-style: the angkot follows the player's character controller at speed.
/// </summary>
public sealed class AngkotRacingMode : IGameMode
{
    public const string Id = "angkot-racing";
    private const string Q = "juara-trayek";
    private const int Laps = 3, Capacity = 8;
    private static readonly Vector3[] Checkpoints =
    [
        new(0, 0, -62), new(48, 0, -62), new(68, 0, -42), new(68, 0, 40), new(48, 0, 60),
        new(-48, 0, 60), new(-68, 0, 40), new(-68, 0, -42), new(-48, 0, -62),
    ];
    private static readonly Vector3[] Halte = [new(72, 0, 0), new(0, 0, 64), new(-72, 0, 0)];

    public GameInfo Info { get; } = new(Id, "AR",
        new Line("Angkot Racing", "Angkot Racing"),
        new Line("Terminal · Pasar · Tanjakan · Jembatan", "Terminal · Market · Hill · Bridge"),
        new Line("Balap angkot keliling kampung: lewati pos, angkut penumpang, jadi juara trayek!", "Race angkots round the kampung: hit the checkpoints, pick up passengers, rule the route!"),
        new Line("Balap Arcade", "Arcade Racing"), 1, 8, true);

    private sealed class Racer
    {
        public Entity E, Car;
        public int Lap, Cp = 1, Passengers;
        public float FinishTime = -1;
        public bool Player;
        public string Name = "";
    }

    private readonly List<Racer> _racers = [];
    private readonly List<(Entity E, int Halte)> _waiting = [];
    private Entity _marker = Entity.Null;
    private float _countdown = 4, _raceTime, _halteTimer;
    private int _delivered;
    private bool _finished;

    public static IReadOnlyList<Vector3> Track => Checkpoints;
    public static IReadOnlyList<Vector3> Stops => Halte;
    public bool Started => _countdown <= 0;
    public bool Finished => _finished;
    public int PlayerLap => _racers.FirstOrDefault(r => r.Player)?.Lap ?? 0;
    public int PlayerCheckpoint => _racers.FirstOrDefault(r => r.Player)?.Cp ?? 0;
    public int PlayerPassengers => _racers.FirstOrDefault(r => r.Player)?.Passengers ?? 0;

    public SceneDocument CreateScene()
    {
        var d = new SceneDocument
        {
            Name = "Angkot Racing", Author = "Syubadubin Studios", Genre = "Arcade Racing",
            Description = "Sirkuit trayek keliling kampung.",
            Environment = { TimeOfDay = 15.8f, TimeFlows = false, Sky = SkyPreset.Siang, FogDensity = 0.0065f },
            Terrain = { Size = 180, Seed = 3030, HillHeight = 6.5f, FlatRadius = 78, Theme = "kampung", WaterLevel = -2f },
        };
        d.Terrain.Areas.Add(new TerrainArea { Kind = "konblok", Ring = RectRing(30, -72, 7, 5), FlattenTo = 0.05f });
        d.Terrain.Areas.Add(new TerrainArea { Kind = "konblok", Ring = RectRing(-30, -72, 7, 5), FlattenTo = 0.05f });
        for (int i = 0; i < Checkpoints.Length; i++)
        {
            var a = Checkpoints[i]; var b = Checkpoints[(i + 1) % Checkpoints.Length];
            d.Road(a.X, a.Z, b.X, b.Z, 9.5f, "race_road");
        }
        d.Put("spawn_player", -4, -62, MathF.PI / 2);
        d.Put("gerbang_balap", 0, -62, MathF.PI / 2, 1f, "Garis Start · Terminal Kampung").Prop("place", "start");
        d.Put("spanduk", 8, -52, 0, 1, "Juara Trayek 2026");
        d.Put("bunga_kampung", 4, -55); d.Put("bunga_kampung", 12, -55);
        d.Put("bunga_kampung", -4, -55); d.Put("lampu_jalan", 16, -55); d.Put("lampu_jalan", -16, -55);
        d.Put("lampu_jalan", 36, -55); d.Put("lampu_jalan", -36, -55);
        d.Put("pembatas_balap", 12, -68.5f, 0, 1f);
        d.Put("pembatas_balap", -12, -68.5f, 0, 1f);
        d.Put("pembatas_balap", 52, -68.5f, 0.35f, 1.1f);
        d.Put("pembatas_balap", 74.5f, -44, MathF.PI / 2, 1.1f);
        d.Put("pembatas_balap", 74.5f, 44, MathF.PI / 2, 1.1f);
        d.Put("pembatas_balap", -74.5f, 44, MathF.PI / 2, 1.1f);
        d.Put("pembatas_balap", -74.5f, -44, MathF.PI / 2, 1.1f);
        for (int i = 0; i < Halte.Length; i++)
        {
            var h = Halte[i];
            float hyaw = h.X > 0 ? -MathF.PI / 2 : h.X < 0 ? MathF.PI / 2 : MathF.PI;
            float hx = h.X + (h.X > 0 ? 6 : h.X < 0 ? -6 : 0);
            float hz = h.Z + (h.Z > 0 ? 6 : 0);
            d.Terrain.Areas.Add(new TerrainArea { Kind = "konblok", Ring = RectRing(hx, hz, 4.5f, 4.5f), FlattenTo = 0.05f });
            d.Put("halte_angkot", hx, hz, hyaw, 1, "Halte").Prop("place", "halte" + i);
            d.Put("bunga_kampung", hx + 3.2f, hz);
        }
        d.Put("warung", 30, -72, 0, 1, "Pasar Pagi");
        d.Put("warung", -30, -72, 0);
        d.Put("rumah_joglo", 0, -82, 0, 1f, "Balai Kampung");
        d.Put("rumah_kampung", 80, 30, -MathF.PI / 2);
        d.Put("rumah_kampung", 80, -18, -MathF.PI / 2);
        d.Put("rumah_kampung", -80, -30, MathF.PI / 2);
        d.Put("rumah_kampung", -80, 18, MathF.PI / 2);
        d.Put("pohon_beringin", 0, 0, 0, 1.35f, "Beringin Tengah");
        d.Put("motor_bebek", 60, -10, 0.3f);
        d.Put("gerobak_bakso", -60, 20, 1.2f);
        d.Scatter("pohon_kelapa", 26, 40, 88, 61);
        d.Scatter("pohon_mangga", 14, 10, 50, 62);
        d.Scatter("sawah", 8, 12, 46, 63, 1, 1.35f, 0);
        d.Scatter("rumput_liar", 52, 6, 52, 64, 0.85f, 1.4f, 0);
        d.Scatter("pakis_hutan", 24, 10, 50, 65, 0.8f, 1.3f, 0);
        return d;
    }

    public void Register(GameSession s)
    {
        s.Quests.Define(new QuestDef
        {
            Id = Q, Title = new("Juara Trayek", "Route Champion"), RewardCoins = 100,
            Objectives =
            [
                new(new("Selesaikan 3 putaran", "Finish 3 laps"), Laps),
                new(new("Antar penumpang", "Carry passengers"), 6),
            ],
        });
    }

    public void Start(GameSession s)
    {
        s.AmbienceProfile = SoundIds.Profiles.Kampung;
        s.Quests.Start(Q);
        var spawn = Checkpoints[0];
        AddRacer(s, s.Player, true, T("Kamu", "You"));
        int i = 1;
        foreach (var bot in s.AiPlayers)
        {
            ref var t = ref s.World.Get<Transform>(bot);
            t.Position = s.Terrain.Snap(spawn + new Vector3(-4 - i * 5, 0, (i % 2 == 0 ? 3 : -3)));
            AddRacer(s, bot, false, s.World.TryGet<Named>(bot, out var n) ? n.Value : "AI");
            i++;
        }
        foreach (var c in s.Companions) s.World.Get<Transform>(c).Position = s.Terrain.Snap(new Vector3(6, 0, -52 + s.Companions.IndexOf(c) * 2)); // cheering at the start line
        _marker = s.SpawnPrefab("penanda_ritual", Checkpoints[1]);
        for (int h = 0; h < Halte.Length; h++) SpawnPassenger(s, h);
        s.ShowToast(T("WASD: setir · Shift: gas pol · lewati pos kuning", "WASD: steer · Shift: full throttle · hit the yellow checkpoints"));
    }

    private void AddRacer(GameSession s, Entity e, bool player, string name)
    {
        var car = s.SpawnPrefab("angkot_balap", new Vector3(0, -80, 0)); // collider stays far below the map; the model follows the racer
        ref var b = ref s.World.Get<CharacterBody>(e);
        b.WalkSpeed = 0; b.RunSpeed = 0; b.Radius = 1.1f;
        s.World.Get<Renderable>(e).Hidden = true;
        if (s.World.TryGet<Renderable>(car, out _))
        {
            var palette = new[] { new Vector3(0.98f, 0.80f, 0.16f), new Vector3(0.14f, 0.72f, 0.42f), new Vector3(0.18f, 0.62f, 0.96f), new Vector3(0.92f, 0.22f, 0.20f), new Vector3(0.98f, 0.48f, 0.14f) };
            s.World.Get<Renderable>(car).Tint = palette[_racers.Count % palette.Length];
        }
        _racers.Add(new Racer { E = e, Car = car, Player = player, Name = name });
    }

    private void SpawnPassenger(GameSession s, int h)
    {
        var look = Look(s.Rng.Pick([0xD8473A, 0x2F7D5C, 0x3D7DD8, 0xF5C542]), 0x2A3B5A, s.Rng.Pick([HairStyle.Hijab, HairStyle.Short, HairStyle.Peci]), OutfitStyle.Casual, s.Rng.Pick([BodyShape.Average, BodyShape.Elder, BodyShape.Child]), s.Rng.Range(0, 4));
        var p = Halte[h] + new Vector3(s.Rng.Range(-2f, 2f), 0, s.Rng.Range(-2f, 2f)) + Vector3.Normalize(Halte[h]) * 5;
        var e = s.SpawnCharacter(s.Terrain.Snap(p), 0, look, T("Penumpang", "Passenger"), Faction.Villager, false);
        ref var b = ref s.World.Get<CharacterBody>(e);
        CharacterMotor.PlayEmote(ref b, Emotes.Wave, 3f);
        _waiting.Add((e, h));
    }

    public void Update(GameSession s, float dt)
    {
        if (!s.World.IsAlive(s.Player)) return;
        if (_countdown > 0)
        {
            int before = (int)MathF.Ceiling(_countdown);
            _countdown -= dt;
            int after = (int)MathF.Ceiling(_countdown);
            if (after != before) { s.PlaySound(after > 0 ? SoundIds.UiClick : SoundIds.Whistle, null, 0.8f, after > 0 ? 1f : 1.2f); s.ShowToast(after > 0 ? after.ToString() : T("GAS!", "GO!")); }
            if (_countdown <= 0)
                foreach (var r in _racers)
                {
                    ref var b = ref s.World.Get<CharacterBody>(r.E);
                    float skill = r.Player ? 1 : s.Options.AiDifficulty switch { Difficulty.Pemula => 0.78f, Difficulty.Jago => 0.95f, Difficulty.Legenda => 1.0f, _ => 0.88f };
                    b.WalkSpeed = (r.Player ? 11f : 13.5f) * skill;
                    b.RunSpeed = 17f * skill;
                }
        }
        else if (!_finished) _raceTime += dt;

        foreach (var r in _racers)
        {
            if (!s.World.IsAlive(r.E)) continue;
            var t = s.World.Get<Transform>(r.E);
            var b = s.World.Get<CharacterBody>(r.E);
            if (s.World.IsAlive(r.Car))
            {
                ref var ct = ref s.World.Get<Transform>(r.Car);
                ct.Position = t.Position;
                float yaw = b.Velocity.LengthSquared() > 1 ? MathF.Atan2(b.Velocity.X, b.Velocity.Z) : b.Yaw;
                ct.SetYaw(MathX.LerpAngle(ct.Yaw, yaw, MathX.Damp(8, dt)));
            }
            if (r.FinishTime >= 0 || _countdown > 0) continue;
            if (MathX.DistanceXZ(t.Position, Checkpoints[r.Cp]) < 10)
            {
                if (r.Cp == 0)
                {
                    r.Lap++;
                    if (r.Player) { s.Quests.Advance(Q, 1, onlyStage: 0); s.PlaySound(SoundIds.Goal, null, 0.7f); }
                    if (r.Lap >= Laps) { r.FinishTime = _raceTime; Finish(s, r); continue; }
                    if (r.Player) s.ShowToast(T($"Putaran {r.Lap + 1}/{Laps}!", $"Lap {r.Lap + 1}/{Laps}!"));
                }
                r.Cp = (r.Cp + 1) % Checkpoints.Length;
                if (r.Player && s.World.IsAlive(_marker)) s.World.Get<Transform>(_marker).Position = s.Terrain.Snap(Checkpoints[r.Cp]);
            }
            // passengers board when you pull up close
            if (r.Player && r.Passengers < Capacity)
                for (int i = _waiting.Count - 1; i >= 0; i--)
                {
                    var (pe, h) = _waiting[i];
                    if (MathX.DistanceXZ(Pos(s, pe), t.Position) > 6) continue;
                    r.Passengers++;
                    _delivered++;
                    if (s.Quests.Stage(Q) == 1) s.Quests.Advance(Q, 1, onlyStage: 1);
                    s.World.Get<Renderable>(pe).Hidden = true;
                    s.World.Get<Transform>(pe).Position += new Vector3(0, -60, 0);
                    _waiting.RemoveAt(i);
                    s.PlaySound(SoundIds.Pickup, t.Position, 0.7f);
                    s.ShowToast(T($"Penumpang naik! ({r.Passengers}/{Capacity})", $"Passenger aboard! ({r.Passengers}/{Capacity})"));
                }
        }
        _halteTimer -= dt;
        if (_halteTimer <= 0)
        {
            _halteTimer = 14;
            for (int h = 0; h < Halte.Length; h++) if (_waiting.Count(w => w.Halte == h) < 2) SpawnPassenger(s, h);
        }
    }

    private void Finish(GameSession s, Racer r)
    {
        int place = _racers.Count(o => o.FinishTime >= 0);
        if (r.Player)
        {
            _finished = true;
            ref var b = ref s.World.Get<CharacterBody>(r.E);
            b.WalkSpeed = 2.2f; b.RunSpeed = 5.2f;
            // count passengers toward the delivery objective, in case the lap objective finished first
            for (int i = 0; i < r.Passengers && s.Quests.IsActive(Q); i++) s.Quests.Advance(Q, 1, onlyStage: 1);
            s.ShowToast(T($"FINIS! Posisi {place} · {Format(_raceTime)} · {r.Passengers} penumpang", $"FINISH! Place {place} · {Format(_raceTime)} · {r.Passengers} passengers"));
            s.World.Query<CharacterBody, Actor>((Entity e, ref CharacterBody cb, ref Actor a) => { if (a.Faction is Faction.Companion) CharacterMotor.PlayEmote(ref cb, Emotes.Cheer, 3f); });
        }
        else s.ShowToast(T($"{r.Name} (AI) finis di posisi {place}", $"{r.Name} (AI) finished in place {place}"));
    }

    private static string Format(float t) => $"{(int)t / 60:00}:{t % 60:00.0}";

    private int PlayerPosition(GameSession s)
    {
        float Progress(Racer r) => r.FinishTime >= 0 ? 1000 - r.FinishTime * 0.001f : r.Lap * 100 + ((r.Cp - 1 + Checkpoints.Length) % Checkpoints.Length) * 10 - MathX.DistanceXZ(Pos(s, r.E), Checkpoints[r.Cp]) * 0.01f;
        var me = _racers.First(r => r.Player);
        float mine = Progress(me);
        return 1 + _racers.Count(r => !r.Player && Progress(r) > mine);
    }

    public bool TryCustomGoal(GameSession s, Entity agent, ref AiAgent ai, in Transform t, out Vector3 target)
    {
        target = default;
        var r = _racers.FirstOrDefault(x => x.E == agent);
        if (r is null || _countdown > 0) return false;
        target = r.FinishTime >= 0 ? Checkpoints[0] + new Vector3(-10, 0, 8) : Checkpoints[r.Cp];
        return true;
    }

    public void GetMeters(GameSession s, List<HudMeter> meters)
    {
        var me = _racers.FirstOrDefault(r => r.Player);
        if (me is null) return;
        meters.Add(new HudMeter(T("Putaran", "Lap"), MathX.Clamp01(me.Lap / (float)Laps), MeterTone.Neutral, $"{Math.Min(me.Lap + 1, Laps)}/{Laps}"));
        meters.Add(new HudMeter(T("Penumpang", "Passengers"), me.Passengers / (float)Capacity, MeterTone.Good, $"{me.Passengers}/{Capacity}"));
        float speed = s.World.Get<CharacterBody>(s.Player).Velocity.Length();
        meters.Add(new HudMeter(T("Kecepatan", "Speed"), MathX.Clamp01(speed / 17f), speed > 15 ? MeterTone.Warning : MeterTone.Neutral, $"{speed * 3.6f:0} km/j"));
    }

    public string? Status(GameSession s)
    {
        if (_countdown > 0) return T($"Bersiap... {MathF.Ceiling(_countdown)}", $"Get ready... {MathF.Ceiling(_countdown)}");
        return T($"Posisi {PlayerPosition(s)}/{_racers.Count} · {Format(_raceTime)}", $"Place {PlayerPosition(s)}/{_racers.Count} · {Format(_raceTime)}");
    }

    public HudMap? Map(GameSession s)
    {
        var m = new HudMap { ViewRadius = 110 };
        var me = _racers.FirstOrDefault(r => r.Player);
        if (me is not null && me.FinishTime < 0) m.Markers.Add(new HudMapMarker(Checkpoints[me.Cp], T("Pos", "Checkpoint"), MeterTone.Warning));
        foreach (var r in _racers.Where(r => !r.Player)) m.Markers.Add(new HudMapMarker(Pos(s, r.E), r.Name + " · AI", MeterTone.Danger));
        foreach (var h in Halte) m.Markers.Add(new HudMapMarker(h, "Halte", MeterTone.Good));
        return m;
    }

    public void Save(Dictionary<string, string> st) { st["delivered"] = _delivered.ToString(); }
    public void Load(Dictionary<string, string> st) { _delivered = PI(st, "delivered"); }
}
