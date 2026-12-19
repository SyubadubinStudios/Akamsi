using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;

namespace Akamsi.Games.MalamJumat;

/// <summary>
/// Malam Jumat: a child-safe light-horror investigation. Villagers hear crying from the empty house; the player and
/// AI investigators gather clues, keep their courage up near lights and friends, outsmart a hopping pocong with the
/// flashlight, and help a lonely kuntilanak find her mother's comb so she can rest. A Fear Director paces scares.
/// </summary>
public sealed class MalamJumatMode : IGameMode
{
    public const string Id = "malam-jumat";
    private const string QMain = "misteri-rumah-kosong";
    private static readonly string[] ClueItems = ["foto_lama", "surat", "melati", "kunci"];

    public GameInfo Info { get; } = new(Id, "MJ",
        new Line("Malam Jumat", "Malam Jumat"),
        new Line("Pos Ronda · Pohon Beringin · Rumah Kosong · Kebun Bambu", "Watch Hut · Banyan Tree · Empty House · Bamboo Grove"),
        new Line("Selidiki suara tangisan di rumah kosong. Bawa senter, ajak teman, jangan lari duluan.", "Investigate the crying in the empty house. Bring a flashlight, bring friends, don't run first."),
        new Line("Horor Ringan", "Light Horror"), 1, 8, true, Night: true);

    private Entity _pocong = Entity.Null, _kunti = Entity.Null;
    private readonly Vector3[] _pocongPatrol = [new(-14, 0, 10), new(-6, 0, 22), new(10, 0, 18), new(14, 0, 2), new(-2, 0, -6)];
    private int _patrolIndex;
    private float _fear;              // player courage meter inverse (0 calm .. 1 faint)
    private float _calmTime;          // seconds with low fear (Fear Director builds tension)
    private float _directorTimer = 30;
    private float _stunTimer;         // pocong dazzled by the flashlight
    private float _faintTimer;
    private float _kuntiMoveTimer = 20;
    private int _clues;
    private bool _combSpawned, _ended;
    private Vector3 _ronda, _altar;
    private readonly Vector3[] _kuntiTrees = [new(4, 0, 26), new(-20, 0, 30), new(24, 0, 22)];
    private int _kuntiTree;
    private bool _flashPressedLast;
    private bool _respawnComb;

