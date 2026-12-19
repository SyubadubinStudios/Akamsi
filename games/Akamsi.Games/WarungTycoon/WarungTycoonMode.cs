using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using static Akamsi.Games.GameKit;

namespace Akamsi.Games.WarungTycoon;

/// <summary>
/// Warung Tycoon: a time-management business sim. Customers walk in and order bakso, es teh or gorengan. Cook at
/// the right station, serve before their patience runs out, and hit the day's target. Between days, Pak Juragan
/// offers upgrades (more seats, a faster stove, an AI helper). Takings are an in-game score only; nothing here
/// touches the platform economy.
/// </summary>
public sealed class WarungTycoonMode : IGameMode
{
    public const string Id = "warung-tycoon";
    private const string Q = "warung-sukses";
    private const float DaySeconds = 150;
    private static readonly int[] Targets = [120, 220, 340];
    private static readonly (string Item, string Station, string Id, string En, int Price)[] Menu =
    [
        ("bakso", "gerobak_bakso", "Bakso", "Meatball Soup", 15),
        ("es_teh", "warung", "Es Teh", "Iced Tea", 6),
        ("gorengan", "wajan_gorengan", "Gorengan", "Fritters", 8),
    ];

    public GameInfo Info { get; } = new(Id, "WT",
        new Line("Warung Tycoon", "Warung Tycoon"),
        new Line("Warung · Pasar Induk · Ruko", "Stall · Wholesale Market · Shophouse"),
        new Line("Masak, sajikan, dan kembangkan warung kecil jadi kebanggaan kampung.", "Cook, serve and grow a tiny stall into the pride of the kampung."),
        new Line("Simulasi Bisnis", "Business Sim"), 1, 4, true);

    private sealed class Customer
    {
        public Entity E;
        public int Order, Seat;
        public float Patience = 1, Wait;
        public int Phase; // 0 walking in, 1 waiting, 2 leaving
        public bool Served;
    }

    private readonly List<Customer> _customers = [];
    private readonly List<Vector3> _seats = [];
    private readonly Dictionary<string, Vector3> _stations = new();
    private int _day = 1, _takings, _served, _lost, _seatCount = 3;
    private float _dayTime, _spawnTimer = 2, _cookTimer;
    private int _cooking = -1, _helpers;
    private bool _fastStove, _betweenDays, _done;
    private readonly Vector3 _entry = new(0, 0, -34);

    public int Served => _served;
    public int Takings => _takings;
    public int Day => _day;
    public bool BetweenDays => _betweenDays;
    public bool Done => _done;
    /// <summary>Customers sitting and waiting: entity and the item id they ordered.</summary>
    public IEnumerable<(Entity E, string Order)> Waiting => _customers.Where(c => c.Phase == 1).Select(c => (c.E, Menu[c.Order].Item));
    /// <summary>Ends the current day now (used by tests to skip the clock).</summary>
    public void SkipToClosing() => _dayTime = DaySeconds;

