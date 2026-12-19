using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;

namespace Akamsi.Games.KampungChaos;

/// <summary>
/// Kampung Chaos: open-world comedy in a lively kampung. Kerja bakti (community clean-up) against AI rivals,
/// delivering bakso before it gets cold, hunting the "ghost" parking attendant, and scoring a goal at the field.
/// Day/night cycle with villager schedules; NPC humor is situational, never aimed at real people or groups.
/// </summary>
public sealed class KampungChaosMode : IGameMode
{
    public const string Id = "kampung-chaos";
    private const string QBakti = "kerja-bakti", QBakso = "antar-bakso", QParkir = "parkir-gaib", QGol = "gol-lapangan";

    public GameInfo Info { get; } = new(Id, "KC",
        new Line("Kampung Chaos", "Kampung Chaos"),
        new Line("Gapura · Warung · Pos Ronda · Lapangan · Sawah", "Gate · Food Stall · Watch Hut · Field · Rice Paddies"),
        new Line("Kerja bakti, antar bakso, dan cari tukang parkir yang selalu muncul tiba-tiba.", "Community clean-up, bakso delivery, and the parking attendant who always appears out of nowhere."),
        new Line("Komedi Dunia Terbuka", "Open-World Comedy"), 1, 16, true);

    private readonly Dictionary<Entity, int> _trashScore = new();
    private float _baksoTimer;
    private bool _baksoCarried;
    private Entity _parkir = Entity.Null;
    private float _parkirTimer;
    private int _parkirFound;
    private float _chaosTimer = 25f;
    private string? _event;
    private float _eventTimer;
    private Vector3 _goalPos;
    private Entity _ball = Entity.Null;
    private bool _goalScored;
    private int _trashTotal;