    public SceneDocument CreateScene()
    {
        var d = new SceneDocument
        {
            Name = "Malam Jumat", Author = "Syubadubin Studios", Genre = "Horror",
            Description = "Malam Jumat di ujung kampung. Ada tangisan dari rumah kosong.",
            Environment = { TimeOfDay = 21.5f, TimeFlows = false, Sky = SkyPreset.Malam, FogDensity = 0.03f },
            Terrain = { Size = 128, Seed = 1313, HillHeight = 3.5f, FlatRadius = 40, Theme = "malam", WaterLevel = -1f },
        };
        d.Road(0, -50, 0, 30, 3.5f, "dirt");
        d.Road(-30, 10, 30, 10, 3f, "dirt");
        d.Put("spawn_player", 1.5f, -30);
        d.Put("pos_ronda", 5, -26, -MathF.PI / 2, 1, "Pos Ronda").Prop("place", "pos_ronda");
        d.Put("obor", 3, -23, 0);
        d.Put("obor", -3, -23, 0);
        d.Put("lampu_jalan", 3, -12);
        d.Put("lampu_jalan", -3, 4);
        d.Put("rumah_kosong", 0, 22, MathF.PI, 1, "Rumah Kosong").Prop("place", "rumah_kosong").Talk("Pintunya terkunci rapat. Ada bau melati dari dalam...|Gemboknya berkarat. Butuh kunci.");
        d.Put("pohon_beringin", 6, 30, 0, 1.3f, "Beringin Keramat").Prop("place", "beringin");
        d.Put("pohon_beringin", -22, 30, 1.2f, 1.1f, "Beringin Tua");
        d.Put("pohon_beringin", 26, 22, 2.2f, 1.0f, "Beringin Rimbun");
        d.Put("meja_ritual", -8, 14, 0.4f, 1, "Meja Kayu Tua").Prop("place", "altar").Prop("interact", "Ritual");
        d.Put("kursi_goyang", -11, 16, 0.8f, 1, "Kursi Goyang");
        d.Put("lilin", -8, 14.6f, 0, 1, y: 0.55f);
        d.Put("rumah_kampung", -24, -14, 0.2f, 1, "Rumah Pak Hansip");
        d.Put("rumah_kampung", 22, -12, -0.3f, 1, "Rumah Bu Darsih");
        d.Put("pagar_bambu", -6, 16, 0);
        d.Put("pagar_bambu", 6, 16, 0);
        d.Scatter("pohon_mati", 10, 18, 52, 21);
        d.Scatter("rumpun_bambu", 14, 24, 56, 22);
        d.Scatter("batu", 16, 10, 50, 23, 0.6f, 1.2f, 2);
        d.Scatter("semak", 24, 8, 55, 24, 0.7f, 1.2f, 2);

        // Clues, scattered in spooky spots
        d.Put("petunjuk", -16, 6, 0.5f, 0.6f, "Foto Lama").Prop("item", "foto_lama");
        d.Put("petunjuk", 18, 8, -0.4f, 0.6f, "Surat Bertinta Pudar").Prop("item", "surat");
        d.Put("lilin", -20, 26, 0, 1, "Kuntum Melati").Prop("item", "melati");
        d.Put("petunjuk", 12, 30, 1.2f, 0.6f, "Kunci Berkarat").Prop("item", "kunci");

        d.Put("npc", 6.5f, -24, -1.6f, 1, "Pak Hansip").Prop("character", "hansip_malam");
        d.Put("npc", -2, -20, 0.2f, 1, "Bu Darsih").Prop("character", "bu_darsih");
        d.StoryNotes.Add("Malam Jumat: Mbak Kunti kehilangan sisir peninggalan ibunya. Bantu dia, bukan usir dia.");
        return d;
    }

    public void Register(GameSession s)
    {
        s.Items.Add(new ItemDef("foto_lama", new Line("Foto Lama", "Old Photo"), "FT"));
        s.Items.Add(new ItemDef("surat", new Line("Surat Pudar", "Faded Letter"), "SR"));
        s.Items.Add(new ItemDef("melati", new Line("Kuntum Melati", "Jasmine Bud"), "ML"));
        s.Items.Add(new ItemDef("kunci", new Line("Kunci Berkarat", "Rusty Key"), "KC"));
        s.Items.Add(new ItemDef("sisir", new Line("Sisir Antik", "Antique Comb"), "SS"));
        s.AddSchedule(new Schedule("ronda", new ScheduleBlock(0, Activity.Patrol, "pos_ronda")));
        s.Characters.Add(new CharacterDef
        {
            Id = "hansip_malam", Name = "Pak Hansip Udin", Title = new("Ronda Malam", "Night Watch"), Schedule = "ronda", Personality = Personality.Penakut,
            Look = new Appearance { Skin = Looks.Skins[2], Hair = Looks.Hairs[0], Shirt = Looks.Hex(0x4F6B3A), Pants = Looks.Hex(0x3E4A2E), Accent = Looks.Hex(0xF5C542), HairStyle = HairStyle.Short, Outfit = OutfitStyle.Jacket, Body = BodyShape.Stout, Accessory = 5 },
            Lines = [new("Saya jaga di sini saja ya. Ada yang harus jaga... pos. Iya, pos.", "I'll guard right here. Someone has to guard... the hut. Yes, the hut."),
                     new("Kalau takut, balik ke dekat obor. Hantu itu silau sama terang.", "If you get scared, come back to the torches. Ghosts hate bright light."),
                     new("Senternya nyalakan pakai klik kiri. Arahkan ke pocong, dia bakal kesilauan.", "Turn the flashlight on with left click. Point it at the pocong, it'll be dazzled.")],
            Persona = "Hansip penakut yang memberi tips berguna sambil gemetar.",
        });
        s.Characters.Add(new CharacterDef
        {
            Id = "bu_darsih", Name = "Bu Darsih", Title = new("Tetangga Rumah Kosong", "Next-Door Neighbor"), Personality = Personality.TukangGosip, Kind = AgentKind.Villager,
            Look = new Appearance { Skin = Looks.Skins[1], Hair = Looks.Hairs[3], Shirt = Looks.Hex(0x6B4A33), Pants = Looks.Hex(0x4A3B2E), Accent = Looks.Hex(0x2F7D5C), HairStyle = HairStyle.Hijab, Outfit = OutfitStyle.Sarong, Body = BodyShape.Elder },
            Lines = [new("Dulu yang tinggal di sana gadis yang suka menyisir rambut sambil bernyanyi. Sisirnya hilang waktu pindahan.", "A girl lived there who'd sing while combing her hair. Her comb got lost when they moved."),
                     new("Tangisannya bukan seram, Nak. Lebih ke... sedih.", "The crying isn't scary, dear. It's more... sad.")],
            Persona = "Nenek tetangga yang tahu sejarah rumah kosong, menenangkan dan bijak.",
        });
        s.Quests.Define(new QuestDef
        {
            Id = QMain, Title = new("Misteri Rumah Kosong", "Mystery of the Empty House"), RewardCoins = 80,
            Description = new("Cari tahu kenapa ada tangisan setiap malam Jumat.", "Find out why someone cries every Thursday night."),
            Objectives =
            [
                new(new("Kumpulkan petunjuk (bersama tim AI)", "Gather clues (with your AI team)"), 4),
                new(new("Periksa petunjuk di meja kayu tua", "Examine the clues at the old wooden table")),
                new(new("Temukan sisir antik di dekat rumah kosong", "Find the antique comb near the empty house")),
                new(new("Kembalikan sisir ke sosok di bawah beringin", "Return the comb to the figure under the banyan")),
            ],
        });
    }

