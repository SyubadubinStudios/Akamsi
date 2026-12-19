using System.Numerics;
using System.Runtime.InteropServices;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Geo;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using Akamsi.Geo;

namespace Akamsi.Games.Manasik;

/// <summary>
/// Manasik Haji &amp; Umrah: a respectful, educational walk through the rites at their real locations. Each station
/// (Miqat, Masjidil Haram, Arafah, Muzdalifah, Mina) is a scene built from OpenStreetMap + SRTM data, with live
/// weather, nearby facilities and an overview map when online. Players practise the order of the rites, the doa,
/// and staying safe in heat and crowds, guided by an ustaz, a PPIH officer and AI companions (always labeled AI).
/// </summary>
public sealed class ManasikMode : IGameMode
{
    public const string Id = "manasik";
    private const string Quest = "manasik";
    private const float HijrCenterLocalX = 5.85f;

    public GameInfo Info { get; } = new(Id, "HU",
        new Line("Manasik Haji & Umrah", "Hajj & Umrah Manasik"),
        new Line("Miqat · Masjidil Haram · Arafah · Muzdalifah · Mina", "Miqat · Masjid al-Haram · Arafah · Muzdalifah · Mina"),
        new Line("Latihan manasik di lokasi nyata: cuaca, keramaian, dan doa di setiap langkah.", "Practise the rites at the real places: weather, crowds and the doa for every step."),
        new Line("Simulasi Edukasi", "Educational Sim"), 1, 8, true);

    private readonly ManasikProgress _p;
    private readonly Station _station;
    private GeoData? _geo;
    private LiveInfo? _live;
    private double[] _prayers = [];
    private readonly HudMap _map = new();
    private bool _id => Loc.Current == Language.Indonesian;

    // characters
    private Entity _ustaz = Entity.Null, _petugas = Entity.Null, _mbah = Entity.Null, _marker = Entity.Null;
    private bool _mbahFollowing, _mbahHelped;
    private readonly List<Crowd> _crowd = [];
    private int _frame;

    // rite state
    private bool _tawafStarted, _lapInvalid, _autoWalk, _secondaryLast, _primaryLast;
    private float _tawafAngle, _lastAngle;
    private int _laps, _saiTrips, _throws, _jamrahIndex, _pilesCollected;
    private bool _saiAtSafa = true, _saiStarted;
    private float _prayTimer, _doaCount, _faintTimer, _restTimer;
    private Vector3 _restTarget;
    private int _quizIndex;
    private readonly List<(Entity E, Vector3 From, Vector3 To, float T)> _pebblesInFlight = [];

    // conditions
    private float _adzanTimer, _adzanStill;
    private Prayer _adzanPrayer;
    private float _lastHour = -1;
    private WeatherNow _weather = Weather.Climatology(DateTime.Now);
    private bool _shaded, _misted;

    public ManasikMode() : this(new ManasikProgress()) { }

    public ManasikMode(ManasikProgress progress)
    {
        _p = progress;
        _station = progress.Station;
    }

    public ManasikProgress Progress => _p;
    public Station Station => _station;
    public int Laps => _laps;
    public int SaiTrips => _saiTrips;
    public int Throws => _throws;
    public float WeatherFeelsLike => _weather.FeelsLikeC;

    // ================================================================== scene & content
    public SceneDocument CreateScene()
    {
        float hour = _p.Current?.Hour ?? 7.5f;
        return ManasikScenes.Build(_station, hour);
    }

    public void Register(GameSession s)
    {
        s.Items.Add(new ItemDef("kerikil", new Line("Kerikil", "Pebbles"), "KR"));
        s.Items.Add(new ItemDef("payung", new Line("Payung", "Umbrella"), "PY"));
        s.Items.Add(new ItemDef("air", new Line("Botol Air", "Water Bottle"), "AR"));
        s.Characters.Add(new CharacterDef
        {
            Id = "ustaz", Name = "Ustaz Hasan", Title = new("Pembimbing Ibadah (KBIHU)", "Religious Guide (KBIHU)"), Personality = Personality.Penolong,
            Look = new Appearance { Skin = Looks.Skins[2], Hair = Looks.Hairs[0], Shirt = Looks.Hex(0xF4F2EC), Pants = Looks.Hex(0xF4F2EC), Accent = Looks.Hex(0x2F7D5C), HairStyle = HairStyle.Short, Outfit = OutfitStyle.Ihram, Body = BodyShape.Average },
            Lines = [new("Pelan-pelan saja. Ibadah ini bukan lomba, yang penting tertib dan khusyuk.", "Take it slowly. This worship isn't a race; what matters is order and focus."),
                     new("Kalau ragu hitungan putaran, ambil jumlah yang paling sedikit, lalu sempurnakan.", "If you're unsure of your count, take the lower number and complete it.")],
            Persona = "Ustaz pembimbing manasik yang sabar, menjelaskan dengan sederhana dan menenangkan.",
        });
        s.Characters.Add(new CharacterDef
        {
            Id = "ppih", Name = "Bu Ratna", Title = new("Petugas PPIH", "PPIH Hajj Officer"), Personality = Personality.Penolong,
            Look = new Appearance { Skin = Looks.Skins[1], Hair = Looks.Hairs[0], Shirt = Looks.Hex(0x3D5A80), Pants = Looks.Hex(0x2B3445), Accent = Looks.Hex(0xE9E4D8), HairStyle = HairStyle.Hijab, Outfit = OutfitStyle.Uniform, Body = BodyShape.Average, Accessory = 6 },
            Lines = [new("Jangan lupa minum, ya. Di sini panasnya bisa lebih dari 45 derajat.", "Remember to drink. It can get hotter than 45 degrees here."),
                     new("Gelang identitas selalu dipakai. Kalau terpisah, cari petugas berompi seperti saya.", "Always wear your ID bracelet. If you get separated, look for an officer in a vest like mine.")],
            Persona = "Petugas haji Indonesia yang sigap, ramah, dan peduli kesehatan jamaah lansia.",
        });
        s.Characters.Add(new CharacterDef
        {
            Id = "mbah_sumi", Name = "Mbah Sumi", Title = new("Jamaah Lansia", "Elderly Pilgrim"), Personality = Personality.Santai,
            Look = new Appearance { Skin = Looks.Skins[2], Hair = Looks.Hairs[3], Shirt = Looks.Hex(0xF4F2EC), Pants = Looks.Hex(0xF4F2EC), Accent = Looks.Hex(0xF4F2EC), HairStyle = HairStyle.Hijab, Outfit = OutfitStyle.WhiteDress, Body = BodyShape.Elder },
            Lines = [new("Nak, rombongan saya kok tidak kelihatan ya...", "Dear, I can't see my group anywhere...")],
            Persona = "Jamaah lansia dari Jawa yang terpisah dari rombongan, sabar tapi sedikit cemas.",
        });
        var steps = _p.Scenario == ManasikScenario.None ? [] : _p.Steps;
        s.Quests.Define(new QuestDef
        {
            Id = Quest,
            Title = _p.Scenario switch
            {
                ManasikScenario.Haji => new("Manasik Haji Tamattu'", "Hajj Tamattu' Manasik"),
                ManasikScenario.Umrah => new("Manasik Umrah", "Umrah Manasik"),
                _ => new("Manasik Haji & Umrah", "Hajj & Umrah Manasik"),
            },
            Description = ManasikContent.Disclaimer,
            Objectives = steps.Count > 0
                ? [.. steps.Select(st => new QuestObjective(st.Title, st.Target))]
                : [new QuestObjective(new("Pilih program manasik bersama Ustaz Hasan", "Choose a manasik programme with Ustaz Hasan"))],
            RewardCoins = 0,
        });
    }

    // ================================================================== start
    public void Start(GameSession s)
    {
        s.AmbienceProfile = _station switch
        {
            Station.Miqat => SoundIds.Profiles.Miqat,
            Station.Haram => SoundIds.Profiles.Haram,
            Station.Arafah => SoundIds.Profiles.Arafah,
            Station.Muzdalifah => SoundIds.Profiles.Muzdalifah,
            _ => SoundIds.Profiles.Mina,
        };
        _geo = s.Terrain.Geo;
        bool online = !s.Options.Headless && Environment.GetEnvironmentVariable("AKAMSI_OFFLINE") != "1";
        _live = new LiveInfo(_geo);
        _live.Start(online, _station is Station.Haram or Station.Miqat ? 17 : 16, _station == Station.Haram ? 900 : 1500);
        s.Env.DayLengthMinutes = _station switch { Station.Arafah => 14, Station.Muzdalifah => 20, _ => 40 };
        if (_geo is not null)
        {
            var date = _p.Scenario == ManasikScenario.Haji ? HajjDate(_p.Current) : DateOnly.FromDateTime(DateTime.Now);
            _prayers = PrayerTimes.Compute(date, _geo.OriginLat, _geo.OriginLon);
        }
        _lastHour = s.Env.TimeOfDay;

        s.Quests.Start(Quest);
        if (_p.Scenario != ManasikScenario.None && s.Quests.States.TryGetValue(Quest, out var qs))
        {
            qs.Stage = Math.Min(_p.Step, _p.Steps.Count - 1);
            qs.Progress = 0;
        }
        s.Inventory.Items.Clear();
        if (_p.Pebbles > 0) s.Inventory.Add("kerikil", _p.Pebbles);
        if (_p.Umbrella) s.Inventory.Add("payung");

        DressPlayer(s);
        DressTeam(s);
        SpawnGuides(s);
        SpawnCrowd(s);
        SetupInteractables(s);
        _marker = s.SpawnPrefab("penanda_ritual", s.SpawnPoint);
        if (_p.Current?.Kind == RiteKind.Pebbles) SpawnPebblePiles(s, 6);
        if (_station == Station.Mina && _p.Pebbles < 7) SpawnPebblePiles(s, 3);
        foreach (var bot in s.AiPlayers) if (s.World.IsAlive(bot)) s.World.Get<AiAgent>(bot).Command = AiCommand.Follow;

        s.ShowToast(ManasikScenes.Title(_station) + (_p.Current is { } st ? "  ·  " + st.Title : ""));
        if (_p.Scenario == ManasikScenario.None) OpenChooser(s);
        else if (_p.Current is { } cur) Brief(s, cur);
    }

    private static DateOnly HajjDate(RiteStep? step)
    {
        // Estimated civil dates for Dhul Hijjah 1448 AH (the exact day follows the official moon sighting).
        var arafah = new DateOnly(2027, 5, 15);
        return step?.Station switch
        {
            Station.Arafah => arafah,
            Station.Muzdalifah => arafah,
            Station.Mina when step.Kind == RiteKind.Tasyrik => arafah.AddDays(2),
            Station.Mina => arafah.AddDays(1),
            _ => arafah.AddDays(1),
        };
    }

    private void OpenChooser(GameSession s)
    {
        s.Dialogue.Begin(_ustaz, "Ustaz Hasan", Loc.Current == Language.Indonesian ? "Pembimbing Ibadah (KBIHU)" : "Religious Guide (KBIHU)", false);
        s.Dialogue.Say(_id ? "Assalamu'alaikum! Selamat datang di latihan manasik. Kita akan berlatih di lokasi aslinya, langkah demi langkah."
                           : "Assalamu'alaikum! Welcome to manasik practice. We'll rehearse at the real locations, step by step.");
        s.Dialogue.Say(_id ? ManasikContent.Disclaimer.Id : ManasikContent.Disclaimer.En);
        s.Dialogue.Choice("gender", _id ? "Kamu berlatih sebagai jamaah..." : "You are practising as a...",
            _id ? ["Jamaah pria", "Jamaah wanita"] : ["Male pilgrim", "Female pilgrim"], DialogueOwner.Mode);
    }