    // ---------------------------------------------------------------- scene
    public SceneDocument CreateScene()
    {
        var d = new SceneDocument
        {
            Name = "Kampung Chaos", Author = "Syubadubin Studios", Genre = "OpenWorldComedy",
            Description = "Kampung ramai dengan warung, pos ronda, lapangan, dan sawah.",
            Environment = { TimeOfDay = 8.5f, DayLengthMinutes = 18, Sky = SkyPreset.Pagi, FogDensity = 0.006f },
            Terrain = { Size = 160, Seed = 2026, HillHeight = 5f, FlatRadius = 50, Theme = "kampung", WaterLevel = -0.8f },
        };
        d.Road(-72, 0, 72, 0, 5.5f);
        d.Road(0, -60, 0, 50, 4f);
        d.Road(18, 0, 30, 28, 3f, "dirt");
        d.Road(-20, 0, -34, -26, 3f, "dirt");
        d.Road(-46, 18, -60, 44, 6f, "water");
        d.Road(30, -18, 46, -18, 14f, "field");

        d.Put("spawn_player", 2.5f, -40, 0);
        d.Put("gapura", 0, -46, 0, 1.1f, "Gapura Kampung");
        d.Put("spanduk", 4.5f, -44, -0.2f, 1, "Spanduk Lomba 17-an");

        // Main street: houses on both sides
        float[] xs = [-58, -46, -34, 34, 46, 58];
        foreach (var x in xs)
        {
            d.Put("rumah_kampung", x, 11, MathF.PI, 1, "Rumah Warga");
            d.Put("rumah_kampung", x, -11, 0, 1, "Rumah Warga");
            d.Put("pagar_bambu", x - 3.4f, 7.2f, 0);
            d.Put("lampu_jalan", x + 5.5f, 4f, 0);
        }
        d.Put("rumah_joglo", -12, 18, MathF.PI, 1, "Rumah Pak RT").Prop("place", "rumah_rt");
        d.Put("warung", 9, 7.5f, MathF.PI, 1, "Warung Bu Inah").Prop("place", "warung");
        d.Put("meja_kursi", 13, 6.5f, MathF.PI / 2);
        d.Put("minimarket", -12, -12, 0, 1, "Minimarket SerbaAda").Prop("place", "minimarket");
        d.Put("motor_bebek", -6.5f, -6.8f, 1.2f);
        d.Put("motor_bebek", -8.2f, -6.5f, 1.4f);
        d.Put("pos_ronda", 6.5f, -18, -MathF.PI / 2, 1, "Pos Ronda").Prop("place", "pos_ronda");
        d.Put("gerobak_bakso", 4.5f, 3.6f, MathF.PI / 2, 1, "Gerobak Bakso").Prop("place", "gerobak");
        d.Put("angkot", -24, -3.4f, MathF.PI / 2, 1, "Angkot Trayek KC");
        d.Put("lampu_jalan", 3.5f, -3.8f);
        d.Put("lampu_jalan", -3.5f, 4f);
        d.Put("petunjuk", 3.2f, -30, 0.4f, 1, "Papan Petunjuk").Talk("← Lapangan · Sawah →|Pos Ronda lurus terus, jangan belok ke hati mantan.");

        // Field (lapangan) with goals and ball
        d.Put("gawang", 30, -28, 0, 1, "Gawang Utara").Prop("place", "gawang");
        d.Put("gawang", 30, -8, MathF.PI, 1, "Gawang Selatan");
        d.Put("bola", 30, -18, 0, 1, "Bola Plastik").Prop("place", "lapangan");
        d.Put("tiang_pinang", 42, -24, 0, 1, "Panjat Pinang");

        // Paddies, pond, nature
        d.Put("sawah", -36, 34, 0, 1.4f);
        d.Put("sawah", -22, 36, 0, 1.4f).Prop("place", "sawah");
        d.Put("sawah", -36, 48, 0, 1.4f);
        d.Put("kolam", 22, 30, 0, 1.3f, "Kolam Ikan");
        d.Put("pohon_beringin", -4, 30, 0.4f, 1.1f, "Beringin Tua").Prop("place", "beringin");
        d.Scatter("pohon_kelapa", 18, 20, 66, 11);
        d.Scatter("pohon_mangga", 12, 16, 60, 12);
        d.Scatter("rumpun_bambu", 8, 40, 70, 13);
        d.Scatter("semak", 30, 12, 70, 14, 0.7f, 1.3f, 3);
        d.Scatter("batu", 10, 30, 72, 15);

        // Trash for the clean-up (collectibles)
        var rng = new FastRandom(404);
        for (int i = 0; i < 14; i++)
        {
            float x = rng.Range(-40f, 40f), z = rng.Range(-30f, 30f);
            if (MathF.Abs(z) < 3.5f) z += 5 * MathF.Sign(z + 0.01f);
            d.Put("sampah", x, z, rng.Range(0f, 6f), 1, "Sampah").Prop("item", "sampah");
        }

        // Characters
        d.Put("npc", -9, 13, MathF.PI, 1, "Pak RT").Prop("character", "pak_rt");
        d.Put("npc", -14, 13.5f, MathF.PI, 1, "Bu RT").Prop("character", "bu_rt");
        d.Put("npc", 5.5f, 5, -MathF.PI / 2, 1, "Bang Bakso").Prop("character", "abang_bakso");
        d.Put("npc", 11, 9.5f, MathF.PI, 1, "Mak Ijah").Prop("character", "emak_gosip");
        d.Put("npc", -12, -6.2f, 0, 1, "Mbak Minimarket").Prop("character", "mbak_minimarket");
        d.Put("npc", 14, -4, 0.5f, 1, "Mbok Jamu").Prop("character", "penjual_jamu");
        d.Put("npc", 7.5f, -15.5f, 0, 1, "Pak Hansip").Prop("character", "pak_hansip");
        d.Put("npc", -30, 20, 0, 1).Prop("character", "warga_tani");
        d.Put("npc", 26, -16, 0, 1).Prop("character", "bocah_bola");
        d.Put("npc", 34, -20, 0, 1).Prop("character", "bocah_bola2");

        d.StoryNotes.Add("Kampung Chaos: Pak RT mengadakan kerja bakti sebelum lomba 17-an. Bot AI ikut berlomba memungut sampah.");
        d.Scripts.Add(new SceneScript
        {
            Name = "PapanSkor.cs",
            Source = """
                using Akamsi.Scripting;

                // Contoh skrip kreator: papan pengumuman yang menyapa pemain dan menghitung jam.
                public class PapanSkor : GameBehaviour
                {
                    private int _visits;

                    public override void OnInteract(IPlayer player)
                    {
                        _visits++;
                        Dialogue.Say("Pengumuman RT: Kerja bakti Minggu pagi. Yang absen traktir gorengan!");
                        Dialogue.Say("Kamu sudah baca pengumuman ini " + _visits + " kali. Rajin amat.");
                    }

                    public override void OnTimeChanged(int hour)
                    {
                        if (hour == 18) Self.Say("Maghrib, anak-anak pulang!", 4f);
                    }
                }
                """,
        });
        d.Put("spanduk", -4.5f, -21, 0.3f, 0.9f, "Papan Pengumuman RT").Script = "PapanSkor";
        return d;
    }