    public void Start(GameSession s)
    {
        s.AmbienceProfile = SoundIds.Profiles.MalamJumat;
        _ronda = s.Places.GetValueOrDefault("pos_ronda", new Vector3(5, 0, -26));
        _altar = s.Places.GetValueOrDefault("altar", new Vector3(-8, 0, 14));
        s.Env.ForceNight = true;
        s.Env.Recompute();
        s.Quests.Start(QMain);

        _pocong = s.SpawnCharacter(_pocongPatrol[0], 0,
            new Appearance { Skin = new Vector3(0.62f, 0.66f, 0.6f), Outfit = OutfitStyle.Shroud, IsGhost = true }, "Pocong", Faction.Ghost, isAi: false);
        var pai = s.Ai.CreateAgent(AgentKind.Ghost, Personality.Nekat, Difficulty.Normal, _pocongPatrol[0], 666);
        s.World.Add(_pocong, pai);
        ref var pb = ref s.World.Get<CharacterBody>(_pocong);
        pb.WalkSpeed = 1.6f; pb.RunSpeed = 3.4f;

        _kunti = s.SpawnCharacter(_kuntiTrees[0], MathF.PI, new Appearance
        {
            Skin = new Vector3(0.9f, 0.88f, 0.85f), Hair = new Vector3(0.05f, 0.05f, 0.06f), Shirt = new Vector3(0.95f, 0.95f, 0.92f), Pants = new Vector3(0.95f, 0.95f, 0.92f),
            Accent = new Vector3(0.9f, 0.9f, 0.9f), HairStyle = HairStyle.Long, Outfit = OutfitStyle.WhiteDress, Body = BodyShape.Slim, IsGhost = true,
        }, "Mbak Kunti", Faction.Ghost, isAi: false);
        s.World.Add(_kunti, new Interactable { Kind = InteractKind.Talk, Radius = 2.6f, PromptKey = "hud.talk", Enabled = false });
        s.World.Get<Renderable>(_kunti).Bob = 0.2f;

        // AI investigators get their own flashlights-in-spirit: they investigate clues autonomously.
        foreach (var bot in s.AiPlayers) s.World.Get<AiAgent>(bot).Command = AiCommand.Fetch;
        bool id = Loc.Current == Language.Indonesian;
        s.ShowToast(id ? "Klik kiri: senter · Dekati obor & teman supaya berani" : "Left click: flashlight · Stay near torches & friends to stay brave");
    }

