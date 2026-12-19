using System.Numerics;
using Akamsi.AI;
using Akamsi.AI.Llm;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Engine.World;
using Akamsi.Physics;
using Akamsi.Scripting;
using Akamsi.Scripting.Compilation;

namespace Akamsi.Gameplay;

/// <summary>Tags a character entity as one of the player's companions or an AI player.</summary>
public struct CompanionInfo { public CompanionRole Role; public int Slot; }

/// <summary>Links a dynamic prop to its physics body.</summary>
public struct PhysicsProp { public int Body; public float Radius; }

/// <summary>Links an entity to the scene character definition it was spawned from.</summary>
public struct CharacterRef { public string Id; }

/// <summary>
/// One running game: ECS world, terrain, collision, physics, environment, AI, scripts, quests and dialogue.
/// The session is renderer-independent: the Player app, Studio playtest and the dedicated server all drive it.
/// </summary>
public sealed class GameSession : IAiGameHooks, IDisposable
{
    public World World { get; } = new();
    public EventBus Events { get; } = new();
    public SceneDocument Scene { get; private set; } = null!;
    public Terrain Terrain { get; private set; } = null!;
    public CollisionWorld Collision { get; } = new();
    public EnvironmentState Env { get; private set; } = null!;
    public PhysicsWorld Physics { get; private set; } = null!;
    public NavGrid Nav { get; private set; } = null!;
    public AiSystem Ai { get; private set; } = null!;
    public ScriptRuntime Scripts { get; } = new();
    public ScriptCompileResult? ScriptResult { get; private set; }
    public QuestBook Quests { get; } = new();
    public DialogueState Dialogue { get; } = new();
    public BubbleList Bubbles { get; } = new();
    public Inventory Inventory { get; private set; } = new();
    public CharacterCatalog Characters { get; } = new();
    public ItemCatalog Items { get; } = new();
    public IGameMode Mode { get; }
    public SessionOptions Options { get; }
    public NpcDialogueGenerator DialogueGenerator { get; }
    public Entity Player { get; private set; } = Entity.Null;
    public List<Entity> Companions { get; } = [];
    public List<Entity> AiPlayers { get; } = [];
    public Vector3 SpawnPoint { get; private set; }
    public float Time { get; private set; }
    public double PlayTime { get; private set; }
    /// <summary>Soft offline currency earned this session (never premium; synced only as a local stat).</summary>
    public long Coins { get; set; }
    public Entity InteractTarget { get; private set; } = Entity.Null;
    /// <summary>The local player's input this frame (modes read buttons like Primary).</summary>
    public InputState LastInput { get; private set; }
    /// <summary>Handheld flashlight (rendered as a spot light by the view).</summary>
    public bool FlashlightOn { get; set; }
    /// <summary>Camera shake request for the view (0..1), consumed each frame.</summary>
    public float ShakeRequest { get; set; }
    /// <summary>Full-screen fade (0..1) requested by the mode, e.g. fainting.</summary>
    public float ScreenFade { get; set; }
    /// <summary>Active ambient soundscape profile (set by game modes, e.g. manasik_haram, kampung, malam_jumat).</summary>
    public string AmbienceProfile { get; set; } = "";
    public string? InteractPrompt { get; private set; }
    public FastRandom Rng;
    public readonly Dictionary<string, Vector3> Places = new(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<int, Entity> BySceneId = new();
    public readonly Dictionary<string, int> ScheduleIds = new(StringComparer.OrdinalIgnoreCase);
    public event Action<string>? Toast;

    private readonly List<Vector3> _playerPositions = [];
    private readonly List<Entity> _scratch = [];
    private readonly Dictionary<int, ScriptInstance> _scriptByEntity = new();
    private readonly HashSet<int> _nearScripts = [];
    private int _lastHour = -1;
    private CancellationTokenSource? _dialogueCts;

    public GameSession(IGameMode mode, SessionOptions? options = null)
    {
        GameStrings.Register();
        Mode = mode;
        Options = options ?? new SessionOptions();
        Rng = new FastRandom(Options.Seed);
        DialogueGenerator = new NpcDialogueGenerator(Options.GenerativeDialogue ? Options.DialogueProvider : null);
        Events.Subscribe<AiBark>(OnBark);
        Quests.Changed += OnQuestChanged;
        Scripts.Faulted += (inst, msg) => Toast?.Invoke(Loc.T("script.faulted", inst.TypeName, msg));
    }

    public void ShowToast(string text) => Toast?.Invoke(text);

    /// <summary>Publishes a 100% offline sound cue (spatialized when <paramref name="position"/> is given).</summary>
    public void PlaySound(string id, Vector3? position = null, float volume = 1f, float pitch = 1f)
        => Events.Publish(new SoundCue(id, position, volume, pitch));

    /// <summary>
    /// Set by a mode to move the party to another scene (e.g. the next manasik station). The host (Player/Studio)
    /// disposes this session and loads a new one with the same options and the returned mode.
    /// </summary>
    public IGameMode? TravelTo { get; set; }

    // =====================================================================================
    // Loading
    // =====================================================================================

    /// <summary>Builds the whole world from a scene document.</summary>
    public void Load(SceneDocument? scene = null)
    {
        Scene = scene ?? Mode.CreateScene();
        Terrain = new Terrain(Scene.Terrain);
        Env = EnvironmentState.From(Scene.Environment);
        Collision.Clear();
        Collision.BoundsHalfExtent = Terrain.HalfExtent - 2;
        Mode.Register(this);

        // First pass: static objects (collision needed before nav)
        foreach (var obj in Scene.Objects) SpawnObject(obj);
        // Real building footprints (OpenStreetMap) and scene shapes block movement; roofs and canopies don't.
        foreach (var b in Terrain.Buildings)
        {
            if (!b.Solid || b.Ring.Length < 6) continue;
            float baseY = Akamsi.Engine.Geo.GeoGeometry.BaseHeight(Terrain, b.Ring);
            Collision.AddPolygon(b.Ring, baseY + b.MinHeight, baseY + b.Height, holes: b.Holes);
        }

        Nav = new NavGrid(Terrain, Collision, Terrain.Geo is not null ? 2f : 1f);
        Ai = new AiSystem(Nav, this) { Events = Events };
        foreach (var (id, sched) in _pendingSchedules) ScheduleIds[id] = Ai.AddSchedule(sched);
        _pendingSchedules.Clear();

        Physics = new PhysicsWorld();
        Physics.BuildStatic(Terrain, Collision);
        World.Query<Transform, PhysicsProp>((Entity e, ref Transform t, ref PhysicsProp p) =>
            p.Body = Physics.AddBall(t.Position + new Vector3(0, p.Radius + 0.05f, 0), p.Radius, 0.45f));

        // Characters (need AI)
        foreach (var obj in Scene.Objects)
        {
            var def = PrefabCatalog.Get(obj.Prefab);
            if (def is null || !(obj.Prefab is "npc" or "ai_bot")) continue;
            SpawnSceneCharacter(obj);
        }

        SpawnPlayer();
        SpawnCompanions();
        LoadScripts();
        Mode.Start(this);
        Log.Info("Session", $"Loaded '{Scene.Name}': {World.EntityCount} entities, {Collision.Obstacles.Count} obstacles, {Nav.BlockedCount()} blocked nav cells.");
    }

    private readonly List<(string, Schedule)> _pendingSchedules = [];

    /// <summary>Registers a daily schedule for NPCs (call from <see cref="IGameMode.Register"/>).</summary>
    public void AddSchedule(Schedule s)
    {
        if (Ai is null) _pendingSchedules.Add((s.Id, s));
        else ScheduleIds[s.Id] = Ai.AddSchedule(s);
    }

    private void SpawnObject(SceneObject obj)
    {
        int prefabIndex = PrefabCatalog.IndexOf(obj.Prefab);
        if (prefabIndex < 0) { Log.Warn("Session", $"Unknown prefab '{obj.Prefab}' on object {obj.Id}."); return; }
        var def = PrefabCatalog.Get(prefabIndex);
        if (obj.Properties.TryGetValue("place", out var place)) Places[place] = obj.Position;
        if (obj.Prefab == "spawn_player") { SpawnPoint = obj.Position; return; }
        if (obj.Prefab is "npc" or "ai_bot") return;

        var pos = obj.Position;
        if (!obj.Properties.ContainsKey("noSnap")) pos.Y = Terrain.HeightAt(pos.X, pos.Z) + pos.Y;
        var t = Transform.At(pos, obj.Yaw, obj.Scale);
        var e = World.Create(t);
        World.Add(e, new Renderable { PrefabIndex = prefabIndex, Tint = obj.Tint });
        World.Add(e, new SceneId { Value = obj.Id });
        World.Add(e, new Named { Value = string.IsNullOrEmpty(obj.Name) ? def.Name : obj.Name });
        BySceneId[obj.Id] = e;

        if (def.Collider != Vector3.Zero && !def.Dynamic)
        {
            var he = def.Collider * obj.Scale;
            World.Add(e, new StaticCollider { HalfExtents = he, Yaw = obj.Yaw, IsCircle = def.CircleCollider });
            Collision.Add(new Obstacle(pos + new Vector3(0, he.Y, 0), he, obj.Yaw, def.CircleCollider, obj.Id));
        }
        if (def.Light is PointLight light) World.Add(e, light);
        if (def.Dynamic) World.Add(e, new PhysicsProp { Radius = MathF.Max(0.12f, def.Collider.X * obj.Scale) });

        if (obj.Properties.TryGetValue("item", out var itemId))
        {
            World.Add(e, new Collectible { ItemId = Items.IndexOf(itemId), Amount = obj.Properties.TryGetValue("amount", out var a) && int.TryParse(a, out int n) ? n : 1 });
            World.Add(e, new Interactable { Kind = InteractKind.Pickup, Radius = 1.8f, PromptKey = "hud.pickup", Enabled = true });
            ref var r = ref World.Get<Renderable>(e);
            r.Bob = 0.08f;
        }
        else if (obj.Dialogue is not null || obj.Script is not null || obj.Properties.ContainsKey("interact"))
        {
            var kind = obj.Properties.TryGetValue("interact", out var k) && Enum.TryParse<InteractKind>(k, true, out var ik) ? ik : InteractKind.Use;
            World.Add(e, new Interactable { Kind = kind, Radius = MathF.Max(2.2f, def.Collider.X * obj.Scale + 1.4f), PromptKey = "hud.use", Enabled = true });
        }
    }

    private void SpawnSceneCharacter(SceneObject obj)
    {
        obj.Properties.TryGetValue("character", out var charId);
        var def = Characters.Get(charId);
        bool bot = obj.Prefab == "ai_bot";
        var look = def?.Look ?? Looks.Random((ulong)obj.Id * 7919 + 3);
        string name = def?.Name ?? (string.IsNullOrEmpty(obj.Name) ? "Warga" : obj.Name);
        var kind = bot ? AgentKind.AiPlayer : def?.Kind ?? AgentKind.Villager;
        var faction = bot ? Faction.Bot : def?.Faction ?? Faction.Villager;
        var e = SpawnCharacter(obj.Position, obj.Yaw, look, name, faction, isAi: true);
        World.Add(e, new SceneId { Value = obj.Id });
        if (charId is not null) World.Add(e, new CharacterRef { Id = charId });
        BySceneId[obj.Id] = e;
        int schedule = def?.Schedule is { } s && ScheduleIds.TryGetValue(s, out int si) ? si : -1;
        var ai = Ai.CreateAgent(kind, def?.Personality ?? Personality.Santai, Options.AiDifficulty, Terrain.Snap(obj.Position), (ulong)(obj.Id * 31 + 5), schedule);
        World.Add(e, ai);
        if (!bot) World.Add(e, new Interactable { Kind = InteractKind.Talk, Radius = 2.4f, PromptKey = "hud.talk", Enabled = true });
        if (def?.SpeedMultiplier is float sm && sm != 1f)
        {
            ref var b = ref World.Get<CharacterBody>(e);
            b.WalkSpeed *= sm; b.RunSpeed *= sm;
        }
        if (faction == Faction.Ghost) World.Get<Renderable>(e).Bob = 0.15f;
    }

    /// <summary>Creates a character entity (no AI attached).</summary>
    public Entity SpawnCharacter(Vector3 position, float yaw, Appearance look, string name, Faction faction, bool isAi)
    {
        var p = Terrain.Snap(position);
        var t = Transform.At(p, yaw);
        var e = World.Create(t);
        var body = CharacterBody.Default(yaw);
        if (look.Body == BodyShape.Child) { body.Height = 1.25f; body.Radius = 0.3f; }
        World.Add(e, body);
        World.Add(e, look);
        World.Add(e, new Named { Value = name });
        World.Add(e, new Actor { Faction = faction, IsAi = isAi, CharacterId = -1 });
        World.Add(e, new Renderable { PrefabIndex = -1, Tint = Vector3.One });
        World.Add(e, new Health { Current = 100, Max = 100 });
        return e;
    }

    private void SpawnPlayer()
    {
        var look = new Appearance
        {
            Skin = Looks.Skins[1], Hair = Looks.Hairs[0], Shirt = Looks.Hex(0xF5C542), Pants = Looks.Hex(0x1F2A3A), Accent = Looks.Hex(0x2F7D5C),
            HairStyle = HairStyle.Spiky, Outfit = OutfitStyle.Jacket, Body = BodyShape.Average,
        };
        Player = SpawnCharacter(SpawnPoint, 0, look, Options.PlayerName, Faction.Player, isAi: false);
        World.Add(Player, new PlayerTag { LocalIndex = 0, NetworkId = -1 });
    }

    private void SpawnCompanions()
    {
        int slot = 0;
        foreach (var c in Options.Companions)
        {
            var off = new Vector3(MathF.Cos(slot * 2.1f) * 2.2f, 0, -1.5f - slot);
            var look = Looks.Random((ulong)(1000 + slot * 17) + (ulong)c.Name.Length);
            var e = SpawnCharacter(SpawnPoint + off, 0, look, c.Name, Faction.Companion, isAi: true);
            var ai = Ai.CreateAgent(AgentKind.Companion, c.Personality, c.Difficulty, SpawnPoint, (ulong)(77 + slot));
            ai.Role = c.Role;
            ai.Leader = Player;
            World.Add(e, ai);
            World.Add(e, new CompanionInfo { Role = c.Role, Slot = slot });
            Companions.Add(e);
            slot++;
        }
        for (int i = 0; i < Options.AiPlayers; i++)
        {
            var off = new Vector3(-3 + i * 2f, 0, 3);
            var look = Looks.Random((ulong)(5000 + i * 131));
            string name = $"Bot {AiPlayerNames[i % AiPlayerNames.Length]}";
            var e = SpawnCharacter(SpawnPoint + off, 0, look, name, Faction.Bot, isAi: true);
            var personality = (Personality)(i * 3 % 8);
            var ai = Ai.CreateAgent(AgentKind.AiPlayer, personality, Options.AiDifficulty, SpawnPoint, (ulong)(901 + i * 13));
            World.Add(e, ai);
            AiPlayers.Add(e);
        }
    }

    private static readonly string[] AiPlayerNames = ["Joko", "Rina", "Bayu", "Lilis", "Asep", "Mega", "Fajar", "Wulan"];

    private void LoadScripts()
    {
        Scripts.Clear();
        _scriptByEntity.Clear();
        if (Scene.Scripts.Count == 0) return;
        ScriptResult = Scripts.Load(Scene.Scripts.Select(s => (s.Name, s.Source)));
        if (!ScriptResult.Success)
        {
            foreach (var d in ScriptResult.Diagnostics.Where(d => d.IsError).Take(5)) Log.Warn("Script", d.ToString());
            Toast?.Invoke(Loc.T("script.faulted", "scene", ScriptResult.Diagnostics.FirstOrDefault(d => d.IsError)?.Message ?? "?"));
            return;
        }
        foreach (var obj in Scene.Objects)
        {
            if (obj.Script is null || !BySceneId.TryGetValue(obj.Id, out var e)) continue;
            var host = new ScriptHost(this, e);
            var inst = Scripts.Instantiate(obj.Script, e.Id, host.Bind);
            if (inst is null) { Log.Warn("Script", $"Script type '{obj.Script}' not found for object {obj.Id}."); continue; }
            World.Add(e, new ScriptRef { Instance = Scripts.Instances.Count - 1 });
            _scriptByEntity[e.Id] = inst;
        }
    }

    // =====================================================================================
    // Update
    // =====================================================================================

    /// <summary>Advances the simulation. <paramref name="playerInput"/> drives the local player.</summary>
    public void Update(float dt, in InputState playerInput, bool simulatePlayer = true)
    {
        dt = MathF.Min(dt, 0.1f);
        Time += dt;
        LastInput = playerInput;
        PlayTime += dt;
        Env.Update(dt);

        _playerPositions.Clear();
        if (World.IsAlive(Player)) _playerPositions.Add(World.Get<Transform>(Player).Position);
        Ai.Update(World, dt, Env, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_playerPositions));

        if (World.IsAlive(Player))
        {
            ref var pt = ref World.Get<Transform>(Player);
            ref var pb = ref World.Get<CharacterBody>(Player);
            var input = playerInput;
            if (Dialogue.Open) { input.Move = Vector2.Zero; input.Jump = false; input.Sprint = false; }
            if (simulatePlayer) CharacterMotor.Step(ref pt, ref pb, input, dt, Terrain, Collision);
            if (input.EmoteRequest > 0) CharacterMotor.PlayEmote(ref pb, (byte)input.EmoteRequest);
            if (input.CompanionCommand > 0) CommandCompanions((AiCommand)input.CompanionCommand);
        }

        // AI characters move with the same motor and rules as humans.
        World.Query<AiAgent, Transform, CharacterBody>(StepAiCharacter);

        StepPhysics(dt);
        UpdateInteraction(playerInput);
        UpdateScripts(dt);
        Mode.Update(this, dt);
        Bubbles.Update(Time);
        if (Dialogue.Open) Dialogue.Reveal += dt * 45f;
    }

