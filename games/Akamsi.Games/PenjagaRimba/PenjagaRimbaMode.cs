using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using static Akamsi.Games.GameKit;

namespace Akamsi.Games.PenjagaRimba;

/// <summary>
/// Penjaga Rimba: survival crafting with a conservation heart. Gather fallen wood, stones and fruit (never cut living
/// trees), cook and craft at the campfire, build a pondok to sleep through the night, fetch water to put out wildfires
/// before they spread, and clear litter. Survive three days with the forest still healthy.
/// </summary>
public sealed class PenjagaRimbaMode : IGameMode
{
    public const string Id = "penjaga-rimba";
    private const string Q = "rimba-lestari";

    public GameInfo Info { get; } = new(Id, "PR",
        new Line("Penjaga Rimba", "Forest Keeper"),
        new Line("Rimba · Sungai · Gua Kapur", "Jungle · River · Limestone Cave"),
        new Line("Bertahan hidup, meramu, dan jaga hutan dari api liar dan sampah.", "Survive, craft, and protect the forest from wildfires and litter."),
        new Line("Survival Crafting", "Survival Crafting"), 1, 6, true);

    private float _hunger = 1, _energy = 1, _forest = 1, _fireTimer = 45, _litterTimer = 20, _lastHour;
    private int _day = 1, _firesOut;
    private bool _hasShelter, _hasBucket, _bucketFull, _done, _sleeping;
    private readonly List<(Entity E, float Timer)> _fires = [];
    private readonly Dictionary<int, float> _harvestCooldown = new();
    private Vector3 _camp, _river;

    public float Hunger => _hunger;
    public float ForestHealth => _forest;
    public bool HasShelter => _hasShelter;
    public bool HasBucket => _hasBucket;
    public bool BucketFull => _bucketFull;
    public int FiresOut => _firesOut;
    public IEnumerable<Entity> ActiveFires => _fires.Select(f => f.E);
    /// <summary>Starts a wildfire right away (used by tests).</summary>
    public void IgniteSoon() => _fireTimer = 0;

