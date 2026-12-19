using System.Numerics;
using Akamsi.Core;
using Akamsi.ECS;

namespace Akamsi.AI;

public enum AgentKind : byte { Villager, Merchant, Companion, AiPlayer, Ghost, Wanderer }

public enum Personality : byte { Santai, Kompetitif, Penolong, TukangIseng, Penakut, Nekat, Hemat, TukangGosip }

public enum Difficulty : byte { Pemula, Normal, Jago, Legenda }

public enum CompanionRole : byte { Tank, Healer, Scout, Driver, Builder, ComicRelief }

/// <summary>Player commands to companions (keys 1–7 / command wheel).</summary>
public enum AiCommand : byte { None, Follow, Wait, Attack, Help, Fetch, Build, Retreat }

public enum AgentGoal : byte { Idle, GoTo, Follow, Fetch, Flee, Chat, Work, Wander, Investigate, Chase, Sleep, Celebrate }

public enum Activity : byte { Idle, Work, Chat, Wander, Sleep, Patrol, Shop, Exercise }

/// <summary>A block in an NPC's daily schedule (from <see cref="StartHour"/> until the next block).</summary>
public readonly record struct ScheduleBlock(float StartHour, Activity Activity, string Place);

public sealed class Schedule(string id, params ScheduleBlock[] blocks)
{
    public string Id { get; } = id;
    public IReadOnlyList<ScheduleBlock> Blocks { get; } = blocks.OrderBy(b => b.StartHour).ToArray();

    public ScheduleBlock At(float hour)
    {
        var current = Blocks[^1];
        foreach (var b in Blocks) if (b.StartHour <= hour) current = b;
        return current;
    }
}

/// <summary>Per-agent ECS component. Kept blittable-ish and small; bulky state (paths, memory) lives in <see cref="AgentRuntime"/>.</summary>
public struct AiAgent
{
    public AgentKind Kind;
    public Personality Personality;
    public Difficulty Difficulty;
    public CompanionRole Role;
    public AiCommand Command;
    public AgentGoal Goal;
    public Entity Leader;        // companions follow this entity
    public Entity TargetEntity;
    public Vector3 TargetPos;
    public Vector3 HomePos;
    public int RuntimeIndex;
    public float ThinkTimer;
    public float TickInterval;   // AI LOD: grows with distance to the nearest player
    public float Hunger, Social, Energy, Fear; // 0..1 needs
    public float BarkCooldown;
    public int ScheduleIndex;    // into AiSystem schedules, -1 none
    public bool Sprint;
    public bool Abstract;        // far away: simulated coarsely (no avoidance/perception)
}

public enum MemoryKind : byte { SawPlayer, SawThreat, HeardNoise, GotHelp, GotPranked, Chatted, FoundItem }

public readonly record struct MemoryFact(MemoryKind Kind, Entity Subject, Vector3 Where, float Time);

/// <summary>Bounded short-term memory (ring buffer, oldest facts forgotten; facts also expire by age).</summary>
public sealed class AgentMemory(int capacity = 8, float lifetime = 90f)
{
    private readonly MemoryFact[] _facts = new MemoryFact[capacity];
    private int _count, _head;

    public void Remember(MemoryFact f)
    {
        _facts[_head] = f;
        _head = (_head + 1) % _facts.Length;
        if (_count < _facts.Length) _count++;
    }

    public bool Recall(MemoryKind kind, float now, out MemoryFact fact)
    {
        for (int i = 0; i < _count; i++)
        {
            int idx = (_head - 1 - i + _facts.Length) % _facts.Length;
            var f = _facts[idx];
            if (f.Kind == kind && now - f.Time <= lifetime) { fact = f; return true; }
        }
        fact = default;
        return false;
    }

    public int Count => _count;
}

/// <summary>Managed per-agent state: current path, memory, relationship values.</summary>
public sealed class AgentRuntime
{
    public readonly List<Vector3> Path = [];
    public int PathIndex;
    public Vector3 PathGoal = new(float.NaN);
    public float RepathTimer;
    public readonly AgentMemory Memory = new();
    public readonly Dictionary<int, float> Relationship = new(); // entity id -> -1..1
    public float StuckTimer;
    public Vector3 LastPos;
    public string? LastBarkKey;
    public FastRandom Rng;
}

public static class AiNames
{
    public static string Key(Personality p) => p switch
    {
        Personality.Santai => "ai.p.santai", Personality.Kompetitif => "ai.p.kompetitif", Personality.Penolong => "ai.p.penolong",
        Personality.TukangIseng => "ai.p.iseng", Personality.Penakut => "ai.p.penakut", Personality.Nekat => "ai.p.nekat",
        Personality.Hemat => "ai.p.hemat", _ => "ai.p.gosip",
    };

    public static string Key(Difficulty d) => d switch
    {
        Difficulty.Pemula => "ai.d.pemula", Difficulty.Normal => "ai.d.normal", Difficulty.Jago => "ai.d.jago", _ => "ai.d.legenda",
    };

    public static string Key(CompanionRole r) => r switch
    {
        CompanionRole.Tank => "ai.role.tank", CompanionRole.Healer => "ai.role.healer", CompanionRole.Scout => "ai.role.scout",
        CompanionRole.Driver => "ai.role.driver", CompanionRole.Builder => "ai.role.builder", _ => "ai.role.comic",
    };

    public static string Key(AiCommand c) => c switch
    {
        AiCommand.Follow => "ai.cmd.follow", AiCommand.Wait => "ai.cmd.wait", AiCommand.Attack => "ai.cmd.attack",
        AiCommand.Help => "ai.cmd.help", AiCommand.Fetch => "ai.cmd.fetch", AiCommand.Build => "ai.cmd.build",
        AiCommand.Retreat => "ai.cmd.retreat", _ => "",
    };

    /// <summary>Difficulty changes decision quality (reaction time, accuracy of choices), not hidden stat bonuses.</summary>
    public static (float ReactionSeconds, float Mistakes, float SpeedFactor) Tuning(Difficulty d) => d switch
    {
        Difficulty.Pemula => (0.9f, 0.30f, 0.85f),
        Difficulty.Normal => (0.5f, 0.15f, 0.95f),
        Difficulty.Jago => (0.3f, 0.06f, 1.0f),
        _ => (0.15f, 0.01f, 1.0f),
    };
}