    public void Update(GameSession s, float dt)
    {
        if (!s.World.IsAlive(s.Player)) return;
        bool id = Loc.Current == Language.Indonesian;
        if (_respawnComb)
        {
            _respawnComb = false;
            if (s.Quests.Stage(QMain) == 2 && !s.Inventory.Has("sisir")) SpawnComb(s);
        }
        var input = s.LastInput;
        if (input.Primary && !_flashPressedLast)
        {
            s.FlashlightOn = !s.FlashlightOn;
            s.PlaySound(SoundIds.Flashlight, null, 0.70f, s.FlashlightOn ? 1.05f : 0.90f);
        }
        _flashPressedLast = input.Primary;

        var pp = s.World.Get<Transform>(s.Player).Position;
        float playerYaw = s.World.Get<CharacterBody>(s.Player).Yaw;

        // Fainted: fade out, wake up at the watch hut.
        if (_faintTimer > 0)
        {
            _faintTimer -= dt;
            s.ScreenFade = MathX.Clamp01(_faintTimer > 1.5f ? (3 - _faintTimer) / 1.5f : _faintTimer / 1.5f);
            if (_faintTimer < 1.5f && _fear > 0.5f)
            {
                ref var t = ref s.World.Get<Transform>(s.Player);
                t.Position = s.Terrain.Snap(_ronda + new Vector3(-1.5f, 0, 2.5f));
                _fear = 0.35f;
                s.ShowToast(id ? "Kamu pingsan... dan bangun di pos ronda. Pak Hansip mengipasimu." : "You fainted... and woke up at the watch hut. Pak Hansip is fanning you.");
            }
            return;
        }
        s.ScreenFade = 0;

        // ---- Fear model: darkness and ghosts raise it; lights and friends lower it ----
        float light = 0;
        s.World.Query<Transform, PointLight>((Entity e, ref Transform t, ref PointLight l) =>
        {
            float d = MathX.DistanceXZ(t.Position, pp);
            if (d < l.Radius) light = MathF.Max(light, 1 - d / l.Radius);
        });
        int friends = 0;
        foreach (var c in s.Companions) if (s.World.IsAlive(c) && MathX.DistanceXZ(s.World.Get<Transform>(c).Position, pp) < 6) friends++;
        foreach (var c in s.AiPlayers) if (s.World.IsAlive(c) && MathX.DistanceXZ(s.World.Get<Transform>(c).Position, pp) < 6) friends++;
        float pocongDist = s.World.IsAlive(_pocong) ? MathX.DistanceXZ(s.World.Get<Transform>(_pocong).Position, pp) : 99;
        float kuntiDist = s.World.IsAlive(_kunti) && !s.World.Get<Renderable>(_kunti).Hidden ? MathX.DistanceXZ(s.World.Get<Transform>(_kunti).Position, pp) : 99;
        float rise = 0.012f + (pocongDist < 10 ? (10 - pocongDist) * 0.02f : 0) + (kuntiDist < 8 && !_ended ? 0.04f : 0) - (s.FlashlightOn ? 0.008f : 0);
        float calm = light * 0.12f + friends * 0.03f;
        _fear = MathX.Clamp01(_fear + (rise - calm) * dt * (_ended ? 0 : 1));
        if (_fear >= 1f)
        {
            _faintTimer = 3f;
            s.ShakeRequest = 1f;
            return;
        }
        _calmTime = _fear < 0.25f ? _calmTime + dt : 0;

        // ---- Pocong behaviour: patrol, chase when close in the dark, dazzled by the flashlight ----
        UpdatePocong(s, dt, pp, playerYaw, pocongDist, light);

        // ---- Kuntilanak: drifts between banyan trees, sobs, calms once the comb is found ----
        UpdateKunti(s, dt, pp, kuntiDist);

        // ---- Fear Director: if the player is calm for a while, stage a scare; if terrified, ease off ----
        _directorTimer -= dt;
        if (_directorTimer <= 0 && !_ended)
        {
            _directorTimer = s.Rng.Range(25f, 45f);
            if (_calmTime > 20)
            {
                int scare = s.Rng.Range(0, 3);
                if (scare == 0 && s.World.IsAlive(_pocong))
                {
                    // the pocong appears behind the player
                    var behind = pp - MathX.Forward(playerYaw) * 9f;
                    s.World.Get<Transform>(_pocong).Position = s.Terrain.Snap(s.Nav.NearestWalkable(behind));
                    s.ShakeRequest = 0.4f;
                    s.PlaySound(SoundIds.Scare, null, 0.72f);
                }
                else if (scare == 1) { s.PlaySound(SoundIds.GhostWhisper, null, 0.65f); s.ShowToast(id ? "Hihihihi... (suara tawa dari arah beringin)" : "Hee-hee-hee... (laughter from the banyan)"); }
                else { s.PlaySound(SoundIds.Scare, null, 0.58f); s.ShowToast(id ? "Kursi goyang bergerak sendiri..." : "The rocking chair moves by itself..."); }
                _fear = MathX.Clamp01(_fear + 0.2f);
            }
        }
    }