    public SceneDocument CreateScene()
    {
        var d = new SceneDocument
        {
            Name = "Warung Tycoon", Author = "Syubadubin Studios", Genre = "Business Sim",
            Description = "Warung kecil di pinggir jalan kampung.",
            Environment = { TimeOfDay = 9.5f, TimeFlows = false, Sky = SkyPreset.Siang, FogDensity = 0.0065f },
            Terrain = { Size = 100, Seed = 5150, HillHeight = 3.8f, FlatRadius = 36, Theme = "pasar" },
        };
        // Cozy paved Indonesian konblok courtyard underneath the dining tables & warung stalls!
        d.Terrain.Areas.Add(new TerrainArea { Kind = "konblok", Ring = RectRing(0, 2.5f, 13.5f, 9f), FlattenTo = 0.05f });
        d.Road(0, -46, 0, -6.5f, 4.4f, "asphalt");
        d.Road(-44, -10, 44, -10, 5.5f, "asphalt");
        d.Road(10, 6, 16, 12, 2.4f, "dirt");
        d.Put("spawn_player", 0, 2);
        d.Put("warung", 0, 8, MathF.PI, 1.1f, T("Warung Es Teh", "Iced Tea Counter")).Prop("interact", "Masak").Prop("place", "es_teh");
        d.Put("gerobak_bakso", -6, 5, MathF.PI * 0.85f, 1, T("Gerobak Bakso", "Bakso Cart")).Prop("interact", "Masak").Prop("place", "bakso");
        d.Put("wajan_gorengan", 6, 5, -MathF.PI * 0.85f, 1, T("Wajan Gorengan", "Fritter Wok")).Prop("interact", "Masak").Prop("place", "gorengan");
        d.Put("lampu_pasar_malam", 0, 1.5f, 0, 1.25f);
        for (int i = 0; i < 6; i++) d.Put("meja_kursi", -10 + i * 4, -3, 0, 1).Prop("place", "kursi" + i);
        // Bamboo garden fence, bougainvillea planters & street lamps framing the warung!
        for (int i = -3; i <= 3; i++) d.Put("pagar_bambu", i * 3.1f, 11.4f, 0, 1f);
        d.Put("bunga_kampung", -12.2f, -5.5f); d.Put("bunga_kampung", 12.2f, -5.5f);
        d.Put("bunga_kampung", -9.5f, 8.8f); d.Put("bunga_kampung", 9.5f, 8.8f);
        d.Put("lampu_jalan", -14, -6.2f); d.Put("lampu_jalan", 14, -6.2f);
        d.Put("rumah_joglo", 18, 14, -MathF.PI / 2, 1, "Rumah Pak Juragan").Prop("place", "juragan");
        d.Put("npc", 14, 8, -2.4f, 1, "Pak Juragan").Prop("character", "pak_juragan");
        d.Put("spanduk", -15.5f, -5.6f, 0.35f, 1, "Warung Barokah");
        d.Put("pakis_hutan", -11.5f, 10.5f, 0.4f, 1.0f);
        d.Put("pakis_hutan", 11.5f, 10.5f, 1.2f, 1.0f);
        d.Put("rumah_kampung", -20, 14, 0.3f);
        d.Put("rumah_kampung", -22, -24, 1.4f);
        d.Put("rumah_kampung", 22, -24, -1.4f);
        d.Put("motor_bebek", -13, -14.2f, 0.6f);
        d.Scatter("pohon_mangga", 10, 18, 44, 51);
        d.Scatter("pohon_kelapa", 10, 22, 46, 52);
        d.Scatter("rumput_liar", 42, 15, 44, 53, 0.85f, 1.35f, 0);
        return d;
    }

    public void Register(GameSession s)
    {
        foreach (var m in Menu) s.Items.Add(new ItemDef(m.Item, new Line(m.Id, m.En), m.Item[..2].ToUpperInvariant()));
        s.Characters.Add(new CharacterDef
        {
            Id = "pak_juragan", Name = "Pak Juragan", Title = new("Juragan Pasar", "Market Boss"), Personality = Personality.Hemat, Kind = AgentKind.Merchant,
            Look = Look(0xF2E6C8, 0x3B3A36, HairStyle.Peci, OutfitStyle.Batik, BodyShape.Stout, 1, 4, 0xC99A1E),
            Lines = [new("Pembeli senang, warung langgeng!", "Happy customers, a lasting warung!")],
            Persona = "Juragan pasar yang hemat tapi baik hati, membimbing pemilik warung muda.",
        });
        s.Quests.Define(new QuestDef
        {
            Id = Q, Title = new("Warung Sukses", "A Thriving Warung"), RewardCoins = 90,
            Objectives =
            [
                new(new($"Hari 1: capai omzet {Targets[0]}", $"Day 1: reach {Targets[0]} in takings")),
                new(new($"Hari 2: capai omzet {Targets[1]}", $"Day 2: reach {Targets[1]} in takings")),
                new(new($"Hari 3: capai omzet {Targets[2]}", $"Day 3: reach {Targets[2]} in takings")),
            ],
        });
    }

    public void Start(GameSession s)
    {
        s.AmbienceProfile = SoundIds.Profiles.Kampung;
        s.Quests.Start(Q);
        for (int i = 0; i < 6; i++) _seats.Add(s.PlacePosition("kursi" + i, new Vector3(-10 + i * 4, 0, -3)) + new Vector3(0, 0, -1.3f));
        _stations["gerobak_bakso"] = s.PlacePosition("bakso", new(-6, 0, 5));
        _stations["warung"] = s.PlacePosition("es_teh", new(0, 0, 8));
        _stations["wajan_gorengan"] = s.PlacePosition("gorengan", new(6, 0, 5));
        s.ShowToast(T("E di stasiun: masak · E ke pembeli: sajikan", "E at a station: cook · E on a customer: serve"));
    }

