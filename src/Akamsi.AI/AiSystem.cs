using System.Numerics;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.World;

namespace Akamsi.AI;

/// <summary>Game-specific knowledge the generic AI needs (places, items, threats). Implemented by each game.</summary>
public interface IAiGameHooks
{
    Vector3 PlacePosition(string place, Vector3 fallback);
    /// <summary>Nearest item an agent could fetch/collect (Entity.Null when none).</summary>
    Entity NearestFetchable(Vector3 from, float maxDistance, out Vector3 position);
    /// <summary>Called when the agent reaches an item it was fetching.</summary>
    void OnFetched(Entity agent, Entity item);
    /// <summary>Nearest danger (ghost, chaos driver…) within range, or null.</summary>
    Vector3? NearestThreat(Vector3 from, float range);
    /// <summary>Hook for game-specific goals (race checkpoints, quest targets). Return false to use the defaults.</summary>
    bool TryCustomGoal(Entity agent, ref AiAgent ai, in Transform t, out Vector3 target) { target = default; return false; }
}

/// <summary>Speech bubble request raised by AI ("Mundur... terus...", "Hiii takut!").</summary>
public readonly record struct AiBark(Entity Agent, string Key, float Seconds);

/// <summary>
/// Runs every AI agent: LOD scheduling, needs, schedule following, companion commands, perception reactions,
/// path following and local avoidance. Output is an <see cref="InputState"/> per agent, consumed by the same
/// <see cref="CharacterMotor"/> humans use, so AI never cheats on movement.
/// </summary>
public sealed class AiSystem
{
    private readonly List<AgentRuntime> _runtimes = [];
    private readonly List<Schedule> _schedules = [];
    private readonly Dictionary<int, InputState> _inputs = new();
    private readonly List<(Entity E, Vector3 P)> _agentPositions = [];
    private readonly NavGrid _nav;
    private readonly IAiGameHooks _hooks;
    private Vector3[] _players = [];
    private EnvironmentState? _env;
    private World? _world;
    private float _time;
    private float _dt;
    private int _active, _abstract;

    public EventBus? Events { get; set; }
    public int ActiveAgents { get; private set; }
    public int AbstractAgents { get; private set; }
    public NavGrid Nav => _nav;

    public AiSystem(NavGrid nav, IAiGameHooks hooks)
    {
        _nav = nav;
        _hooks = hooks;
    }

    public int AddSchedule(Schedule s) { _schedules.Add(s); return _schedules.Count - 1; }

    public AiAgent CreateAgent(AgentKind kind, Personality p, Difficulty d, Vector3 home, ulong seed, int schedule = -1)
    {
        var rt = new AgentRuntime { Rng = new FastRandom(seed), LastPos = home };
        _runtimes.Add(rt);
        return new AiAgent
        {
            Kind = kind, Personality = p, Difficulty = d, HomePos = home, TargetPos = home, RuntimeIndex = _runtimes.Count - 1,
            TickInterval = 0.25f, ThinkTimer = (seed % 10) * 0.05f, ScheduleIndex = schedule, Energy = 1, Hunger = 0.2f, Social = 0.5f,
            Command = kind == AgentKind.Companion ? AiCommand.Follow : AiCommand.None, Leader = Entity.Null, TargetEntity = Entity.Null,
        };
    }

    public AgentRuntime Runtime(in AiAgent a) => _runtimes[a.RuntimeIndex];

    /// <summary>Input produced for an agent this frame.</summary>
    public InputState InputFor(Entity e) => _inputs.TryGetValue(e.Id, out var i) ? i : default;

    public void Update(World world, float dt, EnvironmentState env, ReadOnlySpan<Vector3> playerPositions)
    {
        _time += dt;
        _dt = dt;
        _env = env;
        _world = world;
        _inputs.Clear();
        _agentPositions.Clear();
        if (_players.Length != playerPositions.Length) _players = new Vector3[playerPositions.Length];
        playerPositions.CopyTo(_players);
        world.Query<AiAgent, Transform>(CollectPosition);
        _active = _abstract = 0;
        world.Query<AiAgent, Transform, CharacterBody>(UpdateAgent);
        ActiveAgents = _active;
        AbstractAgents = _abstract;
    }

    private void CollectPosition(Entity e, ref AiAgent a, ref Transform t) => _agentPositions.Add((e, t.Position));