    private void UpdatePocong(GameSession s, float dt, Vector3 pp, float playerYaw, float dist, float playerLight)
    {
        if (!s.World.IsAlive(_pocong)) return;
        ref var ai = ref s.World.Get<AiAgent>(_pocong);
        ref var t = ref s.World.Get<Transform>(_pocong);
        if (_ended) { s.World.Get<Renderable>(_pocong).Hidden = true; ai.Goal = AgentGoal.Idle; return; }

        // Flashlight beam: within 12 m and ~25 degrees of where the player faces.
        if (s.FlashlightOn && dist < 12)
        {
            var to = Vector3.Normalize(new Vector3(t.Position.X - pp.X, 0, t.Position.Z - pp.Z) + new Vector3(1e-4f, 0, 0));
            if (Vector3.Dot(to, MathX.Forward(playerYaw)) > 0.9f && _stunTimer <= 0)
            {
                _stunTimer = 3.5f;
                s.PlaySound(SoundIds.GhostStun, t.Position, 0.80f);
                s.Bubbles.Show(_pocong, Loc.Current == Language.Indonesian ? "Silauuu!" : "Too bright!", s.Time, 1.6f, "Pocong");
            }
        }
        if (_stunTimer > 0)
        {
            _stunTimer -= dt;
            var away = t.Position - pp; away.Y = 0;
            ai.Goal = AgentGoal.GoTo;
            ai.TargetPos = s.Nav.NearestWalkable(t.Position + Vector3.Normalize(away + new Vector3(1e-3f, 0, 0)) * 6f);
            ai.Sprint = true;
            return;
        }
        if (dist < 9 && playerLight < 0.35f)
        {
            ai.Goal = AgentGoal.Chase;
            ai.TargetPos = pp;
            ai.Sprint = dist < 5;
            if (dist < 1.3f)
            {
                // "Boo!" — pushes the player back and spikes fear; never damages.
                _fear = MathX.Clamp01(_fear + 0.35f);
                s.ShakeRequest = 0.8f;
                s.PlaySound(SoundIds.Scare, t.Position, 0.85f);
                ref var pb = ref s.World.Get<CharacterBody>(s.Player);
                var push = Vector3.Normalize(new Vector3(pp.X - t.Position.X, 0, pp.Z - t.Position.Z) + new Vector3(1e-3f, 0, 0));
                pb.Velocity = push * 7f + new Vector3(0, 4f, 0);
                CharacterMotor.PlayEmote(ref pb, Emotes.Panic, 1.5f);
                _stunTimer = 2.5f;
            }
            return;
        }
        // patrol
        var wp = s.Terrain.Snap(_pocongPatrol[_patrolIndex]);
        if (MathX.DistanceXZ(t.Position, wp) < 1.5f) _patrolIndex = (_patrolIndex + 1) % _pocongPatrol.Length;
        ai.Goal = AgentGoal.GoTo;
        ai.TargetPos = wp;
        ai.Sprint = false;
    }