    private float _stepDt;
    private void StepAiCharacter(Entity e, ref AiAgent ai, ref Transform t, ref CharacterBody b)
    {
        var input = Ai.InputFor(e);
        float speedMul = ai.Kind == AgentKind.AiPlayer ? AiNames.Tuning(ai.Difficulty).SpeedFactor : 1f;
        if (Dialogue.Open && Dialogue.Speaker == e) { input.Move = Vector2.Zero; b.Yaw = MathX.LerpAngle(b.Yaw, MathX.YawTowards(t.Position, World.Get<Transform>(Player).Position), 0.2f); }
        CharacterMotor.Step(ref t, ref b, input, _stepDt, Terrain, Collision, speedMul);
        if (input.EmoteRequest > 0) CharacterMotor.PlayEmote(ref b, (byte)input.EmoteRequest);
    }

    private void StepPhysics(float dt)
    {
        _stepDt = dt;
        // characters kick balls/props
        World.Query<Transform, CharacterBody>((Entity e, ref Transform t, ref CharacterBody b) =>
            Physics.PushFromCharacter(t.Position, b.Velocity, b.Radius, b.AnimSpeed01 > 0.7f ? 1.6f : 1f));
        Physics.Update(dt);
        World.Query<Transform, PhysicsProp>((Entity e, ref Transform t, ref PhysicsProp p) =>
        {
            Physics.GetPose(p.Body, out var pos, out var rot);
            t.Position = pos - new Vector3(0, p.Radius, 0);
            t.Rotation = rot;
            if (pos.Y < Terrain.WaterLevel - 6 || !Terrain.InBounds(pos.X, pos.Z))
                Physics.SetPose(p.Body, Terrain.Snap(SpawnPoint) + new Vector3(0, 2, 4), Vector3.Zero);
        });
    }