    public void Update(GameSession s, float dt)
    {
        if (!s.World.IsAlive(s.Player) || _done) return;
        if (_betweenDays) return;
        _dayTime += dt;
        // cooking happens while you stay at the station
        if (_cooking >= 0)
        {
            var st = _stations[Menu[_cooking].Station];
            if (MathX.DistanceXZ(Pos(s, s.Player), st) > 4.5f) { _cooking = -1; s.ShowToast(T("Masakan ditinggal, gagal deh.", "You walked away; the dish is ruined.")); }
            else if ((_cookTimer -= dt) <= 0)
            {
                s.Inventory.Add(Menu[_cooking].Item);
                s.PlaySound(SoundIds.BaksoClink, st, 0.7f);
                s.ShowToast(T($"{Menu[_cooking].Id} siap!", $"{Menu[_cooking].En} ready!"));
                _cooking = -1;
            }
        }

        _spawnTimer -= dt;
        int waiting = _customers.Count(c => c.Phase < 2);
        if (_spawnTimer <= 0 && _dayTime < DaySeconds - 10 && waiting < _seatCount)
        {
            _spawnTimer = MathF.Max(3.5f, 9f - _day * 1.5f) * s.Rng.Range(0.8f, 1.2f);
            int seat = Enumerable.Range(0, _seatCount).First(i => _customers.All(c => c.Seat != i || c.Phase == 2));
            var look = Look(s.Rng.Pick([0xD8473A, 0x2F7D5C, 0x3D7DD8, 0xF5C542, 0x8C4FD1, 0xEFE8D6]), s.Rng.Pick([0x2A3B5A, 0x3B3A36, 0x5B3A1F]),
                s.Rng.Pick([HairStyle.Short, HairStyle.Hijab, HairStyle.Long, HairStyle.Peci, HairStyle.Bun]), s.Rng.Pick([OutfitStyle.Casual, OutfitStyle.Batik, OutfitStyle.Uniform]),
                s.Rng.Pick([BodyShape.Average, BodyShape.Slim, BodyShape.Stout, BodyShape.Child, BodyShape.Elder]), s.Rng.Range(0, 4), s.Rng.Range(0, 4));
            var e = s.SpawnCharacter(s.Terrain.Snap(_entry + new Vector3(s.Rng.Range(-2f, 2f), 0, 0)), 0, look, T("Pembeli", "Customer"), Faction.Villager, false);
            s.World.Add(e, new Interactable { Kind = InteractKind.Shop, Radius = 2.2f, PromptKey = "hud.talk", Enabled = true });
            _customers.Add(new Customer { E = e, Seat = seat, Order = s.Rng.Range(0, Menu.Length) });
        }

        foreach (var c in _customers)
        {
            if (!s.World.IsAlive(c.E)) continue;
            switch (c.Phase)
            {
                case 0:
                    if (MoveToward(s, c.E, _seats[c.Seat], 2.4f, dt, 0.4f))
                    {
                        c.Phase = 1;
                        Face(s, c.E, _stations["warung"], 1);
                        s.Bubbles.Show(c.E, T($"{Menu[c.Order].Id} satu ya!", $"One {Menu[c.Order].En}, please!"), s.Time, 3f, T("Pembeli", "Customer"));
                    }
                    break;
                case 1:
                    c.Wait += dt;
                    c.Patience = MathX.Clamp01(1 - c.Wait / (34f - _day * 4));
                    if (c.Patience <= 0) Leave(s, c, false);
                    else if (s.Rng.Chance(dt * 0.04f)) s.Bubbles.Show(c.E, T($"{Menu[c.Order].Id}-nya mana nih?", $"Where's my {Menu[c.Order].En}?"), s.Time, 2f, T("Pembeli", "Customer"));
                    break;
                case 2:
                    if (MoveToward(s, c.E, _entry, 2.8f, dt, 1f)) { s.World.Get<Renderable>(c.E).Hidden = true; s.World.Get<Transform>(c.E).Position += new Vector3(0, -60, 0); c.E = Entity.Null; }
                    break;
            }
        }
        _customers.RemoveAll(c => c.E == Entity.Null);
        UpdateHelpers(s, dt);

        if (_dayTime >= DaySeconds) EndDay(s);
    }

    // AI helpers: each serves the longest-waiting customer after a short walk to the right station.
    private readonly Dictionary<Entity, (Customer? Target, int Phase)> _helperJobs = new();