    public SceneDocument CreateScene()
    {
        var d = new SceneDocument
        {
            Name = "Penjaga Rimba", Author = "Syubadubin Studios", Genre = "Survival Crafting",
            Description = "Hutan hujan tropis dengan sungai dan gua kapur.",
            Environment = { TimeOfDay = 7.8f, TimeFlows = true, DayLengthMinutes = 6f, Sky = SkyPreset.Pagi, FogDensity = 0.011f },
            Terrain = { Size = 150, Seed = 2727, HillHeight = 8.5f, FlatRadius = 24, Theme = "rimba", WaterLevel = -0.35f },
        };
        // Earthy campfire clearing, karst cave apron & real winding jungle river flowing through Sungai Jernih!
        d.Terrain.Areas.Add(new TerrainArea { Kind = "dirt", Ring = RectRing(0, 0, 7.5f, 6.5f), FlattenTo = 0.1f });
        d.Terrain.Areas.Add(new TerrainArea { Kind = "rock", Ring = RectRing(38, 38, 9f, 9f) });
        d.Road(-44, -56, -34, -16, 6.5f, "water");
        d.Road(-34, -16, -30, 10, 7.5f, "water");
        d.Road(-30, 10, -22, 38, 7.0f, "water");
        d.Road(-22, 38, -10, 68, 6.5f, "water");
        d.Road(-3.2f, 1.2f, -24, 9, 2.2f, "dirt");
        d.Put("spawn_player", 0, -6);
        d.Put("api_unggun", 0, 0, 0, 1.1f, T("Api Unggun", "Campfire")).Prop("place", "camp").Prop("interact", "Ritual");
        d.Put("tikar", 3, -2, 0.4f);
        d.Put("kolam", -30, 10, 0, 1.35f, T("Sungai Jernih", "Clear River")).Prop("place", "sungai").Prop("interact", "Use");
        d.Put("gua_kapur", 40, 40, -2.35f, 1f, T("Gua Kapur", "Limestone Cave")).Prop("place", "gua");
        d.Put("npc", 4, 4, -2.4f, 1, "Kak Rani").Prop("character", "ranger_rani");
        for (int i = 0; i < 12; i++)
        {
            float a = i / 12f * MathF.Tau, r = 14 + i % 3 * 9;
            float rx = MathF.Cos(a) * r, rz = MathF.Sin(a) * r;
            if (!d.IsClear("kayu_tumbang", rx, rz, 1f, roadMargin: 1.5f)) { rx = MathF.Cos(a + 0.35f) * (r * 0.72f); rz = MathF.Sin(a + 0.35f) * (r * 0.72f); }
            d.Put("kayu_tumbang", rx, rz, a, 1, T("Kayu Tumbang", "Fallen Wood")).Prop("interact", "Use").Prop("res", "kayu");
        }
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * MathF.Tau + 0.3f;
            float rx = MathF.Cos(a) * 20, rz = MathF.Sin(a) * 20;
            if (!d.IsClear("batu", rx, rz, 1f, roadMargin: 1.5f)) { rx = MathF.Cos(a - 0.3f) * 16; rz = MathF.Sin(a - 0.3f) * 16; }
            d.Put("batu", rx, rz, a, 1, T("Batu", "Stone")).Prop("interact", "Use").Prop("res", "batu");
        }
        for (int i = 0; i < 7; i++)
        {
            float a = i / 7f * MathF.Tau + 0.8f;
            float rx = MathF.Cos(a) * 26, rz = MathF.Sin(a) * 26;
            if (!d.IsClear("pohon_mangga", rx, rz, 1f, roadMargin: 1.5f)) { rx = MathF.Cos(a - 0.45f) * 22; rz = MathF.Sin(a - 0.45f) * 22; }
            d.Put("pohon_mangga", rx, rz, a, 1, T("Pohon Buah", "Fruit Tree")).Prop("interact", "Use").Prop("res", "buah");
        }
        d.Scatter("pohon_beringin", 12, 30, 70, 71, 0.9f, 1.45f, 0);
        d.Scatter("pohon_kelapa", 16, 28, 70, 72, 0.9f, 1.35f, 0);
        d.Scatter("rumpun_bambu", 22, 22, 70, 73, 0.9f, 1.35f, 0);
        d.Scatter("semak", 26, 8, 70, 74, 0.7f, 1.3f, 0);
        d.Scatter("pakis_hutan", 44, 7, 68, 75, 0.85f, 1.45f, 0);
        d.Scatter("rumput_liar", 60, 6, 66, 76, 0.85f, 1.45f, 0);
        return d;
    }

    public void Register(GameSession s)
    {
        s.Items.Add(new ItemDef("kayu", new Line("Kayu", "Wood"), "KY"));
        s.Items.Add(new ItemDef("batu", new Line("Batu", "Stone"), "BT"));
        s.Items.Add(new ItemDef("buah", new Line("Buah", "Fruit"), "BH"));
        s.Items.Add(new ItemDef("sampah", new Line("Sampah", "Litter"), "SP"));
        s.Characters.Add(new CharacterDef
        {
            Id = "ranger_rani", Name = "Kak Rani", Title = new("Polisi Hutan", "Forest Ranger"), Personality = Personality.Penolong, Kind = AgentKind.Villager,
            Look = Look(0x4F6B3A, 0x3E4A2E, HairStyle.Hijab, OutfitStyle.Uniform, BodyShape.Average, 1, 0, 0xF5C542),
            Lines = [new("Ambil kayu yang sudah tumbang saja. Pohon hidup itu rumah orangutan dan rangkong.", "Only take fallen wood. Living trees are home to orangutans and hornbills."),
                     new("Api liar harus cepat dipadamkan. Ambil air di sungai pakai ember.", "Wildfires must be put out fast. Fetch water from the river with a bucket.")],
            Persona = "Polisi hutan yang ramah dan tegas soal menjaga alam.",
        });
        s.Quests.Define(new QuestDef
        {
            Id = Q, Title = new("Rimba Lestari", "A Lasting Forest"), RewardCoins = 110,
            Objectives =
            [
                new(new("Kumpulkan 6 kayu tumbang", "Gather 6 fallen wood"), 6),
                new(new("Bangun pondok di api unggun (6 kayu, 4 batu)", "Build a shelter at the campfire (6 wood, 4 stone)")),
                new(new("Padamkan 3 api liar", "Put out 3 wildfires"), 3),
                new(new("Bertahan sampai hari ke-3 dengan hutan tetap sehat", "Survive to day 3 with the forest healthy")),
            ],
        });
    }

    public void Start(GameSession s)
    {
        s.AmbienceProfile = SoundIds.Profiles.Kampung;
        s.Quests.Start(Q);
        _camp = s.PlacePosition("camp", Vector3.Zero);
        _river = s.PlacePosition("sungai", new Vector3(-30, 0, 10));
        _lastHour = s.Env.TimeOfDay;
        foreach (var c in s.Companions) s.World.Get<AiAgent>(c).Command = AiCommand.Fetch;
        s.ShowToast(T("E: ambil bahan · E di api unggun: masak & meramu", "E: gather · E at the campfire: cook & craft"));
    }

    public void Update(GameSession s, float dt)
    {
        if (!s.World.IsAlive(s.Player) || _done) return;
        float hour = s.Env.TimeOfDay;
        if (hour < _lastHour - 12) { _day++; s.ShowToast(T($"Hari ke-{_day}", $"Day {_day}")); if (_day >= 3 && _forest >= 0.5f && s.Quests.Stage(Q) == 3) { s.Quests.Advance(Q); _done = true; } }
        _lastHour = hour;
        bool night = hour < 5.5f || hour > 18.5f;

        if (_sleeping)
        {
            s.ScreenFade = 0.85f;
            _energy = MathF.Min(1, _energy + dt * 0.25f);
            if (!night) { _sleeping = false; s.ScreenFade = 0; s.Env.DayLengthMinutes = 6f; s.ShowToast(T("Selamat pagi! Energi pulih.", "Good morning! Energy restored.")); }
            return;
        }

        float drain = night && MathX.DistanceXZ(Pos(s, s.Player), _camp) > 8 ? 1.6f : 1f;
        _hunger = MathF.Max(0, _hunger - dt * 0.006f * drain);
        _energy = MathF.Max(0, _energy - dt * 0.004f * drain);
        if (_hunger <= 0 || _energy <= 0)
        {
            s.World.Get<Transform>(s.Player).Position = s.Terrain.Snap(_camp + new Vector3(2, 0, -2));
            _hunger = MathF.Max(_hunger, 0.5f); _energy = MathF.Max(_energy, 0.5f);
            s.ShowToast(T("Kamu lemas... Kak Rani menuntunmu kembali ke api unggun dan berbagi bekal.", "You're drained... Kak Rani guides you back to camp and shares her food."));
        }

        // wildfires: start near trees in the dry afternoon; spread damage if left burning
        _fireTimer -= dt;
        if (_fireTimer <= 0 && _fires.Count < 3 && s.Quests.Stage(Q) >= 1)
        {
            _fireTimer = s.Rng.Range(35f, 55f);
            var at = s.Rng.InsideCircle(40);
            var fp = new Vector3(at.X, 0, at.Y);
            if (MathX.DistanceXZ(fp, _camp) < 12) fp += Vector3.Normalize(fp + new Vector3(0.1f, 0, 0)) * 14;
            var e = s.SpawnPrefab("api_liar", s.Terrain.Snap(fp));
            if (e != Entity.Null) s.PlaySound(SoundIds.LoopFire, fp, 0.6f);
            if (e != Entity.Null)
            {
                s.World.Add(e, new Interactable { Kind = InteractKind.Use, Radius = 2.5f, PromptKey = "hud.use", Enabled = true });
                _fires.Add((e, 40));
                s.ShowToast(T("Ada asap! Api liar muncul. Ambil air di sungai!", "Smoke! A wildfire started. Get water from the river!"));
                s.PlaySound(SoundIds.Scare, fp, 0.5f, 0.7f);
            }
        }
        for (int i = _fires.Count - 1; i >= 0; i--)
        {
            var (e, t) = _fires[i];
            t -= dt;
            if (t <= 0) { _forest = MathF.Max(0, _forest - 0.12f); t = 20; s.ShowToast(T("Api menjalar! Kesehatan hutan turun.", "The fire spreads! Forest health drops.")); }
            _fires[i] = (e, t);
        }

        _litterTimer -= dt;
        if (_litterTimer <= 0)
        {
            _litterTimer = 30;
            var at = s.Rng.InsideCircle(30);
            s.SpawnPrefab("sampah", s.Terrain.Snap(new Vector3(at.X, 0, at.Y)), 0, "sampah");
            _forest = MathF.Max(0, _forest - 0.02f);
        }
    }

    public bool OnInteract(GameSession s, Entity actor, Entity target)
    {
        if (actor != s.Player) return false;
        int fi = _fires.FindIndex(f => f.E == target);
        if (fi >= 0)
        {
            if (!_bucketFull) { s.ShowToast(T(_hasBucket ? "Embernya kosong. Isi di sungai dulu!" : "Butuh ember berisi air. Buat ember di api unggun (2 kayu).", _hasBucket ? "The bucket is empty. Fill it at the river!" : "You need a bucket of water. Craft one at the campfire (2 wood).")); return true; }
            _bucketFull = false;
            s.World.Get<Renderable>(target).Hidden = true;
            s.World.Get<Transform>(target).Position += new Vector3(0, -60, 0);
            _fires.RemoveAt(fi);
            _firesOut++;
            _forest = MathF.Min(1, _forest + 0.03f);
            s.PlaySound(SoundIds.ManasikWudhu, Pos(s, s.Player), 0.8f);
            s.ShowToast(T($"Api padam! ({_firesOut})", $"Fire out! ({_firesOut})"));
            s.Quests.Advance(Q, 1, onlyStage: 2);
            return true;
        }
        if (s.World.TryGet<CharacterRef>(target, out var cr) && cr.Id == "ranger_rani")
        {
            s.Dialogue.Begin(target, "Kak Rani", T("Polisi Hutan", "Forest Ranger"), false);
            s.Dialogue.Say(T($"Kesehatan hutan {_forest * 100:0}%. Api padam: {_firesOut}. Terus jaga, ya!", $"Forest health {_forest * 100:0}%. Fires out: {_firesOut}. Keep it up!"));
            if (_hunger < 0.4f) { _hunger = 0.7f; s.Dialogue.Say(T("Kamu kelihatan lapar. Nih, ubi bakar.", "You look hungry. Here, a roasted sweet potato.")); }
            return true;
        }
        if (!s.World.TryGet<SceneId>(target, out var sid) || s.Scene.Find(sid.Value) is not { } obj) return false;
        if (obj.Properties.GetValueOrDefault("place") == "camp") { CampMenu(s, target); return true; }
        if (obj.Properties.GetValueOrDefault("place") == "sungai")
        {
            if (!_hasBucket) s.ShowToast(T("Airnya jernih. Kamu butuh ember untuk membawanya.", "The water is clear. You need a bucket to carry it."));
            else { _bucketFull = true; s.PlaySound(SoundIds.LoopWaterFlow, _river, 0.6f); s.ShowToast(T("Ember terisi air.", "Bucket filled.")); }
            return true;
        }
        if (obj.Properties.TryGetValue("res", out var res))
        {
            if (_harvestCooldown.TryGetValue(sid.Value, out float until) && until > s.Time) { s.ShowToast(T("Sudah diambil. Tunggu tumbuh atau jatuh lagi.", "Already gathered. Wait for more to fall or grow.")); return true; }
            _harvestCooldown[sid.Value] = s.Time + (res == "buah" ? 60 : 90);
            int n = res == "kayu" ? 2 : 1;
            s.Inventory.Add(res, n);
            _energy = MathF.Max(0, _energy - 0.02f);
            ref var pb = ref s.World.Get<CharacterBody>(s.Player);
            CharacterMotor.PlayEmote(ref pb, Emotes.Think, 0.8f);
            s.PlaySound(SoundIds.Pickup, Pos(s, target), 0.6f);
            s.ShowToast(T($"+{n} {res}", $"+{n} {(res == "kayu" ? "wood" : res == "batu" ? "stone" : "fruit")}"));
            if (res == "kayu") s.Quests.Advance(Q, n, onlyStage: 0);
            return true;
        }
        return false;
    }

    private void CampMenu(GameSession s, Entity camp)
    {
        s.Dialogue.Begin(camp, T("Api Unggun", "Campfire"), T("Masak & meramu", "Cook & craft"), false);
        s.Dialogue.Choice("craft", T($"Kayu {s.Inventory.Count("kayu")} · Batu {s.Inventory.Count("batu")} · Buah {s.Inventory.Count("buah")}", $"Wood {s.Inventory.Count("kayu")} · Stone {s.Inventory.Count("batu")} · Fruit {s.Inventory.Count("buah")}"),
        [
            T("Makan buah bakar (1 buah)", "Eat roasted fruit (1 fruit)"),
            T("Buat ember (2 kayu)", "Craft a bucket (2 wood)"),
            T("Bangun pondok (6 kayu, 4 batu)", "Build a shelter (6 wood, 4 stone)"),
            T("Tidur sampai pagi (butuh pondok, malam hari)", "Sleep until morning (needs shelter, at night)"),
        ], DialogueOwner.Mode);
    }

    public void OnChoice(GameSession s, string choiceId, int index)
    {
        if (choiceId != "craft") return;
        switch (index)
        {
            case 0:
                if (s.Inventory.Take("buah")) { _hunger = MathF.Min(1, _hunger + 0.35f); s.ShowToast(T("Nyam! Lapar berkurang.", "Yum! Less hungry.")); }
                else s.ShowToast(T("Tidak ada buah. Petik di pohon buah.", "No fruit. Pick some from a fruit tree."));
                break;
            case 1:
                if (_hasBucket) s.ShowToast(T("Kamu sudah punya ember.", "You already have a bucket."));
                else if (s.Inventory.Take("kayu", 2)) { _hasBucket = true; s.ShowToast(T("Ember kayu jadi!", "Wooden bucket crafted!")); }
                else s.ShowToast(T("Kayunya kurang.", "Not enough wood."));
                break;
            case 2:
                if (_hasShelter) s.ShowToast(T("Pondok sudah berdiri.", "The shelter is already up."));
                else if (s.Inventory.Has("kayu", 6) && s.Inventory.Has("batu", 4))
                {
                    s.Inventory.Take("kayu", 6); s.Inventory.Take("batu", 4);
                    _hasShelter = true;
                    s.SpawnPrefab("pondok_rimba", s.Terrain.Snap(_camp + new Vector3(-7, 0, 4)), MathF.PI * 0.72f);
                    s.Quests.Advance(Q, 1, onlyStage: 1);
                    s.PlaySound(SoundIds.QuestComplete, null, 0.6f);
                }
                else s.ShowToast(T("Butuh 6 kayu dan 4 batu.", "Needs 6 wood and 4 stone."));
                break;
            case 3:
                float h = s.Env.TimeOfDay;
                if (!_hasShelter) s.ShowToast(T("Bangun pondok dulu supaya aman tidur.", "Build a shelter first to sleep safely."));
                else if (h is > 5.5f and < 18.5f) s.ShowToast(T("Masih siang, belum waktunya tidur.", "It's still daytime."));
                else { _sleeping = true; s.Env.DayLengthMinutes = 0.6f; s.ShowToast(T("Zzz... tidur di pondok.", "Zzz... sleeping in the shelter.")); }
                break;
        }
    }

    public void OnCollected(GameSession s, Entity collector, Entity item, string itemId)
    {
        if (itemId != "sampah") return;
        _forest = MathF.Min(1, _forest + 0.03f);
        s.ShowToast(T($"{Who(s, collector)} memungut sampah. Hutan berterima kasih!", $"{Who(s, collector)} picked up litter. The forest thanks you!"));
    }

    public void GetMeters(GameSession s, List<HudMeter> meters)
    {
        meters.Add(new HudMeter(T("Kenyang", "Fullness"), _hunger, _hunger < 0.25f ? MeterTone.Danger : _hunger < 0.5f ? MeterTone.Warning : MeterTone.Good));
        meters.Add(new HudMeter(T("Energi", "Energy"), _energy, _energy < 0.25f ? MeterTone.Danger : MeterTone.Neutral));
        meters.Add(new HudMeter(T("Kesehatan hutan", "Forest health"), _forest, _forest < 0.5f ? MeterTone.Danger : MeterTone.Good));
    }

    public string? Status(GameSession s) => _done ? T("Hutan lestari! Kamu Penjaga Rimba sejati.", "The forest thrives! You're a true Forest Keeper.")
        : T($"Hari {_day}/3 · ember {(_bucketFull ? "berisi" : _hasBucket ? "kosong" : "-")} · api aktif {_fires.Count}", $"Day {_day}/3 · bucket {(_bucketFull ? "full" : _hasBucket ? "empty" : "-")} · active fires {_fires.Count}");

    public Vector3? NearestThreat(GameSession s, Vector3 from, float range) => null;

    public HudMap? Map(GameSession s)
    {
        var m = new HudMap { ViewRadius = 70 };
        m.Markers.Add(new HudMapMarker(_camp, T("Api Unggun", "Campfire"), MeterTone.Good));
        m.Markers.Add(new HudMapMarker(_river, T("Sungai", "River"), MeterTone.Neutral));
        foreach (var (e, _) in _fires) m.Markers.Add(new HudMapMarker(Pos(s, e), T("Api liar", "Wildfire"), MeterTone.Danger));
        return m;
    }

    public void Save(Dictionary<string, string> st)
    {
        st["hunger"] = F(_hunger); st["energy"] = F(_energy); st["forest"] = F(_forest); st["day"] = _day.ToString(); st["fires"] = _firesOut.ToString();
        st["shelter"] = _hasShelter ? "1" : "0"; st["bucket"] = _hasBucket ? "1" : "0";
    }

    public void Load(Dictionary<string, string> st)
    {
        _hunger = PF(st, "hunger", 1); _energy = PF(st, "energy", 1); _forest = PF(st, "forest", 1); _day = PI(st, "day", 1); _firesOut = PI(st, "fires");
        _hasShelter = st.GetValueOrDefault("shelter") == "1"; _hasBucket = st.GetValueOrDefault("bucket") == "1";
    }
}