    private void UpdateKunti(GameSession s, float dt, Vector3 pp, float dist)
    {
        if (!s.World.IsAlive(_kunti)) return;
        ref var t = ref s.World.Get<Transform>(_kunti);
        ref var b = ref s.World.Get<CharacterBody>(_kunti);
        ref var r = ref s.World.Get<Renderable>(_kunti);
        bool hasComb = s.Inventory.Has("sisir");
        s.World.Get<Interactable>(_kunti).Enabled = hasComb && !_ended;
        if (_ended)
        {
            // rising peacefully
            t.Position += new Vector3(0, dt * 0.6f, 0);
            if (t.Position.Y > s.Terrain.HeightAt(t.Position.X, t.Position.Z) + 8) r.Hidden = true;
            return;
        }
        b.Yaw = MathX.LerpAngle(b.Yaw, MathX.YawTowards(t.Position, pp), dt * 2);
        _kuntiMoveTimer -= dt;
        if (!hasComb && (dist < 4.5f || _kuntiMoveTimer <= 0))
        {
            // drifts to another tree (vanish → reappear)
            _kuntiTree = (_kuntiTree + 1 + s.Rng.Range(0, 2)) % _kuntiTrees.Length;
            t.Position = s.Terrain.Snap(_kuntiTrees[_kuntiTree]);
            _kuntiMoveTimer = s.Rng.Range(18f, 30f);
            s.Bubbles.Show(_kunti, Loc.Current == Language.Indonesian ? "Hiks... sisirku..." : "Sob... my comb...", s.Time, 3f, "???");
        }
        else if (s.Rng.Chance(dt * 0.05f))
            s.Bubbles.Show(_kunti, "Hihihi...", s.Time, 2f, "???");
    }

    public bool OnInteract(GameSession s, Entity actor, Entity target)
    {
        if (actor != s.Player) return false;
        bool id = Loc.Current == Language.Indonesian;
        if (target == _kunti && s.Inventory.Has("sisir"))
        {
            s.Dialogue.Begin(_kunti, "Mbak Kunti", id ? "Penghuni Rumah Kosong" : "Resident of the Empty House", false);
            s.Dialogue.Say(id ? "Itu... sisir Ibu. Kamu menemukannya?" : "That's... Mother's comb. You found it?");
            s.Dialogue.Say(id ? "Maaf sudah bikin kalian takut. Aku cuma rindu nyanyian Ibu sambil menyisir rambutku." : "Sorry for scaring everyone. I just missed Mother singing while combing my hair.");
            s.Dialogue.Say(id ? "Terima kasih. Sekarang aku bisa tenang. Sampaikan salamku untuk Pak Hansip... bilang dia nggak usah merem lagi." : "Thank you. Now I can rest. Tell Pak Hansip he doesn't need to keep his eyes shut anymore.");
            s.Inventory.Take("sisir");
            s.Quests.Advance(QMain);
            s.PlaySound(SoundIds.ManasikComplete, null, 0.85f);
            _ended = true;
            _fear = 0;
            s.World.Query<CharacterBody, Actor>((Entity e, ref CharacterBody b, ref Actor a) => { if (a.Faction != Faction.Ghost) CharacterMotor.PlayEmote(ref b, Emotes.Cheer, 3f); });
            return true;
        }
        if (s.World.TryGet<SceneId>(target, out var sid) && s.Scene.Find(sid.Value)?.Prefab == "meja_ritual")
        {
            s.Dialogue.Begin(target, id ? "Meja Kayu Tua" : "Old Wooden Table", "", false);
            if (s.Quests.Stage(QMain) == 1)
            {
                s.Dialogue.Say(id ? "Kamu susun petunjuknya: foto gadis menyisir rambut, surat pindahan, melati, dan kunci rumah." : "You lay out the clues: a photo of a girl combing her hair, a moving letter, jasmine, and the house key.");
                s.Dialogue.Say(id ? "Suratnya bilang: \"Sisir Ibu tertinggal di bawah jendela.\" Coba cari di dekat rumah kosong!" : "The letter says: \"Mother's comb was left under the window.\" Search near the empty house!");
                s.Quests.Advance(QMain);
                SpawnComb(s);
            }
            else s.Dialogue.Say(id ? "Meja tua penuh lilin. Sepertinya cocok untuk menyusun petunjuk." : "An old table covered in candles. A good spot to lay out clues.");
            return true;
        }
        return false;
    }