    private void UpdateHelpers(GameSession s, float dt)
    {
        var helpers = s.Companions.Take(_helpers).ToList();
        foreach (var h in helpers)
        {
            _helperJobs.TryGetValue(h, out var job);
            if (job.Target is null || job.Target.Phase != 1 || job.Target.Served)
            {
                var next = _customers.Where(c => c.Phase == 1 && !c.Served && !_helperJobs.Values.Any(j => j.Target == c)).OrderBy(c => c.Patience).FirstOrDefault();
                job = (next, 0);
            }
            if (job.Target is { } t)
            {
                var hp = Pos(s, h);
                if (job.Phase == 0 && MathX.DistanceXZ(hp, _stations[Menu[t.Order].Station]) < 2.5f) job.Phase = 1;
                if (job.Phase == 1 && MathX.DistanceXZ(hp, Pos(s, t.E)) < 2.0f) { Serve(s, t, h); job = (null, 0); }
            }
            _helperJobs[h] = job;
        }
    }

    public bool TryCustomGoal(GameSession s, Entity agent, ref AiAgent ai, in Transform t, out Vector3 target)
    {
        target = default;
        if (!_helperJobs.TryGetValue(agent, out var job) || job.Target is not { } c) return false;
        target = job.Phase == 0 ? _stations[Menu[c.Order].Station] + new Vector3(0, 0, -1.8f) : Pos(s, c.E);
        return true;
    }

    private void Serve(GameSession s, Customer c, Entity by)
    {
        c.Served = true;
        int tip = (int)MathF.Round(Menu[c.Order].Price * 0.5f * c.Patience);
        _takings += Menu[c.Order].Price + tip;
        _served++;
        s.PlaySound(SoundIds.Pickup, Pos(s, c.E), 0.7f);
        s.Bubbles.Show(c.E, T(s.Rng.Pick(["Mantap, enak!", "Makasih ya!", "Langganan deh!"]), s.Rng.Pick(["Delicious!", "Thank you!", "I'll be back!"])), s.Time, 2.2f, T("Pembeli", "Customer"));
        if (tip > 0) s.ShowToast(T($"{Who(s, by)} menyajikan {Menu[c.Order].Id} · tip +{tip}", $"{Who(s, by)} served {Menu[c.Order].En} · tip +{tip}"));
        Leave(s, c, true);
    }

    private void Leave(GameSession s, Customer c, bool happy)
    {
        c.Phase = 2;
        s.World.Get<Interactable>(c.E).Enabled = false;
        ref var b = ref s.World.Get<CharacterBody>(c.E);
        CharacterMotor.PlayEmote(ref b, happy ? Emotes.Cheer : Emotes.Shrug, 1.5f);
        if (!happy) { _lost++; s.Bubbles.Show(c.E, T("Kelamaan... pulang aja deh.", "Taking too long... I'm leaving."), s.Time, 2.5f, T("Pembeli", "Customer")); }
    }

    private void EndDay(GameSession s)
    {
        int target = Targets[Math.Min(_day - 1, Targets.Length - 1)];
        foreach (var c in _customers.Where(c => c.Phase < 2).ToList()) Leave(s, c, false);
        if (_takings >= target)
        {
            s.Quests.Advance(Q);
            if (_day >= Targets.Length) { _done = true; s.ShowToast(T($"Warung Barokah sukses! Total pembeli: {_served}", $"Warung Barokah is a success! Customers served: {_served}")); return; }
            _betweenDays = true;
            s.ShowToast(T($"Hari {_day} selesai: omzet {_takings}/{target}. Temui Pak Juragan untuk upgrade.", $"Day {_day} done: {_takings}/{target}. See Pak Juragan for upgrades."));
        }
        else
        {
            s.ShowToast(T($"Omzet {_takings}/{target} belum cukup. Coba lagi hari {_day}!", $"{_takings}/{target} isn't enough. Try day {_day} again!"));
            _dayTime = 0; _takings = 0;
        }
    }