    private void UpdateAgent(Entity e, ref AiAgent ai, ref Transform t, ref CharacterBody body)
    {
        float nearest = float.MaxValue;
        foreach (var p in _players) nearest = MathF.Min(nearest, MathX.DistanceXZ(p, t.Position));
        if (ai.Kind is AgentKind.Companion or AgentKind.AiPlayer or AgentKind.Ghost) nearest = 0; // always full fidelity
        // AI LOD: think less often and skip perception/avoidance when far from every player
        ai.TickInterval = nearest < 22 ? 0.2f : nearest < 50 ? 0.6f : 1.6f;
        ai.Abstract = nearest >= 50;
        if (ai.Abstract) _abstract++; else _active++;

        UpdateNeeds(ref ai, _dt, _env!);
        ai.BarkCooldown -= _dt;
        ai.ThinkTimer -= _dt;
        if (ai.ThinkTimer <= 0)
        {
            ai.ThinkTimer = ai.TickInterval;
            Think(_world!, e, ref ai, in t, _env!);
        }
        _inputs[e.Id] = Steer(e, ref ai, ref t, _dt);
    }

    private static void UpdateNeeds(ref AiAgent ai, float dt, EnvironmentState env)
    {
        ai.Hunger = MathX.Clamp01(ai.Hunger + dt * 0.004f);
        ai.Social = MathX.Clamp01(ai.Social - dt * 0.003f);
        ai.Energy = MathX.Clamp01(ai.Energy - dt * (env.IsNight ? 0.006f : 0.002f));
        ai.Fear = MathX.Clamp01(ai.Fear - dt * 0.08f);
    }

    public void Bark(Entity e, ref AiAgent ai, string key, float seconds = 2.5f)
    {
        if (ai.BarkCooldown > 0) return;
        var rt = _runtimes[ai.RuntimeIndex];
        ai.BarkCooldown = 6f + rt.Rng.Range(0f, 6f);
        rt.LastBarkKey = key;
        Events?.Publish(new AiBark(e, key, seconds));
    }

    private void Think(World world, Entity e, ref AiAgent ai, in Transform t, EnvironmentState env)
    {
        var rt = _runtimes[ai.RuntimeIndex];
        var (_, mistakes, _) = AiNames.Tuning(ai.Difficulty);

        // Perception: threats override routine for everyone except ghosts
        if (ai.Kind != AgentKind.Ghost && !ai.Abstract)
        {
            float range = ai.Personality == Personality.Penakut ? 14 : 9;
            if (_hooks.NearestThreat(t.Position, range) is Vector3 threat)
            {
                rt.Memory.Remember(new MemoryFact(MemoryKind.SawThreat, Entity.Null, threat, _time));
                ai.Fear = MathX.Clamp01(ai.Fear + (ai.Personality == Personality.Nekat ? 0.15f : 0.45f));
                bool brave = ai.Personality == Personality.Nekat || (ai.Kind == AgentKind.Companion && ai.Command == AiCommand.Attack);
                if (!brave && ai.Fear > 0.35f)
                {
                    Vector3 away = t.Position - threat; away.Y = 0;
                    if (away.LengthSquared() < 0.01f) away = Vector3.UnitX;
                    ai.Goal = AgentGoal.Flee;
                    ai.TargetPos = _nav.NearestWalkable(t.Position + Vector3.Normalize(away) * 10f);
                    ai.Sprint = true;
                    Bark(e, ref ai, ai.Personality == Personality.Penakut ? "bark.scared.big" : "bark.scared");
                    return;
                }
            }
        }

        if (_hooks.TryCustomGoal(e, ref ai, in t, out Vector3 custom))
        {
            ai.Goal = AgentGoal.GoTo;
            ai.TargetPos = custom;
            return;
        }

        switch (ai.Kind)
        {
            case AgentKind.Companion:
            case AgentKind.AiPlayer:
                ThinkCompanion(world, e, ref ai, in t, rt, mistakes);
                break;
            case AgentKind.Villager:
            case AgentKind.Merchant:
            case AgentKind.Wanderer:
                ThinkVillager(e, ref ai, in t, env, rt);
                break;
            case AgentKind.Ghost:
                break; // ghosts are driven by the game's Fear Director
        }
    }