    // ---------------------------------------------------------------- content
    public void Register(GameSession s)
    {
        s.Items.Add(new ItemDef("sampah", new Line("Sampah", "Trash"), "SP"));
        s.Items.Add(new ItemDef("bakso", new Line("Bakso Panas", "Hot Bakso"), "BK"));
        s.Items.Add(new ItemDef("jamu", new Line("Jamu Kunyit", "Turmeric Jamu"), "JM"));

        s.AddSchedule(new Schedule("rt",
            new ScheduleBlock(5, Activity.Exercise, "lapangan"), new ScheduleBlock(7, Activity.Work, "rumah_rt"), new ScheduleBlock(10, Activity.Patrol, "warung"),
            new ScheduleBlock(13, Activity.Chat, "pos_ronda"), new ScheduleBlock(17, Activity.Wander, "beringin"), new ScheduleBlock(20, Activity.Sleep, "rumah_rt")));
        s.AddSchedule(new Schedule("ibu",
            new ScheduleBlock(6, Activity.Shop, "minimarket"), new ScheduleBlock(9, Activity.Chat, "warung"), new ScheduleBlock(12, Activity.Work, "rumah_rt"),
            new ScheduleBlock(16, Activity.Chat, "warung"), new ScheduleBlock(20, Activity.Sleep, "rumah_rt")));
        s.AddSchedule(new Schedule("pedagang",
            new ScheduleBlock(6, Activity.Work, "gerobak"), new ScheduleBlock(21, Activity.Sleep, "pos_ronda")));
        s.AddSchedule(new Schedule("hansip",
            new ScheduleBlock(6, Activity.Sleep, "pos_ronda"), new ScheduleBlock(14, Activity.Patrol, "gapura"), new ScheduleBlock(19, Activity.Patrol, "pos_ronda")));
        s.AddSchedule(new Schedule("tani",
            new ScheduleBlock(5, Activity.Work, "sawah"), new ScheduleBlock(11, Activity.Chat, "warung"), new ScheduleBlock(13, Activity.Work, "sawah"), new ScheduleBlock(18, Activity.Sleep, "rumah_rt")));
        s.AddSchedule(new Schedule("bocah",
            new ScheduleBlock(6, Activity.Exercise, "lapangan"), new ScheduleBlock(12, Activity.Wander, "kolam"), new ScheduleBlock(15, Activity.Exercise, "lapangan"), new ScheduleBlock(18, Activity.Sleep, "rumah_rt")));

        var c = s.Characters;
        c.Add(new CharacterDef
        {
            Id = "pak_rt", Name = "Pak RT Darto", Title = new("Ketua RT 05", "Neighborhood Head"), Schedule = "rt", Personality = Personality.Penolong,
            Look = new Appearance { Skin = Looks.Skins[2], Hair = Looks.Hairs[3], Shirt = Looks.Hex(0x7A3B1E), Pants = Looks.Hex(0x2B3445), Accent = Looks.Hex(0xF5C542), HairStyle = HairStyle.Peci, Outfit = OutfitStyle.Batik, Body = BodyShape.Stout, Accessory = 4 },
            Lines = [new("Sampah itu bukan musuh, tapi kalau berserakan ya musuh juga.", "Trash isn't the enemy, but scattered trash kind of is."),
                     new("Rapat RT jam tujuh. Yang telat, cuci piring konsumsi.", "RT meeting at seven. Latecomers wash the snack plates.")],
            Persona = "Ketua RT yang bijak tapi suka bercanda bapak-bapak, sangat peduli kebersihan kampung.",
        });
        c.Add(new CharacterDef
        {
            Id = "bu_rt", Name = "Bu RT Sumi", Title = new("Penggerak PKK", "Community Organizer"), Schedule = "ibu", Personality = Personality.TukangGosip,
            Look = new Appearance { Skin = Looks.Skins[1], Hair = Looks.Hairs[1], Shirt = Looks.Hex(0xB0475E), Pants = Looks.Hex(0x6E5A3C), Accent = Looks.Hex(0x2F7D5C), HairStyle = HairStyle.Hijab, Outfit = OutfitStyle.Kebaya, Body = BodyShape.Average },
            Lines = [new("Arisan bulan ini di rumah saya. Bawa kue, jangan bawa masalah.", "This month's arisan is at my place. Bring cake, not drama."),
                     new("Pak RT itu kalau rapat, sambutannya lebih lama dari acaranya.", "When Pak RT gives a speech, it's longer than the event.")],
            Persona = "Ibu RT yang ramah, cerewet, tahu semua kabar kampung tapi tidak jahat.",
        });
        c.Add(new CharacterDef
        {
            Id = "abang_bakso", Name = "Bang Jali", Title = new("Penjual Bakso", "Bakso Seller"), Schedule = "pedagang", Kind = AgentKind.Merchant, Faction = Faction.Merchant, Personality = Personality.Santai,
            Look = new Appearance { Skin = Looks.Skins[3], Hair = Looks.Hairs[0], Shirt = Looks.Hex(0xEFE8D6), Pants = Looks.Hex(0x2B3445), Accent = Looks.Hex(0xD8473A), HairStyle = HairStyle.Short, Outfit = OutfitStyle.Apron, Body = BodyShape.Average, Accessory = 5 },
            Lines = [new("Bakso urat, bakso telur, bakso kenangan... yang terakhir sudah habis.", "Tendon bakso, egg bakso, bakso of memories... the last one's sold out."),
                     new("Ting ting ting! Itu bukan bel sekolah, itu panggilan rezeki.", "Ting ting ting! That's not the school bell, that's the sound of fortune.")],
            Persona = "Penjual bakso keliling yang santai dan suka pantun receh.",
        });
        c.Add(new CharacterDef
        {
            Id = "emak_gosip", Name = "Mak Ijah", Title = new("Pakar Kabar Terkini", "Breaking News Expert"), Schedule = "ibu", Personality = Personality.TukangGosip,
            Look = new Appearance { Skin = Looks.Skins[2], Hair = Looks.Hairs[3], Shirt = Looks.Hex(0x8A4FB0), Pants = Looks.Hex(0x4A3B2E), Accent = Looks.Hex(0xE0803A), HairStyle = HairStyle.Bun, Outfit = OutfitStyle.Sarong, Body = BodyShape.Elder },
            Lines = [new("Kamu tahu nggak? Kucing Pak RT ternyata... ya kucing biasa sih.", "Did you know? Pak RT's cat is actually... just a normal cat."),
                     new("Daster ini sudah tiga generasi, kainnya lebih kuat dari janji politikus fiktif.", "This house dress has lasted three generations.")],
            Persona = "Emak-emak lucu yang suka berbagi kabar, tetapi kabarnya selalu antiklimaks.",
        });
        c.Add(new CharacterDef
        {
            Id = "mbak_minimarket", Name = "Mbak Rani", Title = new("Kasir SerbaAda", "SerbaAda Cashier"), Kind = AgentKind.Merchant, Faction = Faction.Merchant, Personality = Personality.Penolong,
            Look = new Appearance { Skin = Looks.Skins[0], Hair = Looks.Hairs[1], Shirt = Looks.Hex(0xD8473A), Pants = Looks.Hex(0x1F2A3A), Accent = Looks.Hex(0xF5C542), HairStyle = HairStyle.Bun, Outfit = OutfitStyle.Uniform, Body = BodyShape.Slim },
            Lines = [new("Selamat datang di SerbaAda! Mau sekalian isi pulsa? Donasi? Curhat?", "Welcome to SerbaAda! Top up? Donate? Need someone to vent to?"),
                     new("Kembaliannya permen ya, Kak. Sudah tradisi.", "Your change is a candy. It's tradition.")],
            Persona = "Kasir minimarket fiktif SerbaAda yang ramah dan selalu menawarkan hal tambahan.",
        });
        c.Add(new CharacterDef
        {
            Id = "penjual_jamu", Name = "Mbok Darmi", Title = new("Penjual Jamu Gendong", "Herbal Drink Seller"), Schedule = "pedagang", Kind = AgentKind.Merchant, Faction = Faction.Merchant, Personality = Personality.Penolong,
            Look = new Appearance { Skin = Looks.Skins[3], Hair = Looks.Hairs[0], Shirt = Looks.Hex(0x2F7D5C), Pants = Looks.Hex(0x6E5A3C), Accent = Looks.Hex(0xF5C542), HairStyle = HairStyle.Bun, Outfit = OutfitStyle.Kebaya, Body = BodyShape.Average, Accessory = 6 },
            Lines = [new("Jamu kunyit asam, biar semangat kerja bakti.", "Turmeric-tamarind jamu, for clean-up spirit."),
                     new("Pahit di lidah, manis di badan. Kayak nasihat orang tua.", "Bitter on the tongue, sweet for the body. Like parents' advice.")],
            Persona = "Penjual jamu gendong yang keibuan dan penuh pepatah.",
        });
        c.Add(new CharacterDef
        {
            Id = "pak_hansip", Name = "Pak Hansip Udin", Title = new("Penjaga Pos Ronda", "Night-Watch Guard"), Schedule = "hansip", Personality = Personality.Penakut,
            Look = new Appearance { Skin = Looks.Skins[2], Hair = Looks.Hairs[0], Shirt = Looks.Hex(0x4F6B3A), Pants = Looks.Hex(0x3E4A2E), Accent = Looks.Hex(0xF5C542), HairStyle = HairStyle.Short, Outfit = OutfitStyle.Uniform, Body = BodyShape.Stout, Accessory = 5 },
            Lines = [new("Saya jaga pos ini dua puluh tahun. Belum pernah lihat hantu. Soalnya saya merem.", "I've guarded this post for twenty years. Never seen a ghost. I keep my eyes closed."),
                     new("Kentongan dua kali artinya aman. Tiga kali artinya saya lapar.", "Two knocks means safe. Three means I'm hungry.")],
            Persona = "Hansip penakut yang pura-pura berani.",
        });
        c.Add(new CharacterDef
        {
            Id = "warga_tani", Name = "Kang Asep", Title = new("Petani", "Farmer"), Schedule = "tani", Personality = Personality.Santai,
            Look = new Appearance { Skin = Looks.Skins[4], Hair = Looks.Hairs[0], Shirt = Looks.Hex(0x55616E), Pants = Looks.Hex(0x4A3B2E), Accent = Looks.Hex(0xC9A65A), HairStyle = HairStyle.Short, Outfit = OutfitStyle.Casual, Body = BodyShape.Slim },
            Lines = [new("Padi makin berisi makin menunduk. Saya makin lapar makin ke warung.", "Rice bows as it ripens. I head to the stall as I get hungry.")],
        });
        c.Add(new CharacterDef
        {
            Id = "bocah_bola", Name = "Dimas", Title = new("Striker Kampung", "Kampung Striker"), Schedule = "bocah", Personality = Personality.Kompetitif,
            Look = Looks.Random(88, child: true),
            Lines = [new("Bolanya ke sana! Eh, ke kolam lagi...", "Ball's over there! Oh no, the pond again...")],
        });
        c.Add(new CharacterDef
        {
            Id = "bocah_bola2", Name = "Nisa", Title = new("Kiper Andalan", "Star Goalkeeper"), Schedule = "bocah", Personality = Personality.Nekat,
            Look = Looks.Random(91, child: true),
            Lines = [new("Tendang yang kencang, aku nggak takut!", "Kick it hard, I'm not scared!")],
        });
        c.Add(new CharacterDef
        {
            Id = "tukang_parkir", Name = "Bang Parkir", Title = new("Tukang Parkir \"Gaib\"", "The \"Phantom\" Parking Attendant"), Personality = Personality.TukangIseng, Kind = AgentKind.Wanderer,
            Look = new Appearance { Skin = Looks.Skins[3], Hair = Looks.Hairs[0], Shirt = Looks.Hex(0xE0803A), Pants = Looks.Hex(0x2B3445), Accent = Looks.Hex(0xF5C542), HairStyle = HairStyle.Short, Outfit = OutfitStyle.Jacket, Body = BodyShape.Average, Accessory = 1 },
            Lines = [new("Priiit! Mundur... terus... terus... ya, dua ribu.", "Tweet! Back up... keep going... okay, two thousand."),
                     new("Saya selalu ada, bahkan saat kamu nggak bawa kendaraan.", "I'm always here, even when you didn't bring a vehicle.")],
        });

        s.Quests.Define(new QuestDef
        {
            Id = QBakti, Title = new("Kerja Bakti", "Community Clean-Up"), RewardCoins = 50,
            Description = new("Pak RT minta kampung bersih sebelum lomba 17-an. Bot AI juga ikut, siapa paling rajin?", "Pak RT wants the kampung clean before the Independence Day games. AI bots join too: who's the most diligent?"),
            Objectives = [new(new("Pungut sampah", "Pick up trash"), 8), new(new("Lapor ke Pak RT", "Report to Pak RT"))],
        });
        s.Quests.Define(new QuestDef
        {
            Id = QBakso, Title = new("Bakso Kilat", "Lightning Bakso"), RewardCoins = 35,
            Objectives = [new(new("Ambil bakso dari Bang Jali", "Get bakso from Bang Jali")), new(new("Antar ke Pak Hansip sebelum dingin", "Deliver to Pak Hansip before it gets cold"))],
        });
        s.Quests.Define(new QuestDef
        {
            Id = QParkir, Title = new("Tukang Parkir Gaib", "The Phantom Parking Attendant"), RewardCoins = 40,
            Objectives = [new(new("Temukan Bang Parkir yang muncul tiba-tiba", "Find Bang Parkir, who appears out of nowhere"), 3)],
        });
        s.Quests.Define(new QuestDef
        {
            Id = QGol, Title = new("Gol Sore", "Afternoon Goal"), RewardCoins = 30,
            Objectives = [new(new("Tendang bola masuk gawang utara", "Kick the ball into the north goal"))],
        });
    }

