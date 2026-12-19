using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using static Akamsi.Games.GameKit;

namespace Akamsi.Games.LegendaNusantara;

/// <summary>
/// Legenda Nusantara: an action RPG slice. The forest's guardian keris has shattered and restless spirits roam.
/// Calm the lelembut with the keris (they settle, not die), recover the three shards from the forest, the bamboo
/// grove and the shore, then calm Buto Ijo at the old candi and return the pusaka to Empu Sora.
/// </summary>
public sealed class LegendaNusantaraMode : IGameMode
{
    public const string Id = "legenda-nusantara";
    private const string Q = "pusaka-rimba";
    private static readonly (string Item, Vector3 At, string Id, string En)[] Shards =
    [
        ("pecahan_hulu", new(-38, 0, 30), "Pecahan Hulu", "Hilt Shard"),
        ("pecahan_bilah", new(40, 0, 34), "Pecahan Bilah", "Blade Shard"),
        ("pecahan_warangka", new(30, 0, -40), "Pecahan Warangka", "Sheath Shard"),
    ];
    private static readonly Vector3 Candi = new(0, 0, 20);

    public GameInfo Info { get; } = new(Id, "LN",
        new Line("Legenda Nusantara", "Legends of the Archipelago"),
        new Line("Hutan Larangan · Candi · Pantai Selatan", "Forbidden Forest · Temple · South Coast"),
        new Line("Pulihkan keris pusaka, tenangkan para lelembut, dan hadapi Buto Ijo di candi tua.", "Restore the heirloom keris, calm the restless spirits and face Buto Ijo at the old temple."),
        new Line("Aksi RPG", "Action RPG"), 1, 6, true);

    private readonly Brawl _brawl = new();
    private Foe? _buto;
    private int _shards;
    private bool _bossSpawned, _done;

    // read-only state for tests and tooling
    public Brawl Fight => _brawl;
    public int ShardsFound => _shards;
    public Foe? Boss => _buto;
    public bool Done => _done;

