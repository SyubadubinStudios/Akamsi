using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using static Akamsi.Games.GameKit;

namespace Akamsi.Games.KerajaanLangit;

/// <summary>
/// Kerajaan Langit: a light kingdom-building strategy game above the clouds. Walk between three sky islands, build on
/// empty plots (rice terraces, woodcutters, quarries, joglo houses, watchtowers), balance padi, wood and stone, and
/// shelter your islands from wind storms with watchtowers. Reach twenty citizens and raise the Wind Gate.
/// </summary>
public sealed class KerajaanLangitMode : IGameMode
{
    public const string Id = "kerajaan-langit";
    private const string Q = "gerbang-angin";

    private sealed record Building(string Key, string Prefab, string Id, string En, int Padi, int Kayu, int Batu, string Makes, float Rate, int Pop);
    private static readonly Building[] Kinds =
    [
        new("sawah", "sawah", "Sawah Terasering", "Rice Terrace", 0, 4, 0, "padi", 0.5f, 0),
        new("penebang", "pondok_penebang", "Pondok Penebang", "Woodcutter", 4, 2, 0, "kayu", 0.35f, 1),
        new("tambang", "tambang_batu", "Tambang Batu", "Quarry", 4, 4, 0, "batu", 0.3f, 1),
        new("joglo", "rumah_joglo", "Rumah Joglo", "Joglo House", 8, 8, 4, "", 0, 5),
        new("menara", "menara_angin", "Menara Angin", "Wind Tower", 6, 10, 8, "", 0, 0),
    ];
    private static readonly (string Key, Vector3 Center, string Id, string En)[] Islands =
    [
        ("timur", new(40, 0, 0), "Pulau Timur", "East Isle"),
        ("barat", new(-40, 0, 0), "Pulau Barat", "West Isle"),
        ("utara", new(0, 0, 44), "Pulau Utara", "North Isle"),
    ];

    public GameInfo Info { get; } = new(Id, "KL",
        new Line("Kerajaan Langit", "Sky Kingdom"),
        new Line("Pulau Awan · Istana · Gerbang Angin", "Cloud Isles · Palace · Wind Gate"),
        new Line("Bangun kerajaan di atas awan, lindungi dari badai angin, dan dirikan Gerbang Angin.", "Build a kingdom above the clouds, shield it from wind storms and raise the Wind Gate."),
        new Line("Strategi Fantasi", "Fantasy Strategy"), 1, 4, true);

    private sealed class Plot { public Entity Marker; public Vector3 At; public int Island; public int Kind = -1; public Entity Built = Entity.Null; public float Damaged; }

    private readonly List<Plot> _plots = [];
    private readonly float[] _stock = new float[3]; // padi, kayu, batu
    private float _stormTimer = 80, _stormFlash;
    private int _stormIsland = -1;
    private bool _gateBuilt;
    private static readonly string[] Res = ["padi", "kayu", "batu"];

    public float Stock(int resource) => _stock[resource];
    public int BuiltCount => _plots.Count(p => p.Kind >= 0);
    public IEnumerable<Entity> EmptyPlots => _plots.Where(p => p.Kind < 0).Select(p => p.Marker);
    public bool GateBuilt => _gateBuilt;