    public void Start(GameSession s)
    {
        s.AmbienceProfile = SoundIds.Profiles.Kampung;
        s.Quests.Start(QBakti);
        _trashTotal = s.World.Count(Akamsi.ECS.QueryDesc.Of<Collectible>());
        _goalPos = s.Places.GetValueOrDefault("gawang", new Vector3(30, 0, -28));
        _goalPos.Y = s.Terrain.HeightAt(_goalPos.X, _goalPos.Z);
        s.Places["lapangan"] = new Vector3(30, 0, -18);
        s.Places["kolam"] = new Vector3(22, 0, 26);
        s.Places["gapura"] = new Vector3(0, 0, -42);
        foreach (var bot in s.AiPlayers) _trashScore[bot] = 0;
        _trashScore[s.Player] = 0;
        s.World.Query<Transform, PhysicsProp>((Entity e, ref Transform t, ref PhysicsProp p) => _ball = e);

        // The phantom parking attendant spawns hidden; he "appears" near vehicles.
        _parkir = s.SpawnCharacter(new Vector3(-8, 0, -7), 0, s.Characters.Get("tukang_parkir")!.Look, "Bang Parkir", Faction.Villager, isAi: true);
        s.World.Add(_parkir, new CharacterRef { Id = "tukang_parkir" });
        s.World.Add(_parkir, new Interactable { Kind = InteractKind.Talk, Radius = 2.4f, PromptKey = "hud.talk", Enabled = true });
        s.World.Get<Renderable>(_parkir).Hidden = true;
        s.World.Get<Interactable>(_parkir).Enabled = false;
        _parkirTimer = 20;
    }