    public void CommandCompanions(AiCommand cmd)
    {
        foreach (var c in Companions)
        {
            if (!World.IsAlive(c)) continue;
            ref var ai = ref World.Get<AiAgent>(c);
            ai.Command = cmd;
            string key = cmd switch { AiCommand.Wait => "bark.wait", AiCommand.Fetch or AiCommand.Help => "bark.fetch", AiCommand.Retreat => "bark.retreat", _ => "bark.follow" };
            Bubbles.Show(c, GameStrings.Variant(key, Rng), Time, 1.8f, World.Get<Named>(c).Value, true);
        }
        Toast?.Invoke($"{Loc.T("hud.companions")}: {Loc.T(AiNames.Key(cmd))}");
    }

    // =====================================================================================
    // Interaction & dialogue
    // =====================================================================================

    private void UpdateInteraction(in InputState input)
    {
        InteractTarget = Entity.Null;
        InteractPrompt = null;
        if (!World.IsAlive(Player) || Dialogue.Open)
        {
            if (Dialogue.Open && input.Interact && !Dialogue.ShowingChoices) Dialogue.Next();
            return;
        }
        var pp = World.Get<Transform>(Player).Position;
        float yaw = World.Get<CharacterBody>(Player).Yaw;
        var fwd = MathX.Forward(yaw);
        float best = float.MaxValue;
        Entity bestE = Entity.Null;
        World.Query<Transform, Interactable>((Entity e, ref Transform t, ref Interactable it) =>
        {
            if (!it.Enabled || e == Player) return;
            float d = MathX.DistanceXZ(t.Position, pp);
            if (d > it.Radius) return;
            var to = Vector3.Normalize(new Vector3(t.Position.X - pp.X, 0, t.Position.Z - pp.Z) + new Vector3(1e-4f, 0, 0));
            float score = d - Vector3.Dot(to, fwd) * 0.8f;
            if (score < best) { best = score; bestE = e; }
        });
        if (bestE == Entity.Null) return;
        InteractTarget = bestE;
        var inter = World.Get<Interactable>(bestE);
        string name = World.TryGet<Named>(bestE, out var n) ? n.Value : "?";
        if (World.TryGet<Collectible>(bestE, out var col) && col.ItemId >= 0) name = Items.Get(col.ItemId).Name.ToString();
        InteractPrompt = Loc.T(inter.PromptKey, name);
        if (input.Interact) Interact(Player, bestE);
    }