    /// <summary>Picks the programme without the dialogue (automation and tests).</summary>
    public void ChooseProgram(GameSession s, ManasikScenario scenario, bool female, bool practiceAtHaram = false)
    {
        _p.Female = female;
        _p.Scenario = scenario;
        _p.Step = 0;
        if (practiceAtHaram) { _p.Step = 3; _p.InIhram = true; }
        Journal(s, _id ? $"Program dipilih: {(scenario == ManasikScenario.Haji ? "Haji Tamattu'" : "Umrah")}" : $"Programme: {scenario}");
        if (scenario == ManasikScenario.Umrah && !practiceAtHaram)
        {
            // already at the miqat: restart this scene so the quest lists the umrah steps
            s.TravelTo = new ManasikMode(_p.Clone());
            return;
        }
        if (scenario == ManasikScenario.Haji) _p.InIhram = true;
        s.TravelTo = new ManasikMode(_p.Clone());
    }

    private void Brief(GameSession s, RiteStep step)
    {
        if (s.Options.Headless) return;
        string? tip = step.Kind switch
        {
            RiteKind.Ihram => T(ManasikContent.Tips.Ihram),
            RiteKind.Tawaf => T(ManasikContent.Tips.Tawaf),
            RiteKind.Sai => T(ManasikContent.Tips.Sai),
            RiteKind.Wukuf => T(ManasikContent.Tips.Wukuf),
            RiteKind.Pebbles or RiteKind.Mabit => T(ManasikContent.Tips.Muzdalifah),
            RiteKind.Lontar => T(ManasikContent.Tips.Jumrah),
            RiteKind.Tasyrik => T(ManasikContent.Tips.Tasyrik),
            _ => null,
        };
        if (tip is null) return;
        s.Dialogue.Begin(_ustaz, "Ustaz Hasan", _id ? "Pembimbing Ibadah (KBIHU)" : "Religious Guide (KBIHU)", false);
        s.Dialogue.Say(T(step.Title) + ".");
        s.Dialogue.Say(tip);
        if (step.Kind is RiteKind.Tawaf or RiteKind.Sai)
            s.Dialogue.Say(_id ? "Tips: tekan Q untuk jalan otomatis (dipercepat) bila ingin menghemat waktu latihan." : "Tip: press Q to auto-walk (time-lapse) if you want to save practice time.");
    }

    // ================================================================== looks
    private static readonly Vector3 White = new(0.95f, 0.95f, 0.93f);

    private void DressPlayer(GameSession s)
    {
        if (!s.World.IsAlive(s.Player)) return;
        ref var a = ref s.World.Get<Appearance>(s.Player);
        Dress(ref a, _p.Female, _p.InIhram, _p.Bald, idhtiba: false);
    }

    private static void Dress(ref Appearance a, bool female, bool ihram, bool bald, bool idhtiba)
    {
        if (female)
        {
            a.Outfit = OutfitStyle.WhiteDress;
            a.HairStyle = HairStyle.Hijab;
            a.Shirt = a.Pants = White;
            a.Accent = ihram ? White : new Vector3(0.86f, 0.84f, 0.78f);
            a.Accessory = 0;
        }
        else if (ihram)
        {
            a.Outfit = OutfitStyle.Ihram;
            a.Shirt = a.Pants = White;
            a.HairStyle = bald ? HairStyle.Bald : HairStyle.Short;
            a.Accessory = idhtiba ? (byte)7 : (byte)0;
        }
        else
        {
            a.Outfit = OutfitStyle.Batik;
            a.Shirt = new Vector3(0.93f, 0.92f, 0.88f);
            a.Pants = new Vector3(0.25f, 0.25f, 0.28f);
            a.HairStyle = HairStyle.Peci;
            a.Hair = new Vector3(0.08f, 0.08f, 0.09f);
            a.Accessory = 0;
        }
    }

    private void DressTeam(GameSession s)
    {
        foreach (var e in s.Companions.Concat(s.AiPlayers))
        {
            if (!s.World.IsAlive(e)) continue;
            ref var a = ref s.World.Get<Appearance>(e);
            bool female = a.HairStyle is HairStyle.Hijab or HairStyle.Long or HairStyle.Bun;
            Dress(ref a, female, _p.InIhram || _p.Scenario != ManasikScenario.None, false, false);
        }
    }

    private static Appearance CrowdLook(ref FastRandom r, bool female, bool ihram)
    {
        var skins = new[] { Looks.Hex(0xF0CDA8), Looks.Hex(0xE7B98F), Looks.Hex(0xD2A074), Looks.Hex(0xB98157), Looks.Hex(0x9C6B45), Looks.Hex(0x7D5236), Looks.Hex(0x5A3A26) };
        var a = new Appearance
        {
            Skin = skins[r.Range(0, skins.Length)], Hair = Looks.Hairs[r.Range(0, Looks.Hairs.Length)],
            Body = r.Range(0, 10) switch { 0 => BodyShape.Elder, 1 => BodyShape.Stout, 2 => BodyShape.Slim, 3 => BodyShape.Tall, _ => BodyShape.Average },
        };
        Dress(ref a, female, ihram, r.Chance(0.2f), r.Chance(0.5f));
        if (female)
        {
            // many groups wear a scarf or headscarf in their country's or group's colors
            Vector3[] scarves = [White, White, Looks.Hex(0x2F7D5C), Looks.Hex(0x3D5A80), Looks.Hex(0xC9A227), Looks.Hex(0x8E3B46), Looks.Hex(0xE8DCC4)];
            a.Accent = scarves[r.Range(0, scarves.Length)];
            a.Shirt = a.Pants = r.Chance(0.75f) ? White : Looks.Hex(0xE8E2D2);
        }
        return a;
    }

    // ================================================================== characters
    private void SpawnGuides(GameSession s)
    {
        var sp = s.SpawnPoint;
        var fwd = MathX.Forward(s.World.IsAlive(s.Player) ? s.World.Get<CharacterBody>(s.Player).Yaw : 0);
        var side = new Vector3(fwd.Z, 0, -fwd.X);
        _ustaz = SpawnNpc(s, "ustaz", sp + fwd * 5 + side * 2.5f);
        ref var ua = ref s.World.Get<Appearance>(_ustaz);
        Dress(ref ua, false, _p.InIhram || _p.Scenario == ManasikScenario.Haji, false, false);
        var flag = s.Places.TryGetValue("rombongan", out var f) ? f : sp + side * 6;
        _petugas = SpawnNpc(s, "ppih", flag + new Vector3(2.5f, 0, 1.5f));
        bool lostEvent = _station == Station.Haram || (_station == Station.Mina && _p.Current?.Kind == RiteKind.Tasyrik);
        if (lostEvent && !_mbahHelped)
        {
            var lostAt = _station == Station.Haram ? new Vector3(-38, 0, -45) : sp + fwd * 40 - side * 22;
            _mbah = SpawnNpc(s, "mbah_sumi", lostAt);
        }
    }

    private Entity SpawnNpc(GameSession s, string id, Vector3 at)
    {
        var def = s.Characters.Get(id)!;
        var p = s.Nav.NearestWalkable(at);
        var e = s.SpawnCharacter(p, 0, def.Look, def.Name, Faction.Villager, isAi: false);
        s.World.Add(e, new CharacterRef { Id = id });
        s.World.Add(e, new Interactable { Kind = InteractKind.Talk, Radius = 2.8f, PromptKey = "hud.talk", Enabled = true });
        return e;
    }

    private void SetupInteractables(GameSession s)
    {
        foreach (var (sceneId, e) in s.BySceneId)
        {
            var obj = s.Scene.Find(sceneId);
            if (obj is null || !s.World.IsAlive(e)) continue;
            float radius = obj.Prefab switch
            {
                "bus_jamaah" => obj.Properties.ContainsKey("place") ? 7.5f : 0,
                "dispenser_zamzam" => 2.6f,
                "kios_cukur" => 3.8f,
                "tikar" => obj.Properties.ContainsKey("place") ? 2.6f : 0,
                "tempat_wudhu" => obj.Properties.ContainsKey("place") ? 3.6f : 0,
                "papan_info" or "tugu_miqat" => 3.0f,
                _ => 0,
            };
            if (radius <= 0) continue;
            if (s.World.TryGet<Interactable>(e, out _)) s.World.Get<Interactable>(e).Radius = radius;
            else s.World.Add(e, new Interactable { Kind = InteractKind.Use, Radius = radius, PromptKey = "hud.use", Enabled = true });
        }
    }

    private void SpawnPebblePiles(GameSession s, int count)
    {
        var c = s.SpawnPoint;
        for (int i = 0; i < count; i++)
        {
            float a = i * 1.7f + 0.4f, r = 7 + i * 3.1f;
            var p = s.Nav.NearestWalkable(c + new Vector3(MathF.Cos(a) * r, 0, MathF.Sin(a) * r));
            var e = s.SpawnPrefab("kerikil", p, 0, "kerikil");
            if (s.World.IsAlive(e)) s.World.Get<Collectible>(e).Amount = 7;
        }
    }

    // ================================================================== crowd
    private enum CrowdRole : byte { Tawaf, Sai, Wander, Stream, Rest }

    private struct Crowd
    {
        public Entity E;
        public CrowdRole Role;
        public float Radius, Speed, Lane, Pause;
        public bool Forward;
        public Vector2 Home, Target;
        public float HomeRadius;
    }

    private void SpawnCrowd(GameSession s)
    {
        var r = new FastRandom(4242 + (ulong)_station * 17);
        bool ihram = _station != Station.Mina || _p.Current?.Kind == RiteKind.Lontar;
        void Add(CrowdRole role, Vector2 pos, float speed = 1)
        {
            bool female = r.Chance(0.45f);
            var look = CrowdLook(ref r, female, ihram);
            var p = s.Nav.NearestWalkable(new Vector3(pos.X, 0, pos.Y));
            var e = s.SpawnCharacter(p, r.Range(0f, MathF.Tau), look, "", Faction.Villager, isAi: false);
            var m = new Crowd { E = e, Role = role, Speed = speed * r.Range(0.75f, 1.1f) * (look.Body == BodyShape.Elder ? 0.7f : 1f), Home = pos, HomeRadius = 30, Target = pos };
            _crowd.Add(m);
        }
        var sp = new Vector2(s.SpawnPoint.X, s.SpawnPoint.Z);
        switch (_station)
        {
            case Station.Haram:
                for (int i = 0; i < 56; i++)
                {
                    float rad = 9.5f + MathF.Pow(r.Range(0f, 1f), 0.8f) * 26f, ang = r.Range(0f, MathF.Tau);
                    var pos = new Vector2(MathF.Cos(ang) * rad, -MathF.Sin(ang) * rad);
                    Add(CrowdRole.Tawaf, pos, 0.85f);
                    var last = _crowd[^1]; last.Radius = rad; _crowd[^1] = last;
                }
                for (int i = 0; i < 18; i++)
                {
                    float t = r.Range(0.05f, 0.95f);
                    var pos = Vector2.Lerp(ManasikScenes.Safa, ManasikScenes.Marwah, t);
                    Add(CrowdRole.Sai, pos);
                    var last = _crowd[^1]; last.Forward = r.Chance(0.5f); last.Lane = r.Range(3.5f, 10.5f); _crowd[^1] = last;
                }
                for (int i = 0; i < 8; i++) Add(CrowdRole.Rest, new Vector2(r.Range(-50f, 40f), r.Range(48f, 62f)));
                break;
            case Station.Arafah:
                var camp = s.Places.TryGetValue("camp", out var cp) ? new Vector2(cp.X, cp.Z) : sp;
                for (int i = 0; i < 22; i++) { Add(CrowdRole.Wander, camp + new Vector2(r.Range(-35f, 35f), r.Range(-30f, 30f)), 0.7f); var l = _crowd[^1]; l.Home = camp; l.HomeRadius = 38; _crowd[^1] = l; }
                for (int i = 0; i < 14; i++) { Add(CrowdRole.Wander, new Vector2(r.Range(-40f, 40f), r.Range(-40f, 40f)), 0.6f); var l = _crowd[^1]; l.Home = Vector2.Zero; l.HomeRadius = 45; _crowd[^1] = l; }
                for (int i = 0; i < 10; i++) Add(CrowdRole.Rest, camp + new Vector2(r.Range(-30f, 30f), r.Range(-28f, -20f)));
                break;
            case Station.Muzdalifah:
                for (int i = 0; i < 20; i++) Add(CrowdRole.Rest, sp + new Vector2(r.Range(-26f, 26f), r.Range(-6f, 40f)));
                for (int i = 0; i < 16; i++) { Add(CrowdRole.Wander, sp + new Vector2(r.Range(-40f, 40f), r.Range(0f, 50f)), 0.6f); var l = _crowd[^1]; l.Home = sp + new Vector2(0, 20); l.HomeRadius = 45; _crowd[^1] = l; }
                break;
            case Station.Mina:
                var campM = s.Places.TryGetValue("camp", out var cm) ? new Vector2(cm.X, cm.Z) : sp;
                for (int i = 0; i < 40; i++)
                {
                    var start = Vector2.Lerp(ManasikScenes.JumrahAqabah, ManasikScenes.JumrahUla, r.Range(-0.2f, 1.1f)) + new Vector2(r.Range(-14f, 14f), r.Range(-14f, 14f));
                    Add(CrowdRole.Stream, start);
                    var l = _crowd[^1]; l.Home = campM; l.Lane = r.Range(0, 3); l.Forward = r.Chance(0.7f); _crowd[^1] = l;
                }
                break;
            default:
                for (int i = 0; i < 16; i++) { Add(CrowdRole.Wander, sp + new Vector2(r.Range(-30f, 30f), r.Range(-10f, 60f)), 0.8f); var l = _crowd[^1]; l.Home = sp + new Vector2(0, 30); l.HomeRadius = 45; _crowd[^1] = l; }
                break;
        }
    }

    private void UpdateCrowd(GameSession s, float dt, Vector2 player)
    {
        var span = CollectionsMarshal.AsSpan(_crowd);
        bool praying = _adzanTimer > 0;
        for (int i = 0; i < span.Length; i++)
        {
            ref var m = ref span[i];
            if (!s.World.IsAlive(m.E)) continue;
            ref var t = ref s.World.Get<Transform>(m.E);
            ref var b = ref s.World.Get<CharacterBody>(m.E);
            var p = new Vector2(t.Position.X, t.Position.Z);
            float dist = Vector2.Distance(p, player);
            bool far = dist > 110;
            if (far && (_frame + i) % 3 != 0) continue;
            float ldt = far ? dt * 3 : dt;
            Vector2 want = Vector2.Zero;
            if (m.Pause > 0) m.Pause -= ldt;
            switch (m.Role)
            {
                case CrowdRole.Tawaf:
                {
                    float rad = MathF.Max(p.Length(), 0.1f);
                    var radial = p / rad;
                    var tangent = new Vector2(radial.Y, -radial.X); // anticlockwise seen from above (x east, z south)
                    // stay outside the Hijr Ismail: push away from its center
                    var hijr = ManasikScenes.KaabaLocal(HijrCenterLocalX + 3.5f, 0);
                    var fromHijr = p - hijr;
                    float hd = fromHijr.Length();
                    want = tangent + radial * Math.Clamp((m.Radius - rad) * 0.25f, -0.6f, 0.6f);
                    if (hd < 10.5f) want += fromHijr / MathF.Max(hd, 0.1f) * (10.5f - hd) * 0.4f;
                    break;
                }
                case CrowdRole.Sai:
                {
                    var dir = Vector2.Normalize(ManasikScenes.Marwah - ManasikScenes.Safa);
                    var side = new Vector2(-dir.Y, dir.X);
                    var end = m.Forward ? ManasikScenes.Marwah : ManasikScenes.Safa;
                    var goal = end + side * (m.Forward ? m.Lane : -m.Lane);
                    if (Vector2.Distance(p, goal) < 7) m.Forward = !m.Forward;
                    want = Vector2.Normalize(goal - p);
                    break;
                }
                case CrowdRole.Wander:
                    if (Vector2.Distance(p, m.Target) < 2.5f || m.Target == default)
                    {
                        float a = (i * 2.399f + _frame * 0.0007f) % MathF.Tau;
                        float rr = m.HomeRadius * (0.2f + ((i * 37 + _frame / 97) % 10) / 12f);
                        m.Target = m.Home + new Vector2(MathF.Cos(a), MathF.Sin(a)) * rr;
                        m.Pause = 2 + (i % 5);
                    }
                    want = m.Pause > 0 ? Vector2.Zero : Vector2.Normalize(m.Target - p);
                    break;
                case CrowdRole.Stream:
                {
                    var jam = (int)m.Lane switch { 0 => ManasikScenes.JumrahAqabah, 1 => ManasikScenes.JumrahWustha, _ => ManasikScenes.JumrahUla };
                    var goal = m.Forward ? jam + new Vector2(-0.498f, 0.867f) * (6 + (i % 5)) * (i % 2 == 0 ? 1 : -1) : m.Home;
                    float d = Vector2.Distance(p, goal);
                    if (d < 4)
                    {
                        if (m.Forward) { m.Pause = 4; CharacterMotor.PlayEmote(ref b, Emotes.Istilam, 3.5f); }
                        m.Forward = !m.Forward;
                    }
                    want = m.Pause > 0 ? Vector2.Zero : Vector2.Normalize(goal - p);
                    break;
                }
                case CrowdRole.Rest:
                    if (b.EmoteTimer <= 0 && (_frame + i * 13) % 400 == 0) CharacterMotor.PlayEmote(ref b, Emotes.Pray, 5);
                    break;
            }
            if (praying)
            {
                want = Vector2.Zero;
                if (b.EmoteTimer <= 0.2f) CharacterMotor.PlayEmote(ref b, Emotes.Pray, 3);
            }
            else if (want != Vector2.Zero && !far)
            {
                // light separation so the crowd flows instead of overlapping
                for (int j = 0; j < span.Length; j++)
                {
                    if (j == i) continue;
                    var q = s.World.Get<Transform>(span[j].E).Position;
                    float dx = p.X - q.X, dz = p.Y - q.Z;
                    if (MathF.Abs(dx) > 1.1f || MathF.Abs(dz) > 1.1f) continue;
                    float dd = MathF.Sqrt(dx * dx + dz * dz) + 1e-3f;
                    if (dd < 1.1f) want += new Vector2(dx, dz) / dd * (1.1f - dd) * 1.5f;
                }
                if (dist < 1.3f) want += Vector2.Normalize(p - player + new Vector2(1e-3f, 0)) * 0.8f;
            }
            var input = default(InputState);
            if (want.LengthSquared() > 1e-4f)
            {
                input.Move = new Vector2(0, MathF.Min(1, want.Length()));
                input.CameraYaw = MathF.Atan2(want.X, want.Y);
            }
            CharacterMotor.Step(ref t, ref b, input, ldt, s.Terrain, s.Collision, m.Speed);
        }
    }

    // ================================================================== update
    public void Update(GameSession s, float dt)
    {
        _frame++;
        SessionDt.Set(dt);
        if (!s.World.IsAlive(s.Player)) return;
        ref var pt = ref s.World.Get<Transform>(s.Player);
        ref var pb = ref s.World.Get<CharacterBody>(s.Player);
        var pp = pt.Position;
        var p2 = new Vector2(pp.X, pp.Z);
        var input = s.LastInput;
        bool primary = input.Primary && !_primaryLast; _primaryLast = input.Primary;
        bool secondary = input.Secondary && !_secondaryLast; _secondaryLast = input.Secondary;

        if (_frame % 30 == 1)
        {
            // Hajj uses the season's climate (the hajj falls in May-June); umrah uses today's live weather when online.
            if (_p.Scenario != ManasikScenario.Haji && _live?.Weather is { } w) _weather = w;
            else _weather = Weather.Climatology(LocalDateTime(s), _station is Station.Arafah or Station.Mina ? 1.5f : 0);
        }

        UpdateCrowd(s, dt, p2);
        UpdateAdzan(s, dt, pb);
        UpdateHealth(s, dt, ref pt, ref pb);
        UpdatePebbles(s, dt);
        UpdateNpcs(s, dt, pp);
        if (_faintTimer > 0) return;

        var step = _p.Current;
        if (step is not null)
        {
            if (secondary && step.Kind is RiteKind.Tawaf or RiteKind.Sai)
            {
                _autoWalk = !_autoWalk;
                s.ShowToast(_autoWalk ? (_id ? "Jalan otomatis (dipercepat): AKTIF" : "Auto-walk (time-lapse): ON") : (_id ? "Jalan otomatis: MATI" : "Auto-walk: OFF"));
            }
            switch (step.Kind)
            {
                case RiteKind.Tawaf: UpdateTawaf(s, dt, ref pt, ref pb, step); break;
                case RiteKind.Sai: UpdateSai(s, dt, ref pt, ref pb, step); break;
                case RiteKind.Shalat: UpdateShalat(s, dt, ref pb, p2); break;
                case RiteKind.Wukuf: UpdateWukuf(s, dt); break;
                case RiteKind.Lontar or RiteKind.Tasyrik: if (primary) TryThrow(s, ref pb, pp, step); break;
            }
            if (_restTimer > 0)
            {
                _restTimer -= dt;
                s.ScreenFade = MathX.Clamp01(_restTimer > 1 ? (2.5f - _restTimer) / 1.5f : _restTimer);
                if (_restTimer <= 1 && _restTarget.X >= 0)
                {
                    s.Env.TimeOfDay = _restTarget.X;
                    s.Env.Recompute();
                    _restTarget = new Vector3(-1, 0, 0);
                }
                if (_restTimer <= 0) s.ScreenFade = 0;
            }
            UpdateMarker(s, step, p2);
        }
    }

    private DateTime LocalDateTime(GameSession s)
    {
        var date = _p.Scenario == ManasikScenario.Haji ? HajjDate(_p.Current).ToDateTime(TimeOnly.MinValue) : DateTime.UtcNow.AddHours(3).Date;
        return date.AddHours(s.Env.TimeOfDay);
    }

    // ---------------------------------------------------------------- tawaf
    private static float MapAngle(Vector2 p) => MathF.Atan2(-p.Y, p.X);

    private void UpdateTawaf(GameSession s, float dt, ref Transform pt, ref CharacterBody pb, RiteStep step)
    {
        var p = new Vector2(pt.Position.X, pt.Position.Z);
        float rad = p.Length();
        float ang = MapAngle(p);
        float lineAng = MapAngle(ManasikScenes.HajarAswad);
        ref var look = ref s.World.Get<Appearance>(s.Player);
        if (!_p.Female && look.Accessory != 7 && _laps < 7) Dress(ref look, false, true, _p.Bald, idhtiba: true);
        if (!_tawafStarted)
        {
            float off = MathF.Abs(WrapPi(ang - lineAng));
            if (rad > 8 && rad < 72 && off < 0.12f)
            {
                _tawafStarted = true;
                _tawafAngle = 0;
                _lastAngle = ang;
                CharacterMotor.PlayEmote(ref pb, Emotes.Istilam, 2.5f);
                s.PlaySound(SoundIds.ManasikTalbiyah, null, 0.72f);
                s.Bubbles.Show(s.Player, ManasikContent.Istilam.Transliteration, s.Time, 3.5f, s.Options.PlayerName);
                s.ShowToast(T(ManasikContent.Tips.Istilam));
            }
            return;
        }
        if (_autoWalk) AutoWalk(s, ref pt, ref pb, Tangent(p, MathF.Max(rad, 11)));
        float d = WrapPi(ang - _lastAngle);
        _lastAngle = ang;
        if (rad < 60) _tawafAngle += d;
        if (InsideHijr(p)) _lapInvalid = true;
        if (_tawafAngle < -0.6f)
        {
            _tawafAngle = 0;
            s.ShowToast(_id ? "Arah tawaf terbalik! Ka'bah harus selalu di sebelah kirimu." : "Wrong direction! Keep the Kaaba on your left.");
        }
        int laps = (int)(_tawafAngle / MathF.Tau);
        if (laps > _laps)
        {
            if (_lapInvalid)
            {
                _tawafAngle -= MathF.Tau;
                _lapInvalid = false;
                s.ShowToast(_id ? "Putaran ini tidak dihitung: tawaf harus di luar Hijr Ismail." : "This round doesn't count: tawaf must go around the Hijr Ismail.");
                return;
            }
            _laps = laps;
            _p.Score += 10;
            CharacterMotor.PlayEmote(ref pb, Emotes.Istilam, 2f);
            s.Bubbles.Show(s.Player, ManasikContent.Istilam.Transliteration, s.Time, 3f, s.Options.PlayerName);
            s.Quests.Advance(Quest, 1, onlyStage: _p.Step);
            string extra = !_p.Female && _laps < 3 ? "  " + (_id ? "(Raml: berjalan cepat bila lapang)" : "(Raml: walk briskly if there's room)") : "";
            s.ShowToast((_id ? $"Putaran {_laps} dari 7 selesai" : $"Round {_laps} of 7 done") + extra);
            if (_laps < 7) s.PlaySound(SoundIds.ManasikLap, null, 0.72f, 0.96f + _laps * 0.025f);
            if (_laps >= 7)
            {
                Dress(ref look, _p.Female, true, _p.Bald, idhtiba: false);
                _autoWalk = false;
                s.PlaySound(SoundIds.ManasikComplete, null, 0.86f);
                Journal(s, T(step.Title));
                CompleteStep(s, _id ? "Tawaf selesai. Tutup kembali bahu kanan." : "Tawaf complete. Cover your right shoulder again.");
            }
        }
    }

    private static Vector2 Tangent(Vector2 p, float wantRadius)
    {
        float rad = MathF.Max(p.Length(), 0.1f);
        var radial = p / rad;
        return Vector2.Normalize(new Vector2(radial.Y, -radial.X) + radial * Math.Clamp((wantRadius - rad) * 0.2f, -0.5f, 0.5f));
    }

    private static bool InsideHijr(Vector2 p)
    {
        // into Kaaba-local coordinates
        float s = MathF.Sin(ManasikScenes.KaabaYaw), c = MathF.Cos(ManasikScenes.KaabaYaw);
        float lx = p.X * c - p.Y * s, lz = p.X * s + p.Y * c;
        if (lx < HijrCenterLocalX) return false;
        float ex = (lx - HijrCenterLocalX) / 7.0f, ez = lz / 5.9f;
        return ex * ex + ez * ez < 1;
    }

    private static float WrapPi(float a)
    {
        while (a > MathF.PI) a -= MathF.Tau;
        while (a < -MathF.PI) a += MathF.Tau;
        return a;
    }

    private void AutoWalk(GameSession s, ref Transform pt, ref CharacterBody pb, Vector2 dir)
    {
        if (s.Dialogue.Open || dir.LengthSquared() < 1e-4f) return;
        var input = new InputState { Move = new Vector2(0, 1), CameraYaw = MathF.Atan2(dir.X, dir.Y) };
        CharacterMotor.Step(ref pt, ref pb, input, s.LastDt(), s.Terrain, s.Collision, 2.6f);
    }

    // ---------------------------------------------------------------- sa'i
    private void UpdateSai(GameSession s, float dt, ref Transform pt, ref CharacterBody pb, RiteStep step)
    {
        var p = new Vector2(pt.Position.X, pt.Position.Z);
        var safa = ManasikScenes.Safa;
        var marwah = ManasikScenes.Marwah;
        var axis = marwah - safa;
        float t = Vector2.Dot(p - safa, axis) / axis.LengthSquared();
        float lateral = MathF.Abs(Vector2.Dot(p - safa, Vector2.Normalize(new Vector2(-axis.Y, axis.X))));
        if (!_saiStarted)
        {
            if (t < 0.04f && lateral < 16)
            {
                _saiStarted = true;
                _saiAtSafa = true;
                CharacterMotor.PlayEmote(ref pb, Emotes.Pray, 3f);
                s.PlaySound(SoundIds.ManasikDoa, null, 0.76f);
                s.Bubbles.Show(s.Player, ManasikContent.SafaAyat.Transliteration, s.Time, 5f, s.Options.PlayerName);
                s.ShowToast(_id ? "Di Shafa: menghadap Ka'bah, berdoa, lalu berjalan ke Marwah." : "At Safa: face the Kaaba, make doa, then walk to Marwah.");
            }
            return;
        }
        if (_autoWalk)
        {
            var goal = _saiAtSafa ? marwah : safa;
            AutoWalk(s, ref pt, ref pb, Vector2.Normalize(goal - p));
        }
        bool inGreen = t > ManasikScenes.MilAkhdarFrom && t < ManasikScenes.MilAkhdarTo && lateral < 14;
        if (inGreen && !_p.Female && (_frame % 300) == 0) s.ShowToast(T(ManasikContent.Tips.MilAkhdar));
        bool reached = _saiAtSafa ? t > 0.965f : t < 0.035f;
        if (reached && lateral < 16)
        {
            _saiAtSafa = !_saiAtSafa;
            _saiTrips++;
            _p.Score += 10;
            s.Quests.Advance(Quest, 1, onlyStage: _p.Step);
            CharacterMotor.PlayEmote(ref pb, Emotes.Pray, 2.5f);
            string hill = _saiAtSafa ? (_id ? "Shafa" : "Safa") : "Marwah";
            s.ShowToast(_id ? $"Perjalanan {_saiTrips} dari 7 selesai di {hill}" : $"Trip {_saiTrips} of 7 done at {hill}");
            if (_saiTrips < 7) s.PlaySound(SoundIds.ManasikLap, null, 0.72f, 0.96f + _saiTrips * 0.025f);
            if (_saiTrips >= 7)
            {
                _autoWalk = false;
                s.PlaySound(SoundIds.ManasikComplete, null, 0.86f);
                Journal(s, T(step.Title));
                CompleteStep(s, _id ? "Sa'i selesai di Marwah. Alhamdulillah!" : "Sa'i complete at Marwah. Alhamdulillah!");
            }
        }
    }

    // ---------------------------------------------------------------- shalat behind the Maqam
    private Vector2 MaqamPrayerSpot => ManasikScenes.MaqamIbrahim + Vector2.Normalize(ManasikScenes.MaqamIbrahim) * 5;

    private void UpdateShalat(GameSession s, float dt, ref CharacterBody pb, Vector2 p)
    {
        float d = Vector2.Distance(p, MaqamPrayerSpot);
        bool still = new Vector2(pb.Velocity.X, pb.Velocity.Z).Length() < 0.3f;
        if (d < 7 && still)
        {
            _prayTimer += dt;
            if (pb.EmoteTimer <= 0.2f) CharacterMotor.PlayEmote(ref pb, Emotes.Pray, 2.5f);
            if (_prayTimer > 6)
            {
                _prayTimer = 0;
                _p.Score += 10;
                s.PlaySound(SoundIds.ManasikDoa, null, 0.80f);
                CompleteStep(s, _id ? "Shalat sunnah tawaf 2 rakaat selesai. (Bila padat, boleh shalat di mana saja di masjid.)" : "The 2 rakat of tawaf are done. (If crowded, you may pray anywhere in the mosque.)");
            }
        }
        else _prayTimer = 0;
    }

    // ---------------------------------------------------------------- wukuf
    private double Maghrib => _prayers.Length > 4 ? _prayers[(int)Prayer.Maghrib] : 18.7;

    public float WukufProgress(GameSession s) => _p.Current?.Kind == RiteKind.Wukuf
        ? MathX.Clamp01((float)((s.Env.TimeOfDay - 12.3) / (Maghrib - 12.3)))
        : 0;

    private void UpdateWukuf(GameSession s, float dt)
    {
        if (s.Env.TimeOfDay >= Maghrib && _doaCount >= 1)
        {
            _p.Score += 30;
            s.PlaySound(SoundIds.ManasikComplete, null, 0.85f);
            Journal(s, T(_p.Current!.Title));
            CompleteStep(s, _id ? "Matahari terbenam: wukuf selesai. Semoga doa-doa diijabah. Bersiap ke Muzdalifah." : "Sunset: wukuf is complete. May your prayers be answered. Get ready for Muzdalifah.");
        }
        else if (s.Env.TimeOfDay >= Maghrib && _doaCount < 1 && _frame % 600 == 0)
            s.ShowToast(_id ? "Sebelum berangkat, sempatkan berdoa di tikar doa." : "Before leaving, make doa at the prayer mat.");
    }

    // ---------------------------------------------------------------- jamarat
    private (Vector2 Pos, string Name)[] JamratOrder(RiteStep step) => step.Kind == RiteKind.Lontar
        ? [(ManasikScenes.JumrahAqabah, "Aqabah")]
        : [(ManasikScenes.JumrahUla, "Ula"), (ManasikScenes.JumrahWustha, "Wustha"), (ManasikScenes.JumrahAqabah, "Aqabah")];

    private void TryThrow(GameSession s, ref CharacterBody pb, Vector3 pp, RiteStep step)
    {
        var order = JamratOrder(step);
        var (target, name) = order[Math.Min(_jamrahIndex, order.Length - 1)];
        // distance to the 26 m wall
        var axis = new Vector2(MathF.Cos(ManasikScenes.JamaratYaw), -MathF.Sin(ManasikScenes.JamaratYaw));
        var rel = new Vector2(pp.X, pp.Z) - target;
        float along = Math.Clamp(Vector2.Dot(rel, axis), -13, 13);
        var nearest = target + axis * along;
        float dist = Vector2.Distance(new Vector2(pp.X, pp.Z), nearest);
        if (dist > 16)
        {
            var other = order.Concat(JamratOrder(new RiteStep(Station.Mina, RiteKind.Tasyrik, default, 0))).FirstOrDefault(o => Vector2.Distance(o.Pos, new Vector2(pp.X, pp.Z)) < 22);
            s.ShowToast(other.Name is { } wrong && wrong != name
                ? (_id ? $"Ini Jumrah {wrong}. Sekarang giliran Jumrah {name}." : $"This is Jumrah {wrong}. Now it's Jumrah {name}'s turn.")
                : (_id ? $"Dekati Jumrah {name} untuk melontar (klik kiri)." : $"Get closer to Jumrah {name} to throw (left click)."));
            return;
        }
        if (!s.Inventory.Take("kerikil"))
        {
            s.ShowToast(_id ? "Kerikil habis! Ambil kerikil cadangan dari pembimbing." : "Out of pebbles! Get spare pebbles from your guide.");
            return;
        }
        _p.Pebbles = s.Inventory.Count("kerikil");
        CharacterMotor.PlayEmote(ref pb, Emotes.Istilam, 1.2f);
        s.Bubbles.Show(s.Player, ManasikContent.Lontar.Transliteration, s.Time, 1.4f, s.Options.PlayerName);
        var from = pp + new Vector3(0, 1.7f, 0);
        var to = new Vector3(nearest.X, s.Terrain.HeightAt(nearest.X, nearest.Y) + 1.0f, nearest.Y) + new Vector3(s.Rng.Range(-1.2f, 1.2f), 0, s.Rng.Range(-1.2f, 1.2f));
        s.PlaySound(SoundIds.ManasikThrow, from, 0.78f, 0.92f + s.Rng.Range(0f, 0.16f));
        var e = s.SpawnPrefab("kerikil", from);
        if (s.World.IsAlive(e))
        {
            s.World.Get<Transform>(e).Scale = new Vector3(0.26f);
            _pebblesInFlight.Add((e, from, to, 0));
        }
        _throws++;
        int perJamrah = _throws - _jamrahIndex * 7;
        s.Quests.Advance(Quest, 1, onlyStage: _p.Step);
        if (perJamrah >= 7)
        {
            _p.Score += 15;
            if (step.Kind == RiteKind.Tasyrik && _jamrahIndex < 2)
            {
                _jamrahIndex++;
                s.PlaySound(SoundIds.ManasikDoa, null, 0.78f);
                CharacterMotor.PlayEmote(ref pb, Emotes.Pray, 4f);
                s.ShowToast(_id ? $"Jumrah {name} selesai. Berdoa menghadap kiblat, lalu ke Jumrah {order[_jamrahIndex].Name}." : $"Jumrah {name} done. Make doa facing the qibla, then go to Jumrah {order[_jamrahIndex].Name}.");
            }
            else
            {
                s.PlaySound(SoundIds.ManasikComplete, null, 0.85f);
                Journal(s, T(step.Title));
                CompleteStep(s, step.Kind == RiteKind.Lontar
                    ? (_id ? "Lontar Jumrah Aqabah selesai. Berikutnya tahallul awal." : "Jumrah Aqabah done. Next: the first tahallul.")
                    : (_id ? "Lontar hari tasyrik selesai. Hari ke-12 dilakukan dengan cara yang sama (disimulasikan), lalu nafar awal." : "Tashriq stoning done. Day 12 is done the same way (simulated), then the early departure."));
            }
        }
    }

    private void UpdatePebbles(GameSession s, float dt)
    {
        for (int i = _pebblesInFlight.Count - 1; i >= 0; i--)
        {
            var (e, from, to, t) = _pebblesInFlight[i];
            t += dt * 2.2f;
            if (!s.World.IsAlive(e)) { _pebblesInFlight.RemoveAt(i); continue; }
            var p = Vector3.Lerp(from, to, t) + new Vector3(0, MathF.Sin(t * MathF.PI) * 2.2f, 0);
            s.World.Get<Transform>(e).Position = p;
            if (t >= 1)
            {
                s.PlaySound(SoundIds.ManasikPebbleHit, to, 0.86f, 0.92f + s.Rng.Range(0f, 0.18f));
                s.World.Destroy(e);
                _pebblesInFlight.RemoveAt(i);
            }
            else _pebblesInFlight[i] = (e, from, to, t);
        }
    }

    // ---------------------------------------------------------------- npcs
    private void UpdateNpcs(GameSession s, float dt, Vector3 pp)
    {
        foreach (var e in new[] { _ustaz, _petugas, _mbah })
        {
            if (!s.World.IsAlive(e)) continue;
            ref var b = ref s.World.Get<CharacterBody>(e);
            ref var t = ref s.World.Get<Transform>(e);
            float d = MathX.DistanceXZ(t.Position, pp);
            var input = default(InputState);
            if (e == _mbah && _mbahFollowing && d > 2.4f)
            {
                input.Move = new Vector2(0, 1);
                input.CameraYaw = MathX.YawTowards(t.Position, pp);
            }
            else if (e == _ustaz && d > 9 && _p.Current?.Kind is not (RiteKind.Tawaf or RiteKind.Sai) && !s.Dialogue.Open)
            {
                // the guide stays with the group
                input.Move = new Vector2(0, d > 16 ? 1 : 0.7f);
                input.Sprint = d > 24;
                input.CameraYaw = MathX.YawTowards(t.Position, pp);
            }
            else if (d < 6) b.Yaw = MathX.LerpAngle(b.Yaw, MathX.YawTowards(t.Position, pp), dt * 3);
            CharacterMotor.Step(ref t, ref b, input, dt, s.Terrain, s.Collision, e == _mbah ? 0.75f : 1f);
        }
        if (s.World.IsAlive(_mbah) && !_mbahHelped)
        {
            if (!_mbahFollowing && s.Rng.Chance(dt * 0.08f)) s.Bubbles.Show(_mbah, _id ? "Rombongan saya di mana ya, Nak?" : "Where is my group, dear?", s.Time, 3, "Mbah Sumi");
            if (_mbahFollowing && s.World.IsAlive(_petugas) && MathX.DistanceXZ(s.World.Get<Transform>(_mbah).Position, s.World.Get<Transform>(_petugas).Position) < 5)
            {
                _mbahHelped = true;
                _mbahFollowing = false;
                _p.Score += 25;
                s.PlaySound(SoundIds.ManasikComplete, null, 0.85f);
                s.Bubbles.Show(_petugas, _id ? "Terima kasih! Mbah Sumi aman bersama kami, rombongannya sudah dihubungi." : "Thank you! Mbah Sumi is safe with us; her group has been contacted.", s.Time, 5, "Bu Ratna");
                s.ShowToast(_id ? "Kamu membantu jamaah lansia kembali ke rombongan (+25)" : "You helped an elderly pilgrim back to her group (+25)");
                Journal(s, _id ? "Membantu Mbah Sumi kembali ke rombongan" : "Helped Mbah Sumi back to her group");
            }
        }
    }

    // ---------------------------------------------------------------- adzan & prayer
    private void UpdateAdzan(GameSession s, float dt, in CharacterBody pb)
    {
        float hour = s.Env.TimeOfDay;
        if (_prayers.Length > 0 && _lastHour >= 0 && hour > _lastHour)
            foreach (var pr in new[] { Prayer.Fajr, Prayer.Dhuhr, Prayer.Asr, Prayer.Maghrib, Prayer.Isha })
            {
                double at = _prayers[(int)pr];
                if (_lastHour < at && hour >= at)
                {
                    _adzanTimer = 22;
                    _adzanStill = 0;
                    _adzanPrayer = pr;
                    s.PlaySound(SoundIds.ManasikAdzan, null, 0.82f);
                    s.ShowToast((_id ? $"Adzan {PrayerName(pr)} berkumandang · " : $"Adhan for {PrayerName(pr)} · ") + T(ManasikContent.Tips.Adzan));
                }
            }
        _lastHour = hour;
        if (_adzanTimer <= 0) return;
        _adzanTimer -= dt;
        bool still = new Vector2(pb.Velocity.X, pb.Velocity.Z).Length() < 0.3f;
        _adzanStill = still ? _adzanStill + dt : 0;
        if (_adzanStill > 4)
        {
            _adzanTimer = 0;
            _p.PrayersJoined++;
            _p.Score += 10;
            ref var b = ref s.World.Get<CharacterBody>(s.Player);
            CharacterMotor.PlayEmote(ref b, Emotes.Pray, 4);
            s.PlaySound(SoundIds.ManasikDoa, null, 0.74f);
            s.ShowToast(_id ? $"Shalat {PrayerName(_adzanPrayer)} berjamaah (+10)" : $"Joined the {PrayerName(_adzanPrayer)} congregation (+10)");
        }
    }

    private string PrayerName(Prayer p) => p switch
    {
        Prayer.Fajr => _id ? "Subuh" : "Fajr", Prayer.Dhuhr => _id ? "Dzuhur" : "Dhuhr", Prayer.Asr => _id ? "Ashar" : "Asr",
        Prayer.Maghrib => "Maghrib", Prayer.Isha => _id ? "Isya" : "Isha", _ => "",
    };

    // ---------------------------------------------------------------- heat, hydration, stamina
    private void UpdateHealth(GameSession s, float dt, ref Transform pt, ref CharacterBody pb)
    {
        var p = new Vector2(pt.Position.X, pt.Position.Z);
        _shaded = s.Env.Daylight < 0.25f || UnderRoof(s, p) || NearPrefab(s, p, "tenda_arafah", 5.5f) || NearPrefab(s, p, "tenda_mina", 4.5f);
        _misted = NearPrefab(s, p, "kipas_misting", 6.5f);
        float speed = new Vector2(pb.Velocity.X, pb.Velocity.Z).Length();
        bool running = speed > pb.WalkSpeed * 1.2f;
        float feels = _weather.FeelsLikeC;
        bool umbrella = s.Inventory.Has("payung") && !_shaded;
        float sun = _shaded ? 0 : MathX.Clamp01(s.Env.Daylight * 1.3f);
        float gain = MathF.Max(0, feels - 31) / 14f * sun * (umbrella ? 0.45f : 1) * (running ? 1.6f : 1);
        _p.Heat = MathX.Clamp01(_p.Heat + (gain * 0.006f - (_shaded ? 0.012f : 0.002f) - (_misted ? 0.03f : 0)) * dt);
        _p.Hydration = MathX.Clamp01(_p.Hydration - (0.0011f + _p.Heat * 0.0022f + MathF.Max(0, feels - 30) * 0.00005f + (running ? 0.0012f : 0)) * dt);
        _p.Stamina = MathX.Clamp01(_p.Stamina + (running ? -0.05f : speed > 0.3f ? 0.02f : 0.05f) * dt * (_p.Hydration < 0.25f ? 0.5f : 1));
        pb.RunSpeed = _p.Stamina < 0.05f ? pb.WalkSpeed : 5.2f;

        if (_faintTimer > 0)
        {
            _faintTimer -= dt;
            s.ScreenFade = MathX.Clamp01(_faintTimer > 2 ? (4 - _faintTimer) / 2 : _faintTimer / 2);
            if (_faintTimer < 2 && _p.Hydration < 0.5f)
            {
                _p.Hydration = 0.65f; _p.Heat = 0.25f; _p.Stamina = 0.8f;
                var safe = s.Places.TryGetValue("rombongan", out var r) ? r : s.SpawnPoint;
                pt.Position = s.Terrain.Snap(s.Nav.NearestWalkable(safe + new Vector3(2, 0, 2)));
                s.ShowToast(_id ? "Kamu kelelahan dan dibantu petugas kesehatan. Minum, berteduh, dan istirahat dulu ya." : "You were exhausted and helped by medics. Drink, find shade and rest first.");
            }
            if (_faintTimer <= 0) s.ScreenFade = 0;
            return;
        }
        if (_p.Hydration <= 0.001f || _p.Heat >= 0.999f)
        {
            _faintTimer = 4;
            _p.Faints++;
            _p.Score = Math.Max(0, _p.Score - 10);
            _autoWalk = false;
            s.ShakeRequest = 0.5f;
            s.PlaySound(SoundIds.ManasikHeatWarn, null, 0.82f);
        }
        else if ((_p.Hydration < 0.25f || _p.Heat > 0.75f) && _frame % 900 == 0)
        {
            s.PlaySound(SoundIds.ManasikHeatWarn, null, 0.60f);
            s.ShowToast(T(ManasikContent.Tips.Heat));
        }
    }

    private static bool UnderRoof(GameSession s, Vector2 p)
    {
        foreach (var b in s.Terrain.Buildings)
        {
            if (b.MinHeight < 2.5f || b.Ring.Length < 6) continue;
            if (Akamsi.Engine.World.Terrain.PointInRing(b.Ring, p.X, p.Y)) return true;
        }
        return false;
    }

    private static bool NearPrefab(GameSession s, Vector2 p, string prefab, float radius)
    {
        int idx = PrefabCatalog.IndexOf(prefab);
        bool near = false;
        s.World.Query<Transform, Renderable>((Entity e, ref Transform t, ref Renderable r) =>
        {
            if (!near && r.PrefabIndex == idx && MathF.Abs(t.Position.X - p.X) < radius && MathF.Abs(t.Position.Z - p.Y) < radius) near = true;
        });
        return near;
    }

    // ---------------------------------------------------------------- objective marker & map
    private Vector3? ObjectiveTarget(GameSession s, RiteStep step, Vector2 p)
    {
        Vector3 V(Vector2 v) => new(v.X, 0, v.Y);
        Vector3? Place(string key) => s.Places.TryGetValue(key, out var v) ? v : null;
        return step.Kind switch
        {
            RiteKind.Ihram => Place("ganti"),
            RiteKind.Niat => s.World.IsAlive(_ustaz) ? s.World.Get<Transform>(_ustaz).Position : null,
            RiteKind.Board => Place("bus"),
            RiteKind.Tawaf => _tawafStarted ? null : V(ManasikScenes.TawafLine - Vector2.Normalize(ManasikScenes.TawafLine) * 6),
            RiteKind.Shalat => V(MaqamPrayerSpot),
            RiteKind.Zamzam => NearestPrefab(s, "dispenser_zamzam", p),
            RiteKind.Sai => V(!_saiStarted || !_saiAtSafa ? ManasikScenes.Safa + Vector2.Normalize(ManasikScenes.Marwah - ManasikScenes.Safa) * 3 : ManasikScenes.Marwah - Vector2.Normalize(ManasikScenes.Marwah - ManasikScenes.Safa) * 3),
            RiteKind.Tahallul => Place("cukur"),
            RiteKind.Wukuf or RiteKind.Mabit => Place("tikar"),
            RiteKind.Pebbles => NearestCollectible(s, p),
            RiteKind.Lontar or RiteKind.Tasyrik => V(JamratOrder(step)[Math.Min(_jamrahIndex, JamratOrder(step).Length - 1)].Pos),
            _ => null,
        };
    }

    private static Vector3? NearestPrefab(GameSession s, string prefab, Vector2 p)
    {
        int idx = PrefabCatalog.IndexOf(prefab);
        Vector3? best = null;
        float bd = float.MaxValue;
        s.World.Query<Transform, Renderable>((Entity e, ref Transform t, ref Renderable r) =>
        {
            if (r.PrefabIndex != idx) return;
            float d = Vector2.DistanceSquared(new Vector2(t.Position.X, t.Position.Z), p);
            if (d < bd) { bd = d; best = t.Position; }
        });
        return best;
    }

    private static Vector3? NearestCollectible(GameSession s, Vector2 p)
    {
        Vector3? best = null;
        float bd = float.MaxValue;
        s.World.Query<Transform, Collectible>((Entity e, ref Transform t, ref Collectible c) =>
        {
            if (c.Collected) return;
            float d = Vector2.DistanceSquared(new Vector2(t.Position.X, t.Position.Z), p);
            if (d < bd) { bd = d; best = t.Position; }
        });
        return best;
    }

    private void UpdateMarker(GameSession s, RiteStep step, Vector2 p)
    {
        if (!s.World.IsAlive(_marker)) return;
        var target = ObjectiveTarget(s, step, p);
        ref var r = ref s.World.Get<Renderable>(_marker);
        r.Hidden = target is null || step.Kind is RiteKind.Niat;
        if (target is { } tp) s.World.Get<Transform>(_marker).Position = s.Terrain.Snap(tp);
    }

    public HudMap? Map(GameSession s)
    {
        _map.Markers.Clear();
        bool image = _live?.Map is not null;
        _map.Png = _live?.Map?.Png;
        _map.WorldToUv = image ? new Func<Vector3, Vector2>(_live!.WorldToUv) : null;
        _map.ViewRadius = _station == Station.Haram ? 150 : 220;
        _map.Attribution = image ? (_live!.Map!.Attribution == "Google Maps" ? "Map data © Google" : _live.Map.Attribution) : "© OpenStreetMap contributors";
        if (_p.Current is { } step && s.World.IsAlive(s.Player))
        {
            var pp = s.World.Get<Transform>(s.Player).Position;
            if (ObjectiveTarget(s, step, new Vector2(pp.X, pp.Z)) is { } t) _map.Markers.Add(new HudMapMarker(t, _id ? "Tujuan" : "Goal", MeterTone.Warning));
        }
        if (s.Places.TryGetValue("rombongan", out var flag)) _map.Markers.Add(new HudMapMarker(flag, "", MeterTone.Good));
        if (_station == Station.Haram) _map.Markers.Add(new HudMapMarker(Vector3.Zero, "", MeterTone.Neutral));
        if (s.World.IsAlive(_mbah) && !_mbahHelped && !_mbahFollowing) _map.Markers.Add(new HudMapMarker(s.World.Get<Transform>(_mbah).Position, "", MeterTone.Danger));
        return _map;
    }

    // ================================================================== interaction
    public bool OnInteract(GameSession s, Entity actor, Entity target)
    {
        if (actor != s.Player) return false;
        var step = _p.Current;
        if (target == _ustaz) { TalkUstaz(s, step); return true; }
        if (target == _petugas) { TalkPetugas(s); return true; }
        if (target == _mbah && !_mbahHelped)
        {
            s.Dialogue.Begin(_mbah, "Mbah Sumi", _id ? "Jamaah Lansia" : "Elderly Pilgrim", false);
            s.Dialogue.Say(_id ? "Nak, Mbah terpisah dari rombongan. Gelang Mbah ini, ada nomor kloternya." : "Dear, I've lost my group. Here's my bracelet with my flight group number.");
            s.Dialogue.Say(T(ManasikContent.Tips.Lost));
            s.Dialogue.Say(_id ? "Antar Mbah Sumi ke Bu Ratna, petugas PPIH di dekat bendera rombongan." : "Take Mbah Sumi to Bu Ratna, the PPIH officer by the group flag.");
            _mbahFollowing = true;
            return true;
        }
        if (!s.World.TryGet<SceneId>(target, out var sid) || s.Scene.Find(sid.Value) is not { } obj) return false;
        if (obj.Properties.GetValueOrDefault("place") == "bus" && step?.Kind == RiteKind.Board)
        {
            s.PlaySound(SoundIds.ManasikBus, null, 0.82f);
            Journal(s, T(step.Title));
            _p.Pebbles = s.Inventory.Count("kerikil");
            _p.Umbrella = s.Inventory.Has("payung");
            _p.Step++;
            s.TravelTo = new ManasikMode(_p.Clone());
            return true;
        }
        switch (obj.Prefab)
        {
            case "dispenser_zamzam":
                _p.Hydration = MathX.Clamp01(_p.Hydration + 0.45f);
                _p.Heat = MathX.Clamp01(_p.Heat - 0.1f);
                s.PlaySound(SoundIds.ManasikZamzam, s.World.Get<Transform>(target).Position, 0.84f);
                var zam = _station == Station.Haram;
                s.Dialogue.Begin(target, zam ? (_id ? "Air Zamzam" : "Zamzam Water") : (_id ? "Air Minum" : "Drinking Water"), "", false);
                if (zam)
                {
                    s.Dialogue.Say(_id ? "Kamu minum air zamzam sambil menghadap kiblat, dengan tangan kanan, dan berdoa:" : "You drink zamzam facing the qibla, with your right hand, and pray:");
                    s.Dialogue.Say($"\"{ManasikContent.Zamzam.Transliteration}\"  ·  {T(ManasikContent.Zamzam.Meaning)}");
                    if (step?.Kind == RiteKind.Zamzam) { _p.Score += 5; CompleteStep(s, null); }
                }
                else s.Dialogue.Say(_id ? "Segar! Minum sedikit-sedikit tapi sering, jangan tunggu haus." : "Refreshing! Sip little and often; don't wait until you're thirsty.");
                return true;
            case "tempat_wudhu" when step?.Kind == RiteKind.Ihram:
                _restTimer = 2.5f;
                _restTarget = new Vector3(s.Env.TimeOfDay + 0.4f, 0, 0);
                _p.InIhram = true;
                s.PlaySound(SoundIds.ManasikWudhu, s.World.Get<Transform>(target).Position, 0.85f);
                DressPlayer(s);
                DressTeam(s);
                s.Dialogue.Begin(target, _id ? "Ruang Ganti" : "Changing Room", "", false);
                s.Dialogue.Say(_id ? "Kamu mandi sunnah, memakai pakaian ihram, lalu shalat sunnah 2 rakaat." : "You take the sunnah bath, put on ihram and pray 2 sunnah rakat.");
                s.Dialogue.Say(T(ManasikContent.Tips.Larangan));
                Journal(s, T(step.Title));
                CompleteStep(s, null);
                return true;
            case "bus_jamaah":
                s.ShowToast(_id ? "Selesaikan dulu manasik di sini sebelum naik bus." : "Finish the rites here before boarding the bus.");
                return true;
            case "kios_cukur" when step?.Kind == RiteKind.Tahallul:
                s.Dialogue.Begin(target, _id ? "Tahallul" : "Tahallul", "", false);
                s.Dialogue.Choice("tahallul", _id ? "Bagaimana kamu bertahallul?" : "How will you do tahallul?",
                    _p.Female
                        ? (_id ? ["Potong ujung rambut kira-kira 3 cm"] : ["Trim about 3 cm from the ends"])
                        : (_id ? ["Cukur gundul (lebih utama)", "Potong sebagian rambut"] : ["Shave the head (preferred)", "Trim some hair"]), DialogueOwner.Mode);
                return true;
            case "kios_cukur":
                s.ShowToast(_id ? "Tahallul dilakukan setelah sa'i (umrah) atau setelah lontar Aqabah (haji)." : "Tahallul comes after sa'i (umrah) or after stoning Aqabah (hajj).");
                return true;
            case "tikar":
                s.PlaySound(SoundIds.ManasikDoa, null, 0.76f);
                if (step?.Kind == RiteKind.Mabit)
                {
                    s.Dialogue.Begin(target, _id ? "Mabit di Muzdalifah" : "Night at Muzdalifah", "", false);
                    s.Dialogue.Say(_id ? "Shalat Maghrib dan Isya dijamak takhir bersama rombongan, lalu beristirahat di bawah langit Muzdalifah." : "You pray Maghrib and Isha combined with your group, then rest under the Muzdalifah sky.");
                    _restTimer = 2.5f;
                    _restTarget = new Vector3(1.5f, 0, 0);
                    Journal(s, T(step.Title));
                    CompleteStep(s, _id ? "Lewat tengah malam: rombongan bersiap ke Mina." : "Past midnight: the group gets ready for Mina.");
                    return true;
                }
                {
                    ref var pb = ref s.World.Get<CharacterBody>(s.Player);
                    CharacterMotor.PlayEmote(ref pb, Emotes.Pray, 6);
                    _doaCount++;
                    _p.Score += 5;
                    var doa = step?.Kind == RiteKind.Wukuf ? ManasikContent.Arafah : ManasikContent.RabbanaAtina;
                    s.Dialogue.Begin(target, _id ? "Berdoa" : "Doa", "", false);
                    s.Dialogue.Say($"\"{doa.Transliteration}\"");
                    s.Dialogue.Say(T(doa.Meaning));
                    if (step?.Kind == RiteKind.Wukuf)
                    {
                        s.Dialogue.Say(_id ? "Kamu berdzikir dan berdoa lama di bawah tenda. Waktu terasa berlalu..." : "You make dhikr and doa for a long while under the tent. Time passes...");
                        _restTimer = 2.5f;
                        _restTarget = new Vector3(MathF.Min((float)Maghrib + 0.05f, s.Env.TimeOfDay + 1.5f), 0, 0);
                    }
                    return true;
                }
            case "papan_info" when obj.Properties.GetValueOrDefault("place") == "bus":
                s.ShowToast(_id ? "Selesaikan dulu manasik di sini sebelum menuju terminal bus." : "Finish the rites here before heading to the bus terminal.");
                return true;
            case "papan_info" or "tugu_miqat":
                ShowInfoBoard(s, target, obj);
                return true;
        }
        return false;
    }

    private void TalkUstaz(GameSession s, RiteStep? step)
    {
        s.Dialogue.Begin(_ustaz, "Ustaz Hasan", _id ? "Pembimbing Ibadah (KBIHU)" : "Religious Guide (KBIHU)", false);
        if (_p.Scenario == ManasikScenario.None) { OpenChooser(s); return; }
        if (_p.Finished) { Summary(s); return; }
        if (step?.Kind == RiteKind.Niat)
        {
            s.Dialogue.Say(_id ? "Sekarang kita berniat. Ucapkan niat yang benar untuk ibadah kita:" : "Now we make the intention. Say the correct intention for our worship:");
            var options = new[] { ManasikContent.NiatUmrah.Transliteration, ManasikContent.NiatHaji.Transliteration, ManasikContent.Lontar.Transliteration };
            s.Dialogue.Choice("niat", "", options, DialogueOwner.Mode);
            return;
        }
        if (step?.Kind == RiteKind.Wukuf)
        {
            s.Dialogue.Say(_id ? "Khutbah wukuf: Hari ini hari Arafah, hari terbaik untuk berdoa. Mintalah ampunan untuk diri, orang tua, dan seluruh umat."
                               : "Wukuf sermon: today is the day of Arafah, the best day for doa. Ask forgiveness for yourself, your parents and everyone.");
            s.Dialogue.Say(T(ManasikContent.Tips.JabalRahmah));
            s.Dialogue.Say(_id ? "Pergilah ke tikar doa di depan tenda untuk berdoa." : "Go to the prayer mat in front of the tents to make doa.");
            return;
        }
        if (step?.Kind is RiteKind.Lontar or RiteKind.Tasyrik && s.Inventory.Count("kerikil") < 7)
        {
            s.Inventory.Add("kerikil", 7);
            _p.Pebbles = s.Inventory.Count("kerikil");
            s.Dialogue.Say(_id ? "Ini kerikil cadangan dari rombongan, 7 butir. Lempar satu per satu ya." : "Here are 7 spare pebbles from the group. Throw them one at a time.");
            return;
        }
        // otherwise: a short quiz
        var q = ManasikContent.Quiz[_quizIndex % ManasikContent.Quiz.Length];
        s.Dialogue.Say(_id ? "Mari uji pemahaman manasik kita." : "Let's check our manasik knowledge.");
        s.Dialogue.Choice("quiz", T(q.Question), [.. q.Options.Select(T)], DialogueOwner.Mode);
    }

    private void TalkPetugas(GameSession s)
    {
        s.Dialogue.Begin(_petugas, "Bu Ratna", _id ? "Petugas PPIH" : "PPIH Hajj Officer", false);
        if (_mbahFollowing) { s.Dialogue.Say(_id ? "Mbah Sumi! Alhamdulillah ketemu. Biar kami antar ke rombongannya." : "Mbah Sumi! Thank God. We'll take her to her group."); return; }
        if (!s.Inventory.Has("payung") && _station is Station.Arafah or Station.Mina or Station.Haram)
        {
            s.Inventory.Add("payung");
            _p.Umbrella = true;
            s.Dialogue.Say(_id ? "Ini payung untuk Bapak/Ibu. Payung mengurangi panas matahari langsung, terutama siang hari." : "Here's an umbrella. It cuts direct sun, especially at midday.");
        }
        s.Dialogue.Say(string.Format(_id ? "Suhu sekarang {0:0}°C, terasa {1:0}°C. {2}" : "It's {0:0}°C now, feels like {1:0}°C. {2}", _weather.TempC, _weather.FeelsLikeC,
            _weather.HeatLevel >= 2 ? T(ManasikContent.Tips.Heat) : (_id ? "Tetap minum teratur, ya." : "Keep drinking regularly.")));
        s.Dialogue.Say(T(ManasikContent.Tips.Lost));
    }

    private void ShowInfoBoard(GameSession s, Entity target, SceneObject obj)
    {
        s.Dialogue.Begin(target, obj.Name, _id ? "Papan Informasi" : "Information Board", false);
        string text = obj.Name switch
        {
            var n when n.StartsWith("Tugu Miqat") => _id ? "Dzulhulaifah (Bir Ali), ±450 km dari Makkah: miqat jamaah dari arah Madinah. Di sini jamaah mulai berihram." : "Dhul Hulayfah (Bir Ali), about 450 km from Makkah: the miqat for pilgrims coming from Madinah. Pilgrims enter ihram here.",
            var n when n.StartsWith("Garis Mulai Tawaf") => T(ManasikContent.Tips.Tawaf),
            var n when n.StartsWith("Mulai Sa'i") => T(ManasikContent.Tips.Sai),
            "Jabal Rahmah" => T(ManasikContent.Tips.JabalRahmah),
            "Batas Arafah" => _id ? "Pastikan berada di dalam batas Arafah saat wukuf. Area di luar batas (seperti sebagian Masjid Namirah) tidak termasuk Arafah." : "Make sure you're inside the boundary of Arafah during wukuf. Areas outside it (like part of Masjid Namirah) are not Arafah.",
            var n when n.StartsWith("Muzdalifah") => T(ManasikContent.Tips.Muzdalifah),
            "Arah Jamarat" => T(ManasikContent.Tips.Jumrah),
            _ => ManasikContent.Disclaimer.ToString(),
        };
        s.Dialogue.Say(text);
    }

    public void OnChoice(GameSession s, string choiceId, int index)
    {
        switch (choiceId)
        {
            case "gender":
                _p.Female = index == 1;
                DressPlayer(s);
                s.Dialogue.Choice("program", _id ? "Program apa yang ingin dilatih?" : "Which programme would you like to practise?",
                    _id ? ["Umrah (mulai dari miqat)", "Haji Tamattu' (Arafah, Muzdalifah, Mina, Makkah)", "Latihan tawaf & sa'i saja"]
                        : ["Umrah (from the miqat)", "Hajj Tamattu' (Arafah, Muzdalifah, Mina, Makkah)", "Tawaf & sa'i practice only"], DialogueOwner.Mode);
                break;
            case "program":
                s.Dialogue.Close();
                ChooseProgram(s, index == 1 ? ManasikScenario.Haji : ManasikScenario.Umrah, _p.Female, practiceAtHaram: index == 2);
                break;
            case "niat":
            {
                var correct = _p.Scenario == ManasikScenario.Haji ? 1 : 0;
                if (index == correct)
                {
                    var talbiyah = ManasikContent.Talbiyah;
                    s.Dialogue.Say(_id ? "Benar. Mulai sekarang kita berihram dan memperbanyak talbiyah:" : "Correct. From now on we're in ihram and recite the talbiyah often:");
                    s.Dialogue.Say($"\"{talbiyah.Transliteration}\"");
                    s.Dialogue.Say(T(talbiyah.Meaning));
                    _p.InIhram = true;
                    DressPlayer(s);
                    _p.Score += 10;
                    _p.QuizAsked++; _p.QuizCorrect++;
                    s.PlaySound(SoundIds.ManasikTalbiyah, null, 0.84f);
                    s.Bubbles.Show(s.Player, "Labbaik Allahumma labbaik...", s.Time, 4, s.Options.PlayerName);
                    Journal(s, T(_p.Current!.Title));
                    CompleteStep(s, null);
                }
                else
                {
                    _p.QuizAsked++;
                    s.Dialogue.Say(_id ? "Belum tepat. Coba ingat lagi: kita sedang melaksanakan " + (correct == 0 ? "umrah." : "haji.") : "Not quite. Remember: we're performing " + (correct == 0 ? "umrah." : "hajj."));
                    s.Dialogue.Choice("niat", "", [ManasikContent.NiatUmrah.Transliteration, ManasikContent.NiatHaji.Transliteration, ManasikContent.Lontar.Transliteration], DialogueOwner.Mode);
                }
                break;
            }
            case "quiz":
            {
                var q = ManasikContent.Quiz[_quizIndex % ManasikContent.Quiz.Length];
                _quizIndex++;
                _p.QuizAsked++;
                if (index == q.Correct) { _p.QuizCorrect++; _p.Score += 5; s.Dialogue.Say((_id ? "Tepat! " : "Correct! ") + T(q.Explanation)); }
                else s.Dialogue.Say((_id ? "Kurang tepat. " : "Not quite. ") + T(q.Explanation));
                break;
            }
            case "tahallul":
            {
                bool shave = !_p.Female && index == 0;
                _p.Bald = shave;
                _p.InIhram = false;
                s.PlaySound(SoundIds.ManasikTahallul, null, 0.85f);
                ref var a = ref s.World.Get<Appearance>(s.Player);
                Dress(ref a, _p.Female, ihram: !_p.Female, bald: shave, idhtiba: false);
                if (!_p.Female && !shave) a.HairStyle = HairStyle.Short;
                s.Dialogue.Say(shave
                    ? (_id ? "Rambut dicukur habis. Rasulullah mendoakan yang bercukur tiga kali." : "Head shaved. The Prophet prayed three times for those who shave.")
                    : (_id ? "Rambut dipotong sebagian. Alhamdulillah." : "Hair trimmed. Alhamdulillah."));
                s.Dialogue.Say(_p.Scenario == ManasikScenario.Umrah
                    ? (_id ? "Dengan tahallul, larangan ihram umrah telah selesai." : "With tahallul, the restrictions of umrah ihram are lifted.")
                    : (_id ? "Tahallul awal: larangan ihram gugur kecuali hubungan suami istri, hingga tawaf ifadah." : "First tahallul: ihram restrictions are lifted except marital relations, until tawaf al-ifadah."));
                _p.Score += 10;
                Journal(s, T(_p.Current!.Title));
                CompleteStep(s, null);
                break;
            }
        }
    }

    // ================================================================== step flow
    private void CompleteStep(GameSession s, string? message)
    {
        var done = _p.Current;
        if (done is null) return;
        if (s.Quests.States.TryGetValue(Quest, out var qs) && qs.Stage == _p.Step && !qs.Completed)
        {
            var def = s.Quests.Def(Quest)!;
            s.Quests.Advance(Quest, def.Objectives[_p.Step].Target - qs.Progress, onlyStage: _p.Step);
        }
        _p.Step++;
        _laps = 0; _saiTrips = 0; _throws = 0; _jamrahIndex = 0;
        _tawafStarted = false; _saiStarted = false; _autoWalk = false;
        if (message is not null) s.ShowToast(message);
        if (_p.Finished)
        {
            Journal(s, _id ? "Manasik selesai" : "Manasik complete");
            Summary(s);
            return;
        }
        if (_p.Current is { } next && next.Station == _station && next.Kind != RiteKind.Board && !s.Options.Headless && !s.Dialogue.Open)
            Brief(s, next);
    }

    private void Summary(GameSession s)
    {
        if (s.Options.Headless) return;
        if (!s.Dialogue.Open) s.Dialogue.Begin(_ustaz, "Ustaz Hasan", _id ? "Pembimbing Ibadah (KBIHU)" : "Religious Guide (KBIHU)", false);
        bool haji = _p.Scenario == ManasikScenario.Haji;
        s.Dialogue.Say(_id ? $"Alhamdulillah, latihan manasik {(haji ? "haji" : "umrah")} selesai. Semoga Allah menerima ibadah kita dan menjadikannya {(haji ? "haji yang mabrur" : "umrah yang maqbul")}."
                           : $"Alhamdulillah, the {(haji ? "hajj" : "umrah")} practice is complete. May Allah accept our worship.");
        s.Dialogue.Say(_id ? $"Nilai manasik: {_p.Score} · Kuis {_p.QuizCorrect}/{_p.QuizAsked} · Shalat berjamaah {_p.PrayersJoined} · Kelelahan {_p.Faints}x"
                           : $"Manasik score: {_p.Score} · Quiz {_p.QuizCorrect}/{_p.QuizAsked} · Congregational prayers {_p.PrayersJoined} · Exhaustion {_p.Faints}x");
        s.Dialogue.Say(T(ManasikContent.Disclaimer));
    }

    private void Journal(GameSession s, string entry) => _p.Journal.Add($"{s.Env.Clock} {entry}");

    // ================================================================== collectibles
    public void OnCollected(GameSession s, Entity collector, Entity item, string itemId)
    {
        if (itemId != "kerikil") return;
        if (collector != s.Player && !s.Companions.Contains(collector)) s.Inventory.Add("kerikil", 7);
        _p.Pebbles = s.Inventory.Count("kerikil");
        _pilesCollected++;
        if (_p.Current?.Kind == RiteKind.Pebbles)
        {
            s.Quests.Advance(Quest, 1, onlyStage: _p.Step);
            s.ShowToast(_id ? $"Kerikil terkumpul: {_p.Pebbles} butir" : $"Pebbles gathered: {_p.Pebbles}");
            if (_pilesCollected >= 4) { Journal(s, T(_p.Current.Title)); CompleteStep(s, _id ? "Kerikil cukup. Sekarang shalat jamak & mabit di tikar rombongan." : "Enough pebbles. Now pray (combined) & rest at the group mat."); }
        }
    }

    // ================================================================== HUD
    public void GetMeters(GameSession s, List<HudMeter> meters)
    {
        meters.Add(new HudMeter(_id ? "Hidrasi" : "Hydration", _p.Hydration, _p.Hydration < 0.25f ? MeterTone.Danger : _p.Hydration < 0.5f ? MeterTone.Warning : MeterTone.Good, $"{_p.Hydration * 100:0}%"));
        meters.Add(new HudMeter(_id ? "Panas tubuh" : "Body heat", _p.Heat, _p.Heat > 0.75f ? MeterTone.Danger : _p.Heat > 0.45f ? MeterTone.Warning : MeterTone.Neutral,
            _shaded ? (_id ? "teduh" : "shade") : _misted ? (_id ? "kabut air" : "misting") : s.Inventory.Has("payung") ? (_id ? "payung" : "umbrella") : (_id ? "terik" : "sun")));
        meters.Add(new HudMeter("Stamina", _p.Stamina, _p.Stamina < 0.2f ? MeterTone.Warning : MeterTone.Neutral));
        if (_p.Current?.Kind == RiteKind.Wukuf) meters.Add(new HudMeter(_id ? "Wukuf" : "Wukuf", WukufProgress(s), MeterTone.Good, $"{s.Env.Clock} → {PrayerTimes.Format(Maghrib)}"));
    }

    public string? Status(GameSession s)
    {
        if (_faintTimer > 0) return _id ? "Petugas kesehatan menolongmu..." : "Medics are helping you...";
        if (_adzanTimer > 0) return _id ? $"Adzan {PrayerName(_adzanPrayer)}: berdiri diam untuk ikut shalat" : $"Adhan for {PrayerName(_adzanPrayer)}: stand still to join";
        if (_p.Finished) return _id ? $"Manasik selesai · Nilai {_p.Score}" : $"Manasik complete · Score {_p.Score}";
        var step = _p.Current;
        if (step?.Kind == RiteKind.Tawaf && !_tawafStarted) return _id ? "Menuju garis Hajar Aswad (lampu hijau) untuk memulai" : "Head to the Black Stone line (green light) to begin";
        if (step?.Kind == RiteKind.Sai && !_saiStarted) return _id ? "Menuju Bukit Shafa untuk memulai" : "Head to Safa to begin";
        if (step?.Kind is RiteKind.Lontar or RiteKind.Tasyrik) return (_id ? $"Kerikil: {s.Inventory.Count("kerikil")} · klik kiri untuk melontar" : $"Pebbles: {s.Inventory.Count("kerikil")} · left click to throw");
        if (_mbahFollowing) return _id ? "Antar Mbah Sumi ke petugas PPIH" : "Take Mbah Sumi to the PPIH officer";
        return _id ? $"Nilai manasik {_p.Score}" : $"Manasik score {_p.Score}";
    }

    public void GetPanels(GameSession s, List<HudPanel> panels)
    {
        // 1) the doa for the current moment
        var step = _p.Current;
        Doa? doa = step?.Kind switch
        {
            RiteKind.Niat or RiteKind.Board when _p.InIhram => ManasikContent.Talbiyah,
            RiteKind.Niat => _p.Scenario == ManasikScenario.Haji ? ManasikContent.NiatHaji : ManasikContent.NiatUmrah,
            RiteKind.Tawaf when _tawafStarted && TawafFraction(s) > 0.776f => ManasikContent.RabbanaAtina,
            RiteKind.Tawaf => ManasikContent.Istilam,
            RiteKind.Sai => ManasikContent.SafaAyat,
            RiteKind.Zamzam => ManasikContent.Zamzam,
            RiteKind.Wukuf => ManasikContent.Arafah,
            RiteKind.Lontar or RiteKind.Tasyrik => ManasikContent.Lontar,
            _ => _p.InIhram ? ManasikContent.Talbiyah : null,
        };
        if (doa is not null)
        {
            string title = step?.Kind == RiteKind.Tawaf && _tawafStarted && TawafFraction(s) > 0.776f
                ? (_id ? "Doa: Rukun Yamani → Hajar Aswad" : "Doa: Yemeni corner → Black Stone")
                : (_id ? "Bacaan" : "Recitation");
            panels.Add(new HudPanel(title, [doa.Transliteration, T(doa.Meaning)], _id ? "Transliterasi Latin" : "Latin transliteration", MeterTone.Good));
        }

        // 2) conditions: weather, altitude, prayer time
        var lines = new List<string>
        {
            string.Format(_id ? "{0:0}°C, terasa {1:0}°C · lembap {2:0}% · UV {3:0}" : "{0:0}°C, feels {1:0}°C · humidity {2:0}% · UV {3:0}", _weather.TempC, _weather.FeelsLikeC, _weather.HumidityPct, _weather.UvIndex),
        };
        if (_p.Scenario == ManasikScenario.Haji)
        {
            lines[0] = (_id ? "Musim haji (iklim rata-rata Mei): " : "Hajj season (May normals): ") + lines[0];
            if (_live?.Weather is { } today) lines.Add(string.Format(_id ? "Hari ini (live): {0:0}°C {1}" : "Today (live): {0:0}°C {1}", today.TempC, today.Condition));
        }
        float alt = _live?.AltitudeM ?? (_geo?.BaseElevation ?? 0);
        lines.Add(string.Format(_id ? "Ketinggian ±{0:0} m dpl" : "Altitude ±{0:0} m above sea level", alt));
        if (_prayers.Length > 0)
        {
            var (next, at) = PrayerTimes.Next(_prayers, s.Env.TimeOfDay);
            lines.Add(string.Format(_id ? "Shalat berikutnya: {0} {1} (Umm al-Qura)" : "Next prayer: {0} {1} (Umm al-Qura)", PrayerName(next), PrayerTimes.Format(at)));
        }
        string src = _p.Scenario == ManasikScenario.Haji ? "Climate normals" : _weather.SourceLabel;
        panels.Add(new HudPanel(_id ? "Kondisi" : "Conditions", lines,
            src + (_live?.AltitudeM is not null ? " · Google Elevation" : " · SRTM"), _weather.HeatLevel >= 3 ? MeterTone.Danger : _weather.HeatLevel >= 2 ? MeterTone.Warning : MeterTone.Neutral));

        // 3) nearby facilities: Google Places (live) or OpenStreetMap (baked)
        var near = new List<string>();
        string footer;
        if (_live?.Places is { Count: > 0 } places)
        {
            foreach (var pl in places.Take(4))
            {
                // the UI font is Latin-only: Arabic-script names fall back to the facility type
                bool latin = pl.Name.All(c => c < 0x0250 || c is >= '\u2000' and <= '\u206F');
                string label = string.IsNullOrWhiteSpace(pl.TypeLabel) ? "" : $" · {pl.TypeLabel}";
                near.Add(latin ? $"{pl.Name}{label} · {pl.DistanceM:0} m" : $"{(label.Length > 0 ? pl.TypeLabel : pl.Type)} · {pl.DistanceM:0} m");
            }
            footer = "Google Maps";
        }
        else
        {
            var pp = s.World.IsAlive(s.Player) ? s.World.Get<Transform>(s.Player).Position : Vector3.Zero;
            foreach (var poi in (_geo?.Pois ?? []).Where(p => p.Kind is "clinic" or "toilets" or "water" or "service" or "info" or "police" or "gate" or "station")
                         .OrderBy(p => (p.X - pp.X) * (p.X - pp.X) + (p.Z - pp.Z) * (p.Z - pp.Z)).Take(4))
                near.Add($"{poi.Name} · {MathF.Sqrt((poi.X - pp.X) * (poi.X - pp.X) + (poi.Z - pp.Z) * (poi.Z - pp.Z)):0} m");
            footer = "© OpenStreetMap contributors";
        }
        if (near.Count > 0) panels.Add(new HudPanel(_id ? "Fasilitas terdekat" : "Nearby facilities", near, footer));
    }

    private float TawafFraction(GameSession s)
    {
        float lap = _tawafAngle / MathF.Tau;
        return lap - MathF.Floor(lap);
    }

    // ================================================================== AI
    public bool TryCustomGoal(GameSession s, Entity agent, ref AiAgent ai, in Transform t, out Vector3 target)
    {
        target = default;
        if (ai.Kind != AgentKind.AiPlayer || !s.World.IsAlive(s.Player)) return false;
        // AI pilgrims stay with the player and walk the same rite.
        var pp = s.World.Get<Transform>(s.Player).Position;
        float a = agent.Id * 1.7f;
        target = s.Nav.NearestWalkable(pp + new Vector3(MathF.Cos(a) * 3.5f, 0, MathF.Sin(a) * 3.5f));
        return true;
    }

    /// <summary>Automation: one throw as if the player clicked.</summary>
    public void AutoThrow(GameSession s)
    {
        if (_p.Current is not { Kind: RiteKind.Lontar or RiteKind.Tasyrik } step) return;
        ref var pb = ref s.World.Get<CharacterBody>(s.Player);
        TryThrow(s, ref pb, s.World.Get<Transform>(s.Player).Position, step);
    }

    public int JamrahIndex => _jamrahIndex;
    public bool LiveReady => _live?.Done ?? true;
    public LiveInfo? Live => _live;

    public void Save(Dictionary<string, string> state) => _p.Save(state);
    public void Load(Dictionary<string, string> state) => _p.Load(state);

    private string T(Line l) => l.ToString();
}

internal static class SessionDt
{
    private static float s_dt = 1 / 60f;
    public static float LastDt(this GameSession s) => s_dt;
    public static void Set(float dt) => s_dt = dt;
}