    // ---------------------------------------------------------------- rules
    public void Update(GameSession s, float dt)
    {
        if (_baksoCarried)
        {
            _baksoTimer -= dt;
            if (_baksoTimer <= 0)
            {
                _baksoCarried = false;
                s.Inventory.Take("bakso");
                s.Quests.States.Remove(QBakso);
                s.ShowToast(Loc.Current == Language.Indonesian ? "Baksonya keburu dingin. Coba lagi!" : "The bakso got cold. Try again!");
            }
        }

        // Phantom parking attendant: appears near a random vehicle for a while, then vanishes.
        _parkirTimer -= dt;
        if (_parkirTimer <= 0 && s.World.IsAlive(_parkir))
        {
            ref var r = ref s.World.Get<Renderable>(_parkir);
            if (r.Hidden)
            {
                Vector3[] spots = [new(-7, 0, -8.5f), new(-21, 0, -6), new(8, 0, 4.5f), new(28, 0, -12), new(-3, 0, -38)];
                var p = spots[s.Rng.Range(0, spots.Length)];
                ref var t = ref s.World.Get<Transform>(_parkir);
                t.Position = s.Terrain.Snap(p);
                r.Hidden = false;
                s.World.Get<Interactable>(_parkir).Enabled = true;
                s.PlaySound(SoundIds.Whistle, t.Position, 0.72f);
                s.Bubbles.Show(_parkir, Loc.Current == Language.Indonesian ? "PRIIIT! Kiri, kiri... terus!" : "TWEEET! Left, left... keep going!", s.Time, 3f, "Bang Parkir");
                _parkirTimer = 22;
            }
            else
            {
                r.Hidden = true;
                s.World.Get<Interactable>(_parkir).Enabled = false;
                _parkirTimer = s.Rng.Range(14f, 26f);
            }
        }

        // Goal detection
        if (!_goalScored && s.World.IsAlive(_ball))
        {
            var bp = s.World.Get<Transform>(_ball).Position;
            if (MathX.DistanceXZ(bp, _goalPos) < 1.6f && MathF.Abs(bp.Z - _goalPos.Z) < 1.0f)
            {
                _goalScored = true;
                if (!s.Quests.IsActive(QGol) && !s.Quests.IsComplete(QGol)) s.Quests.Start(QGol);
                s.Quests.Advance(QGol);
                s.PlaySound(SoundIds.Goal, bp, 0.86f);
                s.ShowToast("GOOOL!");
                s.World.Query<Transform, CharacterBody>((Entity e, ref Transform t, ref CharacterBody b) =>
                {
                    if (MathX.DistanceXZ(t.Position, bp) < 20) CharacterMotor.PlayEmote(ref b, Emotes.Cheer, 2.5f);
                });
            }
        }

        // Chaos events: small comedic happenings that rotate through the day.
        _chaosTimer -= dt;
        _eventTimer -= dt;
        if (_eventTimer <= 0) _event = null;
        if (_chaosTimer <= 0)
        {
            _chaosTimer = s.Rng.Range(40f, 70f);
            TriggerChaos(s);
        }
    }