    /// <summary>Performs an interaction (players and AI use the same path).</summary>
    public void Interact(Entity actor, Entity target)
    {
        if (!World.IsAlive(target)) return;
        if (World.TryGet<Collectible>(target, out var col) && !col.Collected)
        {
            Collect(actor, target);
            return;
        }
        if (Mode.OnInteract(this, actor, target)) return;
        if (_scriptByEntity.TryGetValue(target.Id, out var inst) && actor == Player)
        {
            var player = new ScriptPlayer(this, actor);
            Scripts.Invoke(inst, b => b.OnInteract(player), "OnInteract");
            if (Dialogue.Open) return;
        }
        if (actor == Player) OpenDefaultDialogue(target);
    }

    public void Collect(Entity collector, Entity item)
    {
        ref var col = ref World.Get<Collectible>(item);
        if (col.Collected) return;
        col.Collected = true;
        string itemId = col.ItemId >= 0 ? Items.Get(col.ItemId).Id : "item";
        if (collector == Player || Companions.Contains(collector)) Inventory.Add(itemId, col.Amount);
        ref var r = ref World.Get<Renderable>(item);
        r.Hidden = true;
        ref var it = ref World.Get<Interactable>(item);
        it.Enabled = false;
        Mode.OnCollected(this, collector, item, itemId);
        var pos = World.TryGet<Transform>(item, out var itPos) ? itPos.Position : (Vector3?)null;
        PlaySound(itemId == "kerikil" ? SoundIds.ManasikPebblePick : SoundIds.Pickup, pos, collector == Player ? 0.9f : 0.45f);
        if (collector != Player && World.TryGet<Named>(collector, out var n))
            Bubbles.Show(collector, GameStrings.Variant("bark.found", Rng), Time, 1.8f, n.Value, true);
    }