    public SceneDocument CreateScene()
    {
        var d = new SceneDocument
        {
            Name = "Legenda Nusantara", Author = "Syubadubin Studios", Genre = "Action RPG",
            Description = "Hutan larangan, candi tua, dan pantai selatan.",
            Environment = { TimeOfDay = 16.8f, TimeFlows = false, Sky = SkyPreset.Sore, FogDensity = 0.011f },
            Terrain = { Size = 150, Seed = 808, HillHeight = 8.5f, FlatRadius = 34, Theme = "nusantara", WaterLevel = -0.35f },
        };
        d.Terrain.Areas.Add(new TerrainArea { Kind = "stone_plaza", Ring = RectRing(Candi.X, Candi.Z - 2f, 11f, 10f), FlattenTo = 0.05f });
        d.Terrain.Areas.Add(new TerrainArea { Kind = "dirt", Ring = RectRing(3f, -38f, 9f, 7f), FlattenTo = 0.05f });
        d.Road(0, -48, 0, 10, 3.4f, "dirt");
        d.Road(0, 28, 0, 50, 3f, "dirt");
        d.Road(-40, 36, 40, 36, 2.6f, "dirt");
        d.Put("spawn_player", 0, -44);
        d.Put("rumah_joglo", 7, -38, -MathF.PI / 2, 1, "Pondok Empu Sora").Prop("place", "empu");
        d.Put("lentera_candi", 3.2f, -41.5f); d.Put("lentera_candi", -3.2f, -41.5f);
        d.Put("lentera_candi", -3.2f, -18f); d.Put("lentera_candi", 3.2f, -18f);
        d.Put("lentera_candi", -3.5f, 4f); d.Put("lentera_candi", 3.5f, 4f);
        d.Put("bunga_kampung", 2.8f, -35f); d.Put("bunga_kampung", 11.5f, -35f);
        d.Put("dermaga_kayu", 22, -55, MathF.PI, 1f, "Dermaga Pantai Selatan");
        d.Put("npc", 3.5f, -36, MathF.PI, 1, "Empu Sora").Prop("character", "empu_sora");
        // the old candi: ancient Javanese split temple gate on a volcanic stone plaza & boulder ring
        d.Put("candi_tua", Candi.X, Candi.Z, MathF.PI, 1f, "Candi Tua").Prop("place", "candi");
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * MathF.Tau;
            d.Put("batu", Candi.X + MathF.Cos(a) * 12.5f, Candi.Z + MathF.Sin(a) * 12.5f, a, 1.4f);
        }
        d.Put("lentera_candi", Candi.X - 5.2f, Candi.Z - 7.2f); d.Put("lentera_candi", Candi.X + 5.2f, Candi.Z - 7.2f);
        foreach (var (item, at, nid, _) in Shards)
        {
            d.Put("pecahan_pusaka", at.X, at.Z, 0.4f, 1f, nid).Prop("item", item);
            d.Put("lentera_candi", at.X + 2.2f, at.Z + 1.6f);
        }
        d.Put("pohon_beringin", -38, 41.5f, 0, 1.4f, "Beringin Larangan");
        d.Scatter("pohon_beringin", 10, 24, 70, 81, 0.9f, 1.35f);
        d.Scatter("rumpun_bambu", 22, 20, 70, 82);
        d.Scatter("pohon_mati", 10, 30, 70, 83);
        d.Scatter("semak", 24, 12, 70, 84, 0.7f, 1.3f, 2);
        d.Scatter("pakis_hutan", 38, 10, 68, 87, 0.85f, 1.4f, 2);
        d.Scatter("rumput_liar", 56, 8, 66, 88, 0.85f, 1.45f, 0);
        d.Scatter("batu", 18, 14, 70, 85, 0.6f, 1.4f, 2);
        d.Scatter("pohon_kelapa", 12, 42, 70, 86);
        d.StoryNotes.Add("Legenda Nusantara: makhluk mitologi di sini ditenangkan, bukan dibunuh.");
        return d;
    }

    public void Register(GameSession s)
    {
        foreach (var (item, _, nid, en) in Shards) s.Items.Add(new ItemDef(item, new Line(nid, en), "PK"));
        s.Items.Add(new ItemDef("keris_pusaka", new Line("Keris Pusaka", "Heirloom Keris"), "KR"));
        s.Characters.Add(new CharacterDef
        {
            Id = "empu_sora", Name = "Empu Sora", Title = new("Pandai Keris", "Keris Smith"), Personality = Personality.Santai, Kind = AgentKind.Villager,
            Look = Look(0x3B2F28, 0x2A2420, HairStyle.Blangkon, OutfitStyle.Batik, BodyShape.Elder, 2, 4, 0xC99A1E, 10),
            Lines = [new("Keris penjaga hutan pecah jadi tiga. Tanpanya, para lelembut gelisah.", "The forest's guardian keris broke in three. Without it, the spirits grow restless."),
                     new("Pukul dengan klik kiri. Lelembut tidak perlu dibenci, cukup ditenangkan.", "Strike with left click. The spirits needn't be hated, only calmed.")],
            Persona = "Empu tua yang bijak, membuat keris dan menghormati makhluk hutan.",
        });
        s.Quests.Define(new QuestDef
        {
            Id = Q, Title = new("Pusaka Rimba", "Heirloom of the Forest"), RewardCoins = 120,
            Description = new("Pulihkan keris penjaga hutan.", "Restore the forest's guardian keris."),
            Objectives =
            [
                new(new("Temui Empu Sora di pondoknya", "Meet Empu Sora at his hut")),
                new(new("Temukan 3 pecahan pusaka", "Find the 3 heirloom shards"), 3),
                new(new("Tenangkan Buto Ijo di candi tua", "Calm Buto Ijo at the old temple")),
                new(new("Kembalikan pusaka ke Empu Sora", "Return the heirloom to Empu Sora")),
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
            pa.Accessory = 10; // Nusantara Keris Pusaka at waist
        }
        var spirit = new Appearance { Skin = new Vector3(0.55f, 0.75f, 0.62f), Shirt = new Vector3(0.82f, 0.95f, 0.86f), Pants = new Vector3(0.82f, 0.95f, 0.86f), Outfit = OutfitStyle.Spirit, IsGhost = true };
        foreach (var (_, at, _, _) in Shards)
            for (int i = 0; i < 3; i++)
            {
                var off = new Vector3(MathF.Cos(i * 2.1f) * 5, 0, MathF.Sin(i * 2.1f) * 5);
                var f = _brawl.Spawn(s, at + off, spirit, "Lelembut", 2.5f, 2.2f);
                s.World.Get<Renderable>(f.E).Bob = 0.15f;
            }
        _brawl.FoeDefeated += f =>
        {
            s.PlaySound(SoundIds.GhostStun, Pos(s, f.E), 0.7f);
            if (f == _buto) Calmed(s);
        };
        _brawl.PlayerFainted += () => s.ShowToast(T("Kamu kelelahan... Empu Sora membawamu kembali ke pondok.", "You're exhausted... Empu Sora carries you back to the hut."));
        s.ShowToast(T("Klik kiri: ayunkan keris · Kumpulkan pecahan pusaka", "Left click: swing the keris · Gather the heirloom shards"));
    }

    public void Update(GameSession s, float dt)
    {
        if (!s.World.IsAlive(s.Player)) return;
        bool wasFainting = _brawl.FaintTimer > 0;
        _brawl.Update(s, dt, 2.4f, _shards >= 3 ? 1.4f : 1f, SoundIds.GhostStun);
        if (wasFainting && _brawl.FaintTimer <= 1f && _brawl.FaintTimer > 0)
            s.World.Get<Transform>(s.Player).Position = s.Terrain.Snap(s.PlacePosition("empu", new Vector3(7, 0, -38)) + new Vector3(-4, 0, 3));

        if (!_bossSpawned && s.Quests.Stage(Q) == 2 && MathX.DistanceXZ(Pos(s, s.Player), Candi) < 26)
        {
            _bossSpawned = true;
            _buto = _brawl.Spawn(s, Candi + new Vector3(0, 0, -4.4f), Look(0x5B3A1F, 0x3E2A14, HairStyle.Spiky, OutfitStyle.ButoIjo, BodyShape.Stout, 0, 0, 0xC99A1E) with { Skin = new Vector3(0.24f, 0.56f, 0.28f) },
                "Buto Ijo", 14, 2.0f, boss: true);
            _buto.Aggro = 30;
            s.Bubbles.Show(_buto.E, T("HAAA! Siapa berani masuk candiku?!", "HAAA! Who dares enter my temple?!"), s.Time, 3.5f, "Buto Ijo");
            s.ShakeRequest = 0.6f;
        }
    }

    private void Calmed(GameSession s)
    {
        if (_buto is null) return;
        s.Bubbles.Show(_buto.E, T("Baiklah, baiklah... aku cuma lapar dan kesepian. Aku akan menjaga candi ini dengan baik.", "Alright, alright... I was just hungry and lonely. I'll guard this temple properly."), s.Time, 4f, "Buto Ijo");
        s.Quests.Advance(Q, 1, onlyStage: 2);
    }

    public bool OnInteract(GameSession s, Entity actor, Entity target)
    {
        if (actor != s.Player || !s.World.TryGet<CharacterRef>(target, out var c) || c.Id != "empu_sora") return false;
        s.Dialogue.Begin(target, "Empu Sora", T("Pandai Keris", "Keris Smith"), false);
        switch (s.Quests.Stage(Q))
        {
            case 0:
                s.Dialogue.Say(T("Kau datang tepat waktu. Keris penjaga hutan pecah: hulu di beringin larangan, bilah di rumpun bambu timur, warangka di dekat pantai.", "You came just in time. The guardian keris broke: the hilt by the forbidden banyan, the blade in the eastern bamboo, the sheath near the shore."));
                s.Dialogue.Say(T("Lelembut menjaga tiap pecahan. Tenangkan mereka dengan keris latihan ini. Ingat, kita tidak menyakiti, kita menenangkan.", "Spirits guard each shard. Calm them with this training keris. Remember, we don't harm, we calm."));
                s.Quests.Advance(Q);
                break;
            case 3:
                s.Dialogue.Say(T("Tiga pecahan menyatu lagi. Dengar? Hutan bernapas lega.", "The three shards are one again. Hear that? The forest breathes easy."));
                s.Dialogue.Say(T("Keris ini sekarang milikmu, Penjaga Rimba muda. Rawat hutan, hormati penghuninya.", "This keris is yours now, young Forest Keeper. Care for the forest, respect those who live in it."));
                foreach (var (item, _, _, _) in Shards) s.Inventory.Take(item);
                s.Inventory.Add("keris_pusaka");
                s.Quests.Advance(Q);
                _done = true;
                s.PlaySound(SoundIds.QuestComplete, null, 0.9f);
                break;
            default:
                s.Dialogue.Say(_shards < 3
                    ? T($"Pecahan yang sudah ketemu: {_shards} dari 3. Ikuti obor di dekat tiap pecahan.", $"Shards found: {_shards} of 3. Follow the torches near each shard.")
                    : T("Pusaka sudah lengkap, tapi Buto Ijo mengamuk di candi tua. Tenangkan dia dulu!", "The heirloom is whole, but Buto Ijo rages at the old temple. Calm him first!"));
                break;
        }
        return true;
    }

    public void OnCollected(GameSession s, Entity collector, Entity item, string itemId)
    {
        if (!Shards.Any(x => x.Item == itemId)) return;
        if (collector != s.Player && !s.Companions.Contains(collector)) s.Inventory.Add(itemId);
        _shards++;
        s.ShowToast(T($"{Who(s, collector)} menemukan pecahan pusaka ({_shards}/3)", $"{Who(s, collector)} found a heirloom shard ({_shards}/3)"));
        s.Quests.Advance(Q, 1, onlyStage: 1);
        if (_shards >= 3) s.ShowToast(T("Keris bersinar! Pergi ke candi tua di tengah hutan.", "The keris glows! Head to the old temple in the heart of the forest."));
    }

    public void GetMeters(GameSession s, List<HudMeter> meters)
    {
        meters.Add(new HudMeter(T("Semangat", "Spirit"), _brawl.PlayerSpirit, _brawl.PlayerSpirit < 0.3f ? MeterTone.Danger : MeterTone.Good));
        meters.Add(new HudMeter(T("Pusaka", "Heirloom"), _shards / 3f, MeterTone.Neutral, $"{_shards}/3"));
        if (_buto is { Down: false, Gone: false } b) meters.Add(new HudMeter("Buto Ijo", b.Spirit / b.MaxSpirit, MeterTone.Warning));
    }

    public string? Status(GameSession s) => _done ? T("Hutan kembali tenang. Kamu Penjaga Rimba sekarang!", "The forest is calm again. You're a Forest Keeper now!")
        : _brawl.Combo >= 2 ? T($"Kombo x{_brawl.Combo}!", $"Combo x{_brawl.Combo}!") : null;

    public Vector3? NearestThreat(GameSession s, Vector3 from, float range) => _brawl.Nearest(s, from, range) is { } f ? Pos(s, f.E) : null;

    public bool TryCustomGoal(GameSession s, Entity agent, ref AiAgent ai, in Transform t, out Vector3 target)
    {
        target = default;
        if (ai.Kind is not (AgentKind.Companion or AgentKind.AiPlayer)) return false;
        if (_brawl.Nearest(s, t.Position, 16) is { } f) { target = Pos(s, f.E); return true; }
        return false;
    }

    public HudMap? Map(GameSession s)
    {
        var m = new HudMap { ViewRadius = 90 };
        foreach (var (item, at, nid, en) in Shards) if (!s.Inventory.Has(item) && !_done) m.Markers.Add(new HudMapMarker(at, T(nid, en), MeterTone.Warning));
        m.Markers.Add(new HudMapMarker(Candi, T("Candi Tua", "Old Temple"), _shards >= 3 ? MeterTone.Danger : MeterTone.Neutral));
        m.Markers.Add(new HudMapMarker(s.PlacePosition("empu", new(7, 0, -38)), "Empu Sora", MeterTone.Good));
        return m;
    }

    public void Save(Dictionary<string, string> st) { st["shards"] = _shards.ToString(); st["done"] = _done ? "1" : "0"; }
    public void Load(Dictionary<string, string> st) { _shards = PI(st, "shards"); _done = st.GetValueOrDefault("done") == "1"; }
}