    private void TriggerChaos(GameSession s)
    {
        int pick = s.Rng.Range(0, 3);
        bool id = Loc.Current == Language.Indonesian;
        switch (pick)
        {
            case 0:
                _event = id ? "Mati lampu sebentar! Warga panik cari lilin." : "Brief blackout! Everyone's hunting for candles.";
                s.World.Query<AiAgent, CharacterBody>((Entity e, ref AiAgent ai, ref CharacterBody b) =>
                {
                    if (ai.Kind == AgentKind.Villager && s.Rng.Chance(0.5f)) CharacterMotor.PlayEmote(ref b, Emotes.Panic, 2f);
                });
                break;
            case 1:
                _event = id ? "Bola nyasar ke kolam lagi!" : "The ball landed in the pond again!";
                if (s.World.IsAlive(_ball)) s.Physics.SetPose(s.World.Get<PhysicsProp>(_ball).Body, s.Terrain.Snap(new Vector3(30, 0, -18)) + new Vector3(0, 3, 0), new Vector3(0, 2, 0));
                _goalScored = false;
                break;
            default:
                _event = id ? "Ada diskon gorengan di warung! Semua ke warung." : "Fried snack sale at the stall! Everyone rushes over.";
                var warung = s.Places.GetValueOrDefault("warung");
                s.World.Query<AiAgent, Transform>((Entity e, ref AiAgent ai, ref Transform t) =>
                {
                    if (ai.Kind is AgentKind.Villager && s.Rng.Chance(0.6f)) { ai.Goal = AgentGoal.GoTo; ai.TargetPos = s.Terrain.Snap(warung + new Vector3(s.Rng.Range(-3f, 3f), 0, s.Rng.Range(-4f, -1f))); }
                });
                break;
        }
        _eventTimer = 8f;
        s.ShowToast(_event);
    }