    public bool OnInteract(GameSession s, Entity actor, Entity target)
    {
        if (actor != s.Player) return false;
        var cust = _customers.FirstOrDefault(c => c.E == target);
        if (cust is not null)
        {
            if (cust.Phase != 1) return true;
            string want = Menu[cust.Order].Item;
            if (s.Inventory.Has(want)) { s.Inventory.Take(want); Serve(s, cust, s.Player); }
            else s.ShowToast(T($"Pembeli ini pesan {Menu[cust.Order].Id}.", $"This customer ordered {Menu[cust.Order].En}."));
            return true;
        }
        if (s.World.TryGet<CharacterRef>(target, out var cr) && cr.Id == "pak_juragan")
        {
            s.Dialogue.Begin(target, "Pak Juragan", T("Juragan Pasar", "Market Boss"), false);
            if (!_betweenDays) { s.Dialogue.Say(T("Layani pembeli dulu, upgrade nanti setelah tutup warung.", "Serve your customers first; upgrades after closing time.")); return true; }
            s.Dialogue.Say(T("Kerja bagus hari ini! Mau investasi apa untuk besok?", "Good work today! What will you invest in for tomorrow?"));
            s.Dialogue.Choice("upgrade", T("Pilih upgrade:", "Choose an upgrade:"), [T("Tambah meja (+1 kursi)", "Add a table (+1 seat)"), T("Kompor cepat (masak 2x lebih cepat)", "Fast stove (cook twice as fast)"), T("Ajak teman AI membantu", "Bring an AI friend to help")], DialogueOwner.Mode);
            return true;
        }
        if (s.World.TryGet<SceneId>(target, out var sid) && s.Scene.Find(sid.Value) is { } obj)
        {
            int mi = Array.FindIndex(Menu, m => m.Station == obj.Prefab);
            if (mi < 0) return false;
            if (_betweenDays) { s.ShowToast(T("Warung sudah tutup. Temui Pak Juragan.", "The warung is closed. See Pak Juragan.")); return true; }
            if (s.Inventory.Count(Menu[mi].Item) >= 2) { s.ShowToast(T("Tanganmu penuh!", "Your hands are full!")); return true; }
            _cooking = mi;
            _cookTimer = _fastStove ? 0.8f : 1.8f;
            s.PlaySound(SoundIds.BaksoClink, _stations[obj.Prefab], 0.5f, 0.8f);
            s.ShowToast(T($"Memasak {Menu[mi].Id}... tetap di dekat stasiun", $"Cooking {Menu[mi].En}... stay near the station"));
            return true;
        }
        return false;
    }

    public void OnChoice(GameSession s, string choiceId, int index)
    {
        if (choiceId != "upgrade") return;
        switch (index)
        {
            case 0: _seatCount = Math.Min(6, _seatCount + 1); break;
            case 1: _fastStove = true; break;
            case 2: _helpers = Math.Min(s.Companions.Count, _helpers + 1); break;
        }
        _day++;
        _dayTime = 0;
        _takings = 0;
        _betweenDays = false;
        s.ShowToast(T($"Hari {_day} dimulai! Target {Targets[_day - 1]}", $"Day {_day} begins! Target {Targets[_day - 1]}"));
    }

    public void GetMeters(GameSession s, List<HudMeter> meters)
    {
        int target = Targets[Math.Min(_day - 1, Targets.Length - 1)];
        meters.Add(new HudMeter(T("Omzet", "Takings"), MathX.Clamp01(_takings / (float)target), _takings >= target ? MeterTone.Good : MeterTone.Neutral, $"{_takings}/{target}"));
        meters.Add(new HudMeter(T("Jam buka", "Open hours"), 1 - MathX.Clamp01(_dayTime / DaySeconds), _dayTime > DaySeconds - 25 ? MeterTone.Warning : MeterTone.Neutral));
        if (_cooking >= 0) meters.Add(new HudMeter(T("Memasak", "Cooking"), 1 - MathX.Clamp01(_cookTimer / (_fastStove ? 0.8f : 1.8f)), MeterTone.Good, Menu[_cooking].Id));
    }

    public string? Status(GameSession s) => _done ? T("Warung Barokah jadi kebanggaan kampung!", "Warung Barokah is the pride of the kampung!")
        : T($"Hari {_day} · dilayani {_served} · pergi kecewa {_lost}", $"Day {_day} · served {_served} · left unhappy {_lost}");

    public void GetPanels(GameSession s, List<HudPanel> panels)
    {
        var lines = _customers.Where(c => c.Phase == 1).OrderBy(c => c.Patience).Take(5)
            .Select(c => $"{T(Menu[c.Order].Id, Menu[c.Order].En)} · {T("sabar", "patience")} {c.Patience * 100:0}%").ToList();
        if (lines.Count == 0) lines.Add(T("Belum ada pesanan.", "No orders yet."));
        panels.Add(new HudPanel(T("Pesanan", "Orders"), lines, T("Bakso: gerobak · Es teh: warung · Gorengan: wajan", "Bakso: cart · Iced tea: counter · Fritters: wok")));
    }

    public void Save(Dictionary<string, string> st)
    {
        st["day"] = _day.ToString(); st["seats"] = _seatCount.ToString(); st["fast"] = _fastStove ? "1" : "0"; st["helpers"] = _helpers.ToString(); st["served"] = _served.ToString();
    }

    public void Load(Dictionary<string, string> st)
    {
        _day = PI(st, "day", 1); _seatCount = PI(st, "seats", 3); _fastStove = st.GetValueOrDefault("fast") == "1"; _helpers = PI(st, "helpers"); _served = PI(st, "served");
    }
}