    /// <summary>Opens the authored dialogue for a character or object.</summary>
    public void OpenDefaultDialogue(Entity target)
    {
        string name = World.TryGet<Named>(target, out var n) ? n.Value : "";
        CharacterDef? def = World.TryGet<CharacterRef>(target, out var cr) ? Characters.Get(cr.Id) : null;
        bool isAi = World.TryGet<Actor>(target, out var actor) && actor.IsAi && actor.Faction is Faction.Companion or Faction.Bot;
        var lines = new List<string>();
        if (def is not null) lines.AddRange(def.Lines.Select(l => l.ToString()));
        if (World.TryGet<SceneId>(target, out var sid) && Scene.Find(sid.Value)?.Dialogue is { Length: > 0 } authored)
            lines.AddRange(authored.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (lines.Count == 0) return;
        Dialogue.Begin(target, name, def?.Title.ToString() ?? "", isAi);
        int pick = Rng.Range(0, lines.Count);
        Dialogue.Say(lines[pick]);
        if (World.Has<AiAgent>(target)) CharacterMotor.PlayEmote(ref World.Get<CharacterBody>(target), Emotes.Wave, 1.2f);

        // Optional generative reply (online, opt-in). The authored line shows immediately and stays if anything fails.
        if (DialogueGenerator.Enabled && def is not null)
        {
            _dialogueCts?.Cancel();
            _dialogueCts = new CancellationTokenSource();
            var ctx = new NpcDialogueContext(def.Name, def.Persona,
                $"Jam {Env.Clock}, {(Env.IsNight ? "malam" : "siang")}. Misi aktif: {(Quests.Tracked is { } q ? Quests.Def(q)?.Title.ToString() : "-")}.",
                "(pemain menyapa)", def.Lines.Select(l => l.ToString()).ToList());
            Dialogue.Generating = true;
            var speaker = target;
            var token = _dialogueCts.Token;
            _ = Task.Run(async () =>
            {
                string reply = await DialogueGenerator.ReplyAsync(ctx, pick, token).ConfigureAwait(false);
                _pendingReplyBox = Tuple.Create(speaker, reply);
            }, token);
        }
    }

    private volatile Tuple<Entity, string>? _pendingReplyBox;

    /// <summary>Applies a finished generative reply on the main thread.</summary>
    public void PumpAsync()
    {
        if (_pendingReplyBox is { } r)
        {
            _pendingReplyBox = null;
            if (Dialogue.Open && Dialogue.Speaker == r.Item1)
            {
                Dialogue.Generating = false;
                if (!string.IsNullOrWhiteSpace(r.Item2)) Dialogue.Say(r.Item2);
            }
        }
    }

    public void ChooseDialogueOption(int index)
    {
        if (!Dialogue.ShowingChoices) return;
        string id = Dialogue.ChoiceId;
        var owner = Dialogue.Owner;
        int scriptEntity = Dialogue.OwnerScriptEntity;
        Dialogue.ClearChoices();
        Dialogue.ReplaceCurrent("", false);
        if (owner == DialogueOwner.Script && _scriptByEntity.TryGetValue(scriptEntity, out var inst))
        {
            var player = new ScriptPlayer(this, Player);
            Scripts.Invoke(inst, b => b.OnChoice(player, index), "OnChoice");
        }
        else Mode.OnChoice(this, id, index);
        if (Dialogue.Current.Length == 0 && Dialogue.Lines.Count == 0 && Dialogue.Choices.Length == 0) Dialogue.Close();
    }

    // =====================================================================================
    // Scripts
    // =====================================================================================

    private void UpdateScripts(float dt)
    {
        ScriptHost.DeltaTime = dt;
        Scripts.Update(dt);
        int hour = (int)Env.TimeOfDay;
        if (hour != _lastHour)
        {
            if (_lastHour >= 0)
                foreach (var inst in Scripts.Instances) Scripts.Invoke(inst, b => b.OnTimeChanged(hour), "OnTimeChanged");
            _lastHour = hour;
        }
        if (!World.IsAlive(Player) || _scriptByEntity.Count == 0) return;
        var pp = World.Get<Transform>(Player).Position;
        foreach (var (id, inst) in _scriptByEntity)
        {
            var e = FindById(id);
            if (e == Entity.Null) continue;
            bool near = MathX.DistanceXZ(World.Get<Transform>(e).Position, pp) < 4f;
            if (near && _nearScripts.Add(id))
            {
                var player = new ScriptPlayer(this, Player);
                Scripts.Invoke(inst, b => b.OnPlayerNear(player), "OnPlayerNear");
            }
            else if (!near) _nearScripts.Remove(id);
        }
    }

    public Entity FindById(int id)
    {
        foreach (var e in BySceneId.Values) if (e.Id == id) return e;
        foreach (var c in Companions) if (c.Id == id) return c;
        if (Player.Id == id) return Player;
        return Entity.Null;
    }

    public Entity FindByName(string name)
    {
        Entity found = Entity.Null;
        World.Query<Named>((Entity e, ref Named n) =>
        {
            if (found == Entity.Null && string.Equals(n.Value, name, StringComparison.OrdinalIgnoreCase)) found = e;
        });
        return found;
    }

    /// <summary>Spawns a prefab at runtime (scripts and game modes). Returns Entity.Null when the quota is reached.</summary>
    public Entity SpawnPrefab(string prefab, Vector3 position, float yaw = 0, string? itemId = null)
    {
        if (World.EntityCount > 4000) return Entity.Null;
        var obj = new SceneObject { Id = Scene.NextId++, Prefab = prefab, Position = position, Yaw = yaw, Name = "" };
        if (itemId is not null) obj.Properties["item"] = itemId;
        SpawnObject(obj);
        return BySceneId.GetValueOrDefault(obj.Id, Entity.Null);
    }

    // =====================================================================================
    // Barks, quests, rewards
    // =====================================================================================

    private void OnBark(AiBark bark)
    {
        if (!World.IsAlive(bark.Agent)) return;
        string name = World.TryGet<Named>(bark.Agent, out var n) ? n.Value : "";
        bool ai = World.TryGet<Actor>(bark.Agent, out var a) && a.Faction is Faction.Companion or Faction.Bot;
        Bubbles.Show(bark.Agent, GameStrings.Variant(bark.Key, Rng), Time, bark.Seconds, name, ai);
    }

    private void OnQuestChanged(QuestEvent ev)
    {
        var def = Quests.Def(ev.QuestId);
        if (def is null) return;
        if (ev.Completed)
        {
            Coins += def.RewardCoins;
            PlaySound(SoundIds.QuestComplete, null, 0.85f);
            Toast?.Invoke(Loc.T("quest.complete", def.Title.ToString()) + (def.RewardCoins > 0 ? "  " + Loc.T("quest.reward", def.RewardCoins) : ""));
        }
        else if (ev.Stage == 0 && Quests.States[ev.QuestId].Progress == 0) Toast?.Invoke(Loc.T("quest.new", def.Title.ToString()));
    }

    // =====================================================================================
    // AI hooks
    // =====================================================================================

    public Vector3 PlacePosition(string place, Vector3 fallback) => Places.TryGetValue(place, out var p) ? p : fallback;

    public Entity NearestFetchable(Vector3 from, float maxDistance, out Vector3 position)
    {
        Entity best = Entity.Null;
        float bestD = maxDistance;
        Vector3 bestP = default;
        World.Query<Transform, Collectible>((Entity e, ref Transform t, ref Collectible c) =>
        {
            if (c.Collected) return;
            float d = MathX.DistanceXZ(from, t.Position);
            if (d < bestD) { bestD = d; best = e; bestP = t.Position; }
        });
        position = bestP;
        return best;
    }

    public void OnFetched(Entity agent, Entity item)
    {
        if (World.IsAlive(item) && World.Has<Collectible>(item)) Collect(agent, item);
    }

    public Vector3? NearestThreat(Vector3 from, float range)
    {
        var fromMode = Mode.NearestThreat(this, from, range);
        if (fromMode is not null) return fromMode;
        Vector3? best = null;
        float bestD = range;
        World.Query<Transform, Actor>((Entity e, ref Transform t, ref Actor a) =>
        {
            if (a.Faction != Faction.Ghost) return;
            if (World.TryGet<Renderable>(e, out var r) && r.Hidden) return;
            float d = MathX.DistanceXZ(from, t.Position);
            if (d < bestD) { bestD = d; best = t.Position; }
        });
        return best;
    }

    public bool TryCustomGoal(Entity agent, ref AiAgent ai, in Transform t, out Vector3 target) => Mode.TryCustomGoal(this, agent, ref ai, t, out target);

    // =====================================================================================
    // Save / load
    // =====================================================================================

    public SaveState CaptureSave()
    {
        var s = new SaveState
        {
            GameId = Mode.Info.Id, SceneName = Scene.Name, TimeOfDay = Env.TimeOfDay, PlayTime = PlayTime, Coins = Coins,
            Inventory = new Dictionary<string, int>(Inventory.Items), Quests = Quests.States.ToDictionary(k => k.Key, v => v.Value), Tracked = Quests.Tracked,
        };
        if (World.IsAlive(Player))
        {
            var t = World.Get<Transform>(Player);
            s.PlayerPosition = [t.Position.X, t.Position.Y, t.Position.Z];
            s.PlayerYaw = World.Get<CharacterBody>(Player).Yaw;
        }
        World.Query<SceneId, Collectible>((Entity e, ref SceneId id, ref Collectible c) => { if (c.Collected) s.Collected.Add(id.Value); });
        Mode.Save(s.Mode);
        return s;
    }

    public void ApplySave(SaveState s)
    {
        Env.TimeOfDay = s.TimeOfDay;
        Env.Recompute();
        PlayTime = s.PlayTime;
        Coins = s.Coins;
        Inventory = new Inventory { Items = new Dictionary<string, int>(s.Inventory, StringComparer.OrdinalIgnoreCase) };
        Quests.States = new Dictionary<string, QuestState>(s.Quests, StringComparer.OrdinalIgnoreCase);
        Quests.Tracked = s.Tracked;
        if (s.PlayerPosition is { Length: 3 } pp && World.IsAlive(Player))
        {
            ref var t = ref World.Get<Transform>(Player);
            t.Position = new Vector3(pp[0], pp[1], pp[2]);
            ref var b = ref World.Get<CharacterBody>(Player);
            b.Yaw = s.PlayerYaw;
            b.Velocity = Vector3.Zero;
            foreach (var c in Companions) World.Get<Transform>(c).Position = Terrain.Snap(t.Position + new Vector3(Rng.Range(-2f, 2f), 0, Rng.Range(-2f, 2f)));
        }
        var collected = s.Collected.ToHashSet();
        World.Query<SceneId, Collectible>((Entity e, ref SceneId id, ref Collectible c) =>
        {
            if (!collected.Contains(id.Value)) return;
            c.Collected = true;
            _scratch.Add(e);
        });
        foreach (var e in _scratch) { World.Get<Renderable>(e).Hidden = true; World.Get<Interactable>(e).Enabled = false; }
        _scratch.Clear();
        Mode.Load(s.Mode);
    }

    public void Dispose()
    {
        _dialogueCts?.Cancel();
        Scripts.Dispose();
        Physics?.Dispose();
    }
}