    private void ThinkCompanion(World world, Entity e, ref AiAgent ai, in Transform t, AgentRuntime rt, float mistakes)
    {
        Vector3 leaderPos = t.Position;
        bool hasLeader = world.IsAlive(ai.Leader);
        if (hasLeader) leaderPos = world.Get<Transform>(ai.Leader).Position;
        float distLeader = MathX.DistanceXZ(leaderPos, t.Position);
        ai.Sprint = distLeader > 7;

        var cmd = ai.Command;
        // AI players without a leader act autonomously and go for objectives.
        if (ai.Kind == AgentKind.AiPlayer && !hasLeader) cmd = AiCommand.Fetch;

        switch (cmd)
        {
            case AiCommand.Wait:
                ai.Goal = AgentGoal.Idle;
                break;
            case AiCommand.Retreat:
                ai.Goal = AgentGoal.GoTo;
                ai.TargetPos = ai.HomePos;
                ai.Sprint = true;
                break;
            case AiCommand.Fetch:
            case AiCommand.Help:
            {
                float search = ai.Role == CompanionRole.Scout ? 40 : 26;
                Vector3 searchFrom = cmd == AiCommand.Help ? leaderPos : t.Position;
                var item = _hooks.NearestFetchable(searchFrom, search, out Vector3 itemPos);
                // Mistakes: beginners sometimes hesitate instead of picking the best item.
                if (!item.IsNull && !rt.Rng.Chance(mistakes))
                {
                    ai.Goal = AgentGoal.Fetch;
                    ai.TargetEntity = item;
                    ai.TargetPos = itemPos;
                    if (MathX.DistanceXZ(itemPos, t.Position) < 1.3f)
                    {
                        _hooks.OnFetched(e, item);
                        rt.Memory.Remember(new MemoryFact(MemoryKind.FoundItem, item, itemPos, _time));
                        Bark(e, ref ai, "bark.found");
                        ai.TargetEntity = Entity.Null;
                    }
                }
                else if (hasLeader) FollowLeader(ref ai, leaderPos, distLeader);
                else
                {
                    ai.Goal = AgentGoal.Wander;
                    ai.TargetPos = _nav.NearestWalkable(t.Position + new Vector3(rt.Rng.Range(-12f, 12f), 0, rt.Rng.Range(-12f, 12f)));
                }
                break;
            }
            case AiCommand.Attack:
            {
                if (_hooks.NearestThreat(t.Position, 20) is Vector3 th)
                {
                    ai.Goal = AgentGoal.Chase;
                    ai.TargetPos = th;
                    ai.Sprint = true;
                    Bark(e, ref ai, "bark.brave");
                }
                else FollowLeader(ref ai, leaderPos, distLeader);
                break;
            }
            case AiCommand.Build:
                ai.Goal = AgentGoal.GoTo;
                ai.TargetPos = leaderPos + new Vector3(1.5f, 0, 1.5f);
                break;
            default:
                FollowLeader(ref ai, leaderPos, distLeader);
                if (ai.Role == CompanionRole.ComicRelief && rt.Rng.Chance(0.03f)) Bark(e, ref ai, "bark.joke");
                break;
        }
    }

    private static void FollowLeader(ref AiAgent ai, Vector3 leaderPos, float dist)
    {
        if (dist < 2.6f) { ai.Goal = AgentGoal.Idle; return; }
        ai.Goal = AgentGoal.Follow;
        // Each companion keeps its own slot around the leader so the party doesn't stack up.
        float slot = ai.RuntimeIndex * 2.1f;
        ai.TargetPos = leaderPos + new Vector3(MathF.Cos(slot) * 1.8f, 0, MathF.Sin(slot) * 1.8f);
    }

    private void ThinkVillager(Entity e, ref AiAgent ai, in Transform t, EnvironmentState env, AgentRuntime rt)
    {
        ai.Sprint = false;
        foreach (var p in _players)
        {
            if (MathX.DistanceXZ(p, t.Position) >= 4.5f) continue;
            rt.Memory.Remember(new MemoryFact(MemoryKind.SawPlayer, Entity.Null, p, _time));
            if (ai.Personality is Personality.TukangGosip or Personality.Penolong || rt.Rng.Chance(0.3f))
                Bark(e, ref ai, ai.Personality == Personality.TukangGosip ? "bark.gossip" : "bark.greet", 3f);
        }

        if (ai.ScheduleIndex < 0 || ai.ScheduleIndex >= _schedules.Count)
        {
            if (ai.Goal is AgentGoal.Idle or AgentGoal.Wander && rt.Rng.Chance(0.15f))
            {
                ai.Goal = AgentGoal.Wander;
                ai.TargetPos = _nav.NearestWalkable(ai.HomePos + new Vector3(rt.Rng.Range(-8f, 8f), 0, rt.Rng.Range(-8f, 8f)));
            }
            return;
        }

        var block = _schedules[ai.ScheduleIndex].At(env.TimeOfDay);
        Vector3 place = _hooks.PlacePosition(block.Place, ai.HomePos);
        float distPlace = MathX.DistanceXZ(place, t.Position);
        switch (block.Activity)
        {
            case Activity.Sleep:
                ai.Goal = distPlace > 1.5f ? AgentGoal.GoTo : AgentGoal.Sleep;
                ai.TargetPos = place;
                break;
            case Activity.Wander:
            case Activity.Patrol:
            case Activity.Exercise:
                if (distPlace > 14 || ai.Goal == AgentGoal.Idle || (rt.Path.Count == 0 && rt.Rng.Chance(0.4f)))
                {
                    ai.Goal = AgentGoal.Wander;
                    float r = block.Activity == Activity.Patrol ? 12 : 7;
                    ai.TargetPos = _nav.NearestWalkable(place + new Vector3(rt.Rng.Range(-r, r), 0, rt.Rng.Range(-r, r)));
                    ai.Sprint = block.Activity == Activity.Exercise;
                }
                break;
            case Activity.Chat:
                ai.TargetPos = place + new Vector3(MathF.Cos(ai.RuntimeIndex) * 1.6f, 0, MathF.Sin(ai.RuntimeIndex) * 1.6f);
                ai.Goal = MathX.DistanceXZ(ai.TargetPos, t.Position) > 0.8f ? AgentGoal.GoTo : AgentGoal.Chat;
                if (ai.Goal == AgentGoal.Chat)
                {
                    ai.Social = MathX.Clamp01(ai.Social + 0.05f);
                    if (rt.Rng.Chance(0.05f)) Bark(e, ref ai, "bark.chat");
                }
                break;
            default:
                ai.Goal = distPlace > 1.5f ? AgentGoal.GoTo : AgentGoal.Work;
                ai.TargetPos = place;
                break;
        }
    }