    private void SpawnComb(GameSession s)
    {
        if (_combSpawned) return;
        _combSpawned = true;
        var house = s.Places.GetValueOrDefault("rumah_kosong", new Vector3(0, 0, 22));
        s.SpawnPrefab("lilin", house + new Vector3(3.5f, 0, -4.6f), 0, "sisir");
    }

    public void OnCollected(GameSession s, Entity collector, Entity item, string itemId)
    {
        bool id = Loc.Current == Language.Indonesian;
        if (ClueItems.Contains(itemId))
        {
            _clues++;
            // AI teammates bring clues to the team bag.
            if (collector != s.Player && !s.Companions.Contains(collector)) s.Inventory.Add(itemId);
            string who = collector == s.Player ? (id ? "Kamu" : "You") : s.World.TryGet<Named>(collector, out var n) ? n.Value : "AI";
            s.ShowToast(id ? $"{who} menemukan petunjuk ({_clues}/4)" : $"{who} found a clue ({_clues}/4)");
            s.Quests.Advance(QMain, 1, onlyStage: 0);
        }
        else if (itemId == "sisir")
        {
            if (collector != s.Player && !s.Companions.Contains(collector)) s.Inventory.Add("sisir");
            s.Quests.Advance(QMain, 1, onlyStage: 2);
        }
    }

    public void GetMeters(GameSession s, List<HudMeter> meters)
    {
        bool id = Loc.Current == Language.Indonesian;
        meters.Add(new HudMeter(id ? "Ketakutan" : "Fear", _fear, _fear > 0.75f ? MeterTone.Danger : _fear > 0.45f ? MeterTone.Warning : MeterTone.Neutral));
        meters.Add(new HudMeter(id ? "Senter" : "Flashlight", s.FlashlightOn ? 1 : 0, s.FlashlightOn ? MeterTone.Good : MeterTone.Neutral, s.FlashlightOn ? Loc.T("common.on") : Loc.T("common.off")));
    }

    public string? Status(GameSession s)
    {
        bool id = Loc.Current == Language.Indonesian;
        if (_ended) return id ? "Malam ini kampung tenang. Terima kasih, penyelidik!" : "The kampung is peaceful tonight. Thank you, investigator!";
        return _stunTimer > 0 ? (id ? "Pocong kesilauan!" : "The pocong is dazzled!") : null;
    }

    public Vector3? NearestThreat(GameSession s, Vector3 from, float range)
    {
        if (_ended || !s.World.IsAlive(_pocong) || _stunTimer > 0) return null;
        var p = s.World.Get<Transform>(_pocong).Position;
        return MathX.DistanceXZ(p, from) < range ? p : null;
    }

    public bool TryCustomGoal(GameSession s, Entity agent, ref AiAgent ai, in Transform t, out Vector3 target)
    {
        target = default;
        // AI investigators bring the team to the table once all clues are found.
        if (ai.Kind == AgentKind.AiPlayer && s.Quests.Stage(QMain) == 1)
        {
            target = s.Terrain.Snap(_altar + new Vector3(1.5f, 0, -1.5f));
            return true;
        }
        return false;
    }

    public void Save(Dictionary<string, string> state)
    {
        state["fear"] = _fear.ToString(System.Globalization.CultureInfo.InvariantCulture);
        state["clues"] = _clues.ToString();
        state["comb"] = _combSpawned ? "1" : "0";
        state["ended"] = _ended ? "1" : "0";
    }

    public void Load(Dictionary<string, string> state)
    {
        if (state.TryGetValue("fear", out var f)) float.TryParse(f, System.Globalization.CultureInfo.InvariantCulture, out _fear);
        if (state.TryGetValue("clues", out var c)) int.TryParse(c, out _clues);
        _ended = state.GetValueOrDefault("ended") == "1";
        _respawnComb = state.GetValueOrDefault("comb") == "1";
    }

    // Exposed for tests/HUD
    public float Fear => _fear;
}