    public SceneDocument CreateScene()
    {
        var d = new SceneDocument
        {
            Name = "Kerajaan Langit", Author = "Syubadubin Studios", Genre = "Fantasy Strategy",
            Description = "Pulau-pulau di atas awan.",
            Environment = { TimeOfDay = 8.8f, TimeFlows = false, Sky = SkyPreset.Pagi, FogDensity = 0.0075f },
            Terrain = { Size = 140, Seed = 9090, HillHeight = 3f, FlatRadius = 60, Theme = "langit", WaterLevel = -0.35f },
        };
        // Royal marble terrace under Istana Langit & Wind Gate plaza
        d.Terrain.Areas.Add(new TerrainArea { Kind = "marble", Ring = RectRing(0, -18, 12, 11), FlattenTo = float.NaN });
        d.Terrain.Areas.Add(new TerrainArea { Kind = "marble", Ring = RectRing(0, 14, 7.5f, 6.5f), FlattenTo = float.NaN });
        d.Put("spawn_player", 0, -10);
        d.Put("istana_langit", 0, -24, 0, 1f, T("Istana Langit", "Sky Palace")).Prop("place", "istana");
        d.Put("lentera_langit", -7.5f, -16); d.Put("lentera_langit", 7.5f, -16);
        d.Put("lentera_langit", -5.5f, 10); d.Put("lentera_langit", 5.5f, 10);
        d.Put("bunga_kampung", -8.5f, -19); d.Put("bunga_kampung", 8.5f, -19);
        d.Put("bunga_kampung", -6.5f, -12); d.Put("bunga_kampung", 6.5f, -12);
        d.Put("npc", 4, -14, MathF.PI, 1, "Patih Bayu").Prop("character", "patih_bayu");
        d.Put("lahan_bangun", 0, 14, MathF.PI, 1.15f, T("Lahan Gerbang Angin", "Wind Gate Plot")).Prop("place", "gerbang").Prop("interact", "Use");
        foreach (var (key, c, nid, _) in Islands)
        {
            Vector3 roadEnd = Vector3.Lerp(new Vector3(0, 0, -10), c, 0.80f);
            if (key == "utara")
            {
                d.Road(0, -10, 0, 9.5f, 4.2f, "plaza");
                d.Road(0, 18.5f, 0, 34.5f, 4.2f, "plaza");
            }
            else
            {
                d.Road(0, -10, roadEnd.X, roadEnd.Z, 4.2f, "plaza");
            }
            // Glowing celestial crystal pillars lining the sky-island causeways!
            Vector3 mid1 = Vector3.Lerp(new Vector3(0, 0, -10), c, 0.48f);
            Vector3 mid2 = Vector3.Lerp(new Vector3(0, 0, -10), c, 0.68f);
            Vector3 perp = Vector3.Normalize(new Vector3(-(c.Z + 10), 0, c.X)) * 3.4f;
            d.Put("lentera_langit", mid1.X + perp.X, mid1.Z + perp.Z);
            d.Put("lentera_langit", mid1.X - perp.X, mid1.Z - perp.Z);
            d.Put("lentera_langit", mid2.X + perp.X, mid2.Z + perp.Z);
            d.Put("lentera_langit", mid2.X - perp.X, mid2.Z - perp.Z);
            d.Put("spanduk", c.X, c.Z, MathF.Atan2(-c.X, -c.Z), 1, nid);
            d.Put("bunga_kampung", c.X + 2.6f, c.Z + 1.8f);
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * MathF.Tau + MathF.PI * 0.25f;
                d.Put("lahan_bangun", c.X + MathF.Cos(a) * 9, c.Z + MathF.Sin(a) * 9, a, 1f, T("Lahan Kosong", "Empty Plot")).Prop("plot", key).Prop("interact", "Use");
            }
            // Lush island-edge greenery & wildflower tufts safely on each plateau (never on bridges!)
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * MathF.Tau + 0.15f;
                float r = 13.5f + (i % 2) * 1.5f;
                d.TryPutClear(i % 2 == 0 ? "rumput_liar" : "pakis_hutan", c.X + MathF.Cos(a) * r, c.Z + MathF.Sin(a) * r, a, 1.1f);
            }
            d.TryPutClear("pohon_mangga", c.X + (c.X >= 0 ? 14f : -14f), c.Z + 6f, 0.5f, 1.05f);
            d.TryPutClear("pohon_kelapa", c.X + (c.X >= 0 ? 12f : -12f), c.Z - 9f, 1.2f, 1.0f);
        }
        // Central Royal Island meadow grass & palms (automatically skips sky bridges & marble plazas!)
        for (int i = 0; i < 12; i++)
        {
            float a = i / 12f * MathF.Tau;
            d.TryPutClear(i % 2 == 0 ? "rumput_liar" : "pakis_hutan", MathF.Cos(a) * 16f, -6f + MathF.Sin(a) * 18f, a, 1.1f);
        }
        d.TryPutClear("pohon_kelapa", -14, -22, 0.4f, 1.1f);
        d.TryPutClear("pohon_kelapa", 14, -22, 2.2f, 1.1f);
        d.TryPutClear("pohon_mangga", -15, 6, 1.0f, 1.1f);
        d.TryPutClear("pohon_mangga", 15, 6, 2.6f, 1.1f);
        // Sculpted floating sky-rock islets hovering in the clouds around the horizon!
        (float X, float Y, float Z, float Sc)[] floaters =
        [
            ( 64,  6.2f,  18, 1.5f), ( 56,  4.8f, -24, 1.3f), ( 34,  7.5f,  46, 1.6f),
            (-34,  7.2f,  46, 1.5f), (-62,  5.5f,  20, 1.4f), (-56,  4.5f, -24, 1.3f),
            ( 26,  5.2f, -44, 1.4f), (-26,  6.0f, -44, 1.5f), ( 68,  9.0f,  -4, 1.7f),
            (  0,  8.5f,  72, 1.8f),
        ];
        for (int i = 0; i < floaters.Length; i++)
        {
            var fl = floaters[i];
            d.Add("pulau_awan", new Vector3(fl.X, fl.Y, fl.Z), i * 0.9f, fl.Sc, "Pulau Awan").Prop("noSnap", "1");
        }
        d.StoryNotes.Add("Kerajaan Langit: strategi santai tanpa perang; tantangannya badai angin.");
        return d;
    }

    public void Register(GameSession s)
    {
        s.Characters.Add(new CharacterDef
        {
            Id = "patih_bayu", Name = "Patih Bayu", Title = new("Penasihat Kerajaan", "Royal Advisor"), Personality = Personality.Penolong, Kind = AgentKind.Villager,
            Look = Look(0x2E3F7A, 0xEFE8D6, HairStyle.Blangkon, OutfitStyle.Batik, BodyShape.Tall, 2, 4, 0xC99A1E, 6),
            Lines = [new("Sawah memberi padi, padi memberi rakyat tenaga. Mulailah dari sana, Paduka.", "Rice terraces give padi, padi feeds the people. Start there, Your Highness.")],
            Persona = "Penasihat kerajaan yang tenang dan bijak, gemar perumpamaan angin.",
        });
        s.Quests.Define(new QuestDef
        {
            Id = Q, Title = new("Gerbang Angin", "The Wind Gate"), RewardCoins = 130,
            Objectives =
            [
                new(new("Bangun 2 sawah terasering", "Build 2 rice terraces"), 2),
                new(new("Bangun 2 rumah joglo", "Build 2 joglo houses"), 2),
                new(new("Dirikan menara angin", "Raise a wind tower")),
                new(new("Capai 20 penduduk", "Reach 20 citizens"), 20),
                new(new("Dirikan Gerbang Angin (30 padi, 30 kayu, 20 batu)", "Raise the Wind Gate (30 padi, 30 wood, 20 stone)")),
            ],
        });
    }

    public void Start(GameSession s)
    {
        s.AmbienceProfile = SoundIds.Profiles.Kampung;
        s.Quests.Start(Q);
        _stock[0] = 10; _stock[1] = 14; _stock[2] = 4;
        foreach (var (id, e) in s.BySceneId)
        {
            var o = s.Scene.Find(id);
            if (o?.Prefab == "pulau_awan" && s.World.Has<Renderable>(e)) s.World.Get<Renderable>(e).Bob = 0.28f;
            if (o?.Properties.GetValueOrDefault("plot") is not { } key) continue;
            _plots.Add(new Plot { Marker = e, At = o.Position, Island = Array.FindIndex(Islands, i => i.Key == key) });
        }
        foreach (var c in s.Companions) s.World.Get<AiAgent>(c).Command = AiCommand.Follow;
        s.ShowToast(T("E di lahan kosong: bangun · Jaga persediaan padi, kayu, batu", "E on an empty plot: build · Keep padi, wood and stone stocked"));
    }

    public int Population => _plots.Where(p => p.Kind >= 0).Sum(p => Kinds[p.Kind].Pop);

    public void Update(GameSession s, float dt)
    {
        if (!s.World.IsAlive(s.Player)) return;
        foreach (var p in _plots)
        {
            if (p.Kind < 0) continue;
            if (p.Damaged > 0) { p.Damaged -= dt; continue; }
            var k = Kinds[p.Kind];
            if (k.Makes.Length > 0) _stock[Array.IndexOf(Res, k.Makes)] += k.Rate * dt;
        }
        // citizens eat a little padi
        _stock[0] = MathF.Max(0, _stock[0] - Population * 0.01f * dt);
        int popStage = s.Quests.Stage(Q);
        if (popStage == 3) { int have = s.Quests.States[Q].Progress; for (int i = have; i < Math.Min(20, Population); i++) s.Quests.Advance(Q, 1, onlyStage: 3); }

        _stormFlash = MathF.Max(0, _stormFlash - dt);
        _stormTimer -= dt;
        if (_stormTimer <= 0)
        {
            _stormTimer = s.Rng.Range(60f, 85f);
            _stormIsland = s.Rng.Range(0, Islands.Length);
            bool shielded = _plots.Any(p => p.Island == _stormIsland && p.Kind == 4);
            s.ShakeRequest = 0.5f;
            _stormFlash = 3;
            s.PlaySound(SoundIds.AmbDesertWind, Islands[_stormIsland].Center, 1f, 0.8f);
            if (shielded) s.ShowToast(T($"Badai angin menerpa {Islands[_stormIsland].Id}, tapi menara angin menahannya!", $"A wind storm hits the {Islands[_stormIsland].En}, but the wind tower holds it back!"));
            else
            {
                int hit = 0;
                foreach (var p in _plots.Where(p => p.Island == _stormIsland && p.Kind >= 0)) { p.Damaged = 30; hit++; }
                s.ShowToast(T($"Badai angin di {Islands[_stormIsland].Id}! {hit} bangunan berhenti bekerja 30 detik. Bangun menara angin!", $"Wind storm on the {Islands[_stormIsland].En}! {hit} buildings stop for 30 s. Build a wind tower!"));
            }
        }
    }

    public bool OnInteract(GameSession s, Entity actor, Entity target)
    {
        if (actor != s.Player) return false;
        if (s.World.TryGet<CharacterRef>(target, out var cr) && cr.Id == "patih_bayu")
        {
            s.Dialogue.Begin(target, "Patih Bayu", T("Penasihat Kerajaan", "Royal Advisor"), false);
            s.Dialogue.Say(_gateBuilt
                ? T("Gerbang Angin berdiri! Rakyat menari di atas awan, Paduka.", "The Wind Gate stands! The people dance above the clouds, Your Highness.")
                : T($"Penduduk {Population}. Badai berikutnya sekitar {MathF.Ceiling(_stormTimer)} detik lagi. Menara angin melindungi satu pulau.", $"Citizens: {Population}. Next storm in about {MathF.Ceiling(_stormTimer)} s. A wind tower shields one island."));
            return true;
        }
        var plot = _plots.FirstOrDefault(p => p.Marker == target || p.Built == target);
        if (plot is not null)
        {
            _pendingPlot = plot;
            if (plot.Kind >= 0)
            {
                s.Dialogue.Begin(target, T(Kinds[plot.Kind].Id, Kinds[plot.Kind].En), T(Islands[plot.Island].Id, Islands[plot.Island].En), false);
                s.Dialogue.Say(plot.Damaged > 0 ? T($"Sedang diperbaiki rakyat... {MathF.Ceiling(plot.Damaged)} detik.", $"Citizens are repairing it... {MathF.Ceiling(plot.Damaged)} s.") : T("Bekerja dengan baik.", "Working well."));
                return true;
            }
            s.Dialogue.Begin(target, T("Lahan Kosong", "Empty Plot"), T(Islands[plot.Island].Id, Islands[plot.Island].En), false);
            s.Dialogue.Choice("build", T("Bangun apa di sini?", "What will you build here?"),
                Kinds.Select(k => $"{T(k.Id, k.En)} ({Cost(k)})").ToArray(), DialogueOwner.Mode);
            return true;
        }
        if (s.World.TryGet<SceneId>(target, out var sid) && s.Scene.Find(sid.Value)?.Properties.GetValueOrDefault("place") == "gerbang")
        {
            if (_gateBuilt) return true;
            if (s.Quests.Stage(Q) < 4) { s.ShowToast(T("Rakyat belum cukup untuk membangun Gerbang Angin.", "Not enough citizens to build the Wind Gate yet.")); return true; }
            if (_stock[0] < 30 || _stock[1] < 30 || _stock[2] < 20) { s.ShowToast(T("Butuh 30 padi, 30 kayu, 20 batu.", "Needs 30 padi, 30 wood, 20 stone.")); return true; }
            _stock[0] -= 30; _stock[1] -= 30; _stock[2] -= 20;
            _gateBuilt = true;
            s.SpawnPrefab("gerbang_angin", s.World.Get<Transform>(target).Position + new Vector3(0, 0, 4), MathF.PI);
            s.Quests.Advance(Q, 1, onlyStage: 4);
            s.World.Query<CharacterBody, Actor>((Entity e, ref CharacterBody b, ref Actor a) => { if (a.Faction != Faction.Ghost) CharacterMotor.PlayEmote(ref b, Emotes.Cheer, 3f); });
            return true;
        }
        return false;
    }

    private Plot? _pendingPlot;

    private string Cost(Building k)
    {
        var parts = new List<string>();
        if (k.Padi > 0) parts.Add($"{k.Padi} padi");
        if (k.Kayu > 0) parts.Add($"{k.Kayu} {T("kayu", "wood")}");
        if (k.Batu > 0) parts.Add($"{k.Batu} {T("batu", "stone")}");
        return string.Join(", ", parts);
    }

    public void OnChoice(GameSession s, string choiceId, int index)
    {
        if (choiceId != "build" || _pendingPlot is not { Kind: < 0 } plot || index < 0 || index >= Kinds.Length) return;
        var k = Kinds[index];
        if (_stock[0] < k.Padi || _stock[1] < k.Kayu || _stock[2] < k.Batu) { s.ShowToast(T($"Bahan kurang: {Cost(k)}", $"Not enough materials: {Cost(k)}")); return; }
        _stock[0] -= k.Padi; _stock[1] -= k.Kayu; _stock[2] -= k.Batu;
        plot.Kind = index;
        s.World.Get<Renderable>(plot.Marker).Hidden = true;
        var built = s.SpawnPrefab(k.Prefab, s.Terrain.Snap(plot.At), MathF.Atan2(Islands[plot.Island].Center.X - plot.At.X, Islands[plot.Island].Center.Z - plot.At.Z));
        plot.Built = built;
        if (built != Entity.Null && !s.World.Has<Interactable>(built)) s.World.Add(built, new Interactable { Kind = InteractKind.Use, Radius = 4f, PromptKey = "hud.use", Enabled = true });
        s.PlaySound(SoundIds.QuestComplete, plot.At, 0.5f, 1.2f);
        s.ShowToast(T($"{k.Id} dibangun di {Islands[plot.Island].Id}!", $"{k.En} built on the {Islands[plot.Island].En}!"));
        int stage = s.Quests.Stage(Q);
        if (stage == 0 && k.Key == "sawah") s.Quests.Advance(Q, 1, onlyStage: 0);
        else if (stage == 1 && k.Key == "joglo") s.Quests.Advance(Q, 1, onlyStage: 1);
        else if (stage == 2 && k.Key == "menara") s.Quests.Advance(Q, 1, onlyStage: 2);
    }

    public void GetMeters(GameSession s, List<HudMeter> meters)
    {
        meters.Add(new HudMeter(T("Penduduk", "Citizens"), MathX.Clamp01(Population / 20f), Population >= 20 ? MeterTone.Good : MeterTone.Neutral, $"{Population}/20"));
        meters.Add(new HudMeter(T("Badai berikut", "Next storm"), 1 - MathX.Clamp01(_stormTimer / 85f), _stormTimer < 15 ? MeterTone.Danger : MeterTone.Neutral, $"{MathF.Ceiling(_stormTimer)} s"));
    }

    public void GetPanels(GameSession s, List<HudPanel> panels)
    {
        panels.Add(new HudPanel(T("Lumbung Kerajaan", "Royal Stores"),
        [
            $"Padi  {_stock[0]:0}",
            $"{T("Kayu", "Wood")}  {_stock[1]:0}",
            $"{T("Batu", "Stone")}  {_stock[2]:0}",
            T($"Bangunan: {_plots.Count(p => p.Kind >= 0)}/{_plots.Count}", $"Buildings: {_plots.Count(p => p.Kind >= 0)}/{_plots.Count}"),
        ], _stock[0] < 3 && Population > 0 ? T("Padi menipis! Bangun sawah.", "Padi is running low! Build terraces.") : null, _stock[0] < 3 && Population > 0 ? MeterTone.Warning : MeterTone.Neutral));
    }

    public string? Status(GameSession s) => _gateBuilt ? T("Gerbang Angin berdiri. Kerajaan Langit jaya!", "The Wind Gate stands. Long live the Sky Kingdom!")
        : _stormFlash > 0 ? T("BADAI ANGIN!", "WIND STORM!") : null;

    public HudMap? Map(GameSession s)
    {
        var m = new HudMap { ViewRadius = 70 };
        for (int i = 0; i < Islands.Length; i++)
        {
            bool tower = _plots.Any(p => p.Island == i && p.Kind == 4);
            m.Markers.Add(new HudMapMarker(Islands[i].Center, T(Islands[i].Id, Islands[i].En), tower ? MeterTone.Good : i == _stormIsland && _stormFlash > 0 ? MeterTone.Danger : MeterTone.Neutral));
        }
        return m;
    }

    public void Save(Dictionary<string, string> st)
    {
        for (int i = 0; i < 3; i++) st["res" + i] = F(_stock[i]);
        st["plots"] = string.Join(",", _plots.Select(p => p.Kind));
        st["gate"] = _gateBuilt ? "1" : "0";
    }

    private int[]? _loadedKinds;

    public void Load(Dictionary<string, string> st)
    {
        for (int i = 0; i < 3; i++) _stock[i] = PF(st, "res" + i, _stock[i]);
        _gateBuilt = st.GetValueOrDefault("gate") == "1";
        _loadedKinds = st.TryGetValue("plots", out var p) ? p.Split(',').Select(x => int.TryParse(x, out int k) ? k : -1).ToArray() : null;
        for (int i = 0; _loadedKinds is not null && i < Math.Min(_loadedKinds.Length, _plots.Count); i++) _plots[i].Kind = _loadedKinds[i];
    }
}