    public bool OnInteract(GameSession s, Entity actor, Entity target)
    {
        if (actor != s.Player || !s.World.TryGet<CharacterRef>(target, out var cr)) return false;
        bool id = Loc.Current == Language.Indonesian;
        var def = s.Characters.Get(cr.Id)!;
        switch (cr.Id)
        {
            case "pak_rt" when s.Quests.IsActive(QBakti) && s.Quests.Stage(QBakti) == 1:
                s.Dialogue.Begin(target, def.Name, def.Title.ToString(), false);
                int mine = _trashScore.GetValueOrDefault(s.Player);
                var best = _trashScore.Where(k => k.Key != s.Player).OrderByDescending(k => k.Value).FirstOrDefault();
                string bestName = best.Key != Entity.Null && s.World.TryGet<Named>(best.Key, out var bn) ? bn.Value : "-";
                s.Dialogue.Say(id ? $"Mantap! Kamu pungut {mine} sampah. {bestName} dapat {best.Value}." : $"Great! You picked up {mine}. {bestName} got {best.Value}.");
                s.Dialogue.Say(mine >= best.Value
                    ? (id ? "Kamu juara kerja bakti! Nanti dapat piagam... dari kardus." : "You're the clean-up champion! Here's a certificate... made of cardboard.")
                    : (id ? "Bot AI lebih rajin nih. Tapi semangatmu tetap juara." : "The AI bot was busier. But your spirit is still a winner."));
                s.Quests.Advance(QBakti);
                if (!s.Quests.IsActive(QParkir) && !s.Quests.IsComplete(QParkir)) s.Quests.Start(QParkir);
                return true;
            case "pak_rt":
                s.Dialogue.Begin(target, def.Name, def.Title.ToString(), false);
                s.Dialogue.Say(def.Lines[s.Rng.Range(0, def.Lines.Length)].ToString());
                if (s.Quests.IsActive(QBakti)) s.Dialogue.Say(id ? $"Sampah tinggal {RemainingTrash(s)}. Ayo, jangan kalah sama bot!" : $"{RemainingTrash(s)} pieces left. Don't lose to the bots!");
                return true;
            case "abang_bakso":
                s.PlaySound(SoundIds.BaksoClink, s.World.Get<Transform>(target).Position, 0.65f);
                s.Dialogue.Begin(target, def.Name, def.Title.ToString(), false);
                if (!s.Quests.IsActive(QBakso) && !s.Quests.IsComplete(QBakso))
                {
                    s.Dialogue.Say(def.Lines[0].ToString());
                    s.Dialogue.Choice("bakso", id ? "Mau bantu antar bakso ke Pak Hansip di pos ronda?" : "Can you deliver bakso to Pak Hansip at the watch hut?",
                        id ? ["Siap, Bang!", "Nanti dulu"] : ["On it!", "Maybe later"], DialogueOwner.Mode);
                }
                else s.Dialogue.Say(def.Lines[1].ToString());
                return true;
            case "pak_hansip" when _baksoCarried:
                s.Dialogue.Begin(target, def.Name, def.Title.ToString(), false);
                s.Dialogue.Say(id ? "Wah, bakso! Masih panas! Kamu lebih cepat dari ojol fiktif mana pun." : "Bakso! Still hot! You're faster than any (fictional) delivery app.");
                _baksoCarried = false;
                s.Inventory.Take("bakso");
                s.Quests.Advance(QBakso);
                CharacterMotor.PlayEmote(ref s.World.Get<CharacterBody>(target), Emotes.Cheer);
                return true;
            case "penjual_jamu":
                s.Dialogue.Begin(target, def.Name, def.Title.ToString(), false);
                s.Dialogue.Say(def.Lines[s.Rng.Range(0, def.Lines.Length)].ToString());
                if (!s.Inventory.Has("jamu")) { s.Inventory.Add("jamu"); s.Dialogue.Say(id ? "Nih, satu gelas gratis. Biar larimu kencang." : "Here, a free glass. You'll run faster."); }
                return true;
            case "tukang_parkir":
                s.Dialogue.Begin(target, def.Name, def.Title.ToString(), false);
                s.Dialogue.Say(def.Lines[_parkirFound % def.Lines.Length].ToString());
                if (s.Quests.IsActive(QParkir))
                {
                    _parkirFound++;
                    s.Quests.Advance(QParkir);
                }
                s.World.Get<Renderable>(target).Hidden = true;
                s.World.Get<Interactable>(target).Enabled = false;
                _parkirTimer = s.Rng.Range(12f, 20f);
                return true;
        }
        return false;
    }