    private InputState Steer(Entity e, ref AiAgent ai, ref Transform t, float dt)
    {
        var input = new InputState { CameraYaw = 0, Sprint = ai.Sprint };
        if (ai.Goal is AgentGoal.Idle or AgentGoal.Sleep or AgentGoal.Chat or AgentGoal.Work) return input;

        var rt = _runtimes[ai.RuntimeIndex];
        Vector3 goal = ai.TargetPos;
        float distGoal = MathX.DistanceXZ(goal, t.Position);
        float arrive = ai.Goal == AgentGoal.Follow ? 1.2f : 0.6f;
        if (distGoal < arrive)
        {
            if (ai.Goal is AgentGoal.GoTo or AgentGoal.Wander or AgentGoal.Flee) ai.Goal = AgentGoal.Idle;
            return input;
        }

        // Re-plan when the goal moved notably, or when the path is empty
        rt.RepathTimer -= dt;
        bool goalMoved = float.IsNaN(rt.PathGoal.X) || MathX.DistanceSqXZ(rt.PathGoal, goal) > 2.25f;
        if ((goalMoved || rt.Path.Count == 0) && rt.RepathTimer <= 0)
        {
            rt.RepathTimer = ai.Abstract ? 2f : 0.6f;
            rt.PathGoal = goal;
            rt.PathIndex = 0;
            if (!_nav.FindPath(t.Position, goal, rt.Path)) { rt.Path.Clear(); rt.Path.Add(goal); }
        }

        Vector3 waypoint = goal;
        if (rt.Path.Count > 0)
        {
            while (rt.PathIndex < rt.Path.Count - 1 && MathX.DistanceXZ(rt.Path[rt.PathIndex], t.Position) < 0.9f) rt.PathIndex++;
            waypoint = rt.Path[Math.Min(rt.PathIndex, rt.Path.Count - 1)];
        }

        Vector3 dir = waypoint - t.Position; dir.Y = 0;
        if (dir.LengthSquared() < 1e-4f) return input;
        dir = Vector3.Normalize(dir);

        if (!ai.Abstract)
        {
            // Separation from nearby agents
            Vector3 sep = Vector3.Zero;
            foreach (var (other, p) in _agentPositions)
            {
                if (other == e) continue;
                Vector3 d = t.Position - p; d.Y = 0;
                float l2 = d.LengthSquared();
                if (l2 < 1.2f && l2 > 1e-4f) sep += d / l2;
            }
            if (sep != Vector3.Zero) dir = Vector3.Normalize(dir + sep * 0.35f);
        }

        // Stuck detection: sidestep and re-plan
        if (MathX.DistanceSqXZ(rt.LastPos, t.Position) < 0.0004f) rt.StuckTimer += dt; else rt.StuckTimer = 0;
        rt.LastPos = t.Position;
        if (rt.StuckTimer > 0.8f)
        {
            dir = Vector3.Normalize(dir + new Vector3(-dir.Z, 0, dir.X));
            rt.RepathTimer = 0;
            rt.Path.Clear();
            rt.StuckTimer = 0;
        }

        float speedScale = Math.Clamp(distGoal / 2.5f, 0.35f, 1f) * AiNames.Tuning(ai.Difficulty).SpeedFactor;
        // With CameraYaw = 0, InputState.WorldMove maps Move.y -> +Z and Move.x -> -X.
        input.Move = new Vector2(-dir.X, dir.Z) * speedScale;
        return input;
    }
}