    public void OnChoice(GameSession s, string choiceId, int index)
    {
        if (choiceId != "bakso") return;
        bool id = Loc.Current == Language.Indonesian;
        if (index == 0)
        {
            s.Quests.Start(QBakso);
            s.Quests.Advance(QBakso);
            s.Inventory.Add("bakso");
            _baksoCarried = true;
            _baksoTimer = 75f;
            s.Dialogue.Say(id ? "Cepat ya! Bakso dingin itu tragedi nasional." : "Hurry! Cold bakso is a national tragedy.");
        }
        else s.Dialogue.Say(id ? "Oke, gerobaknya nggak ke mana-mana kok." : "Okay, the cart isn't going anywhere.");
    }

    public void OnCollected(GameSession s, Entity collector, Entity item, string itemId)
    {
        if (itemId != "sampah") return;
        // Companions collect for the player; AI players keep their own score.
        var scorer = s.Companions.Contains(collector) ? s.Player : collector;
        _trashScore[scorer] = _trashScore.GetValueOrDefault(scorer) + 1;
        if (scorer == s.Player) s.Quests.Advance(QBakti, 1, onlyStage: 0);
        if (RemainingTrash(s) == 0 && s.Quests.IsActive(QBakti) && s.Quests.Stage(QBakti) == 0)
            s.Quests.Advance(QBakti, 99, onlyStage: 0); // nothing left: go report
    }

    private int RemainingTrash(GameSession s)
    {
        int n = 0;
        s.World.Query<Collectible>((Entity e, ref Collectible c) => { if (!c.Collected) n++; });
        return n;
    }

    public void GetMeters(GameSession s, List<HudMeter> meters)
    {
        if (_baksoCarried) meters.Add(new HudMeter(Loc.Current == Language.Indonesian ? "Panas Bakso" : "Bakso Heat", _baksoTimer / 75f, _baksoTimer < 20 ? MeterTone.Danger : MeterTone.Warning, $"{(int)_baksoTimer}s"));
        if (s.Quests.IsActive(QBakti) && _trashTotal > 0)
            meters.Add(new HudMeter(Loc.Current == Language.Indonesian ? "Kampung Bersih" : "Kampung Clean", 1f - RemainingTrash(s) / (float)_trashTotal, MeterTone.Good));
    }

    public string? Status(GameSession s)
    {
        if (_event is not null) return _event;
        if (!s.Quests.IsActive(QBakti)) return null;
        var parts = _trashScore.OrderByDescending(k => k.Value).Take(3)
            .Select(k => $"{(k.Key == s.Player ? (Loc.Current == Language.Indonesian ? "Kamu" : "You") : s.World.TryGet<Named>(k.Key, out var n) ? n.Value : "?")} {k.Value}");
        return (Loc.Current == Language.Indonesian ? "Skor sampah: " : "Trash score: ") + string.Join(" · ", parts);
    }

    public bool TryCustomGoal(GameSession s, Entity agent, ref AiAgent ai, in Transform t, out Vector3 target)
    {
        target = default;
        // Kids chase the ball at the field during play time.
        if (ai.Kind == AgentKind.Villager && s.World.TryGet<CharacterRef>(agent, out var cr) && cr.Id.StartsWith("bocah") && s.World.IsAlive(_ball)
            && s.Env.TimeOfDay is > 6 and < 18)
        {
            var bp = s.World.Get<Transform>(_ball).Position;
            if (MathX.DistanceXZ(bp, new Vector3(30, 0, -18)) < 18)
            {
                // run to the side of the ball opposite the north goal, then through it
                var toGoal = Vector3.Normalize(new Vector3(_goalPos.X - bp.X, 0, _goalPos.Z - bp.Z) + new Vector3(0.001f, 0, 0));
                var behind = bp - toGoal * 0.9f;
                target = MathX.DistanceXZ(t.Position, behind) > 1.2f ? behind : bp + toGoal * 2f;
                ai.Sprint = true;
                return true;
            }
        }
        return false;
    }

    public void Save(Dictionary<string, string> state)
    {
        state["parkirFound"] = _parkirFound.ToString();
        state["goal"] = _goalScored ? "1" : "0";
    }

    public void Load(Dictionary<string, string> state)
    {
        if (state.TryGetValue("parkirFound", out var p)) int.TryParse(p, out _parkirFound);
        _goalScored = state.GetValueOrDefault("goal") == "1";
    }
}
