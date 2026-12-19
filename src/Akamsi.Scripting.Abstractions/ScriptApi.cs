namespace Akamsi.Scripting;

/// <summary>3D vector exposed to scripts (kept separate from engine types so the API surface stays small and stable).</summary>
public readonly record struct Vec3(float X, float Y, float Z)
{
    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator *(Vec3 a, float s) => new(a.X * s, a.Y * s, a.Z * s);
    public float Length => MathF.Sqrt(X * X + Y * Y + Z * Z);
    public static float Distance(Vec3 a, Vec3 b) => (a - b).Length;
}

/// <summary>An entity a script may observe or control (only its own entity is controllable).</summary>
public interface IScriptEntity
{
    int Id { get; }
    string Name { get; }
    Vec3 Position { get; }
    float Yaw { get; }
    bool IsAi { get; }
}

/// <summary>The entity the script is attached to.</summary>
public interface ISelf : IScriptEntity
{
    /// <summary>Shows a speech bubble above this entity.</summary>
    void Say(string text, float seconds = 3f);
    /// <summary>Walks to a world position using the navigation grid.</summary>
    void MoveTo(float x, float z);
    void Stop();
    /// <summary>Plays an emote: wave, laugh, panic, cheer, shrug, think.</summary>
    void Emote(string name);
    void SetVisible(bool visible);
    void SetTint(float r, float g, float b);
}

public interface IPlayer : IScriptEntity
{
    int Coins { get; }
    void GiveItem(string itemId, int amount = 1);
    bool HasItem(string itemId, int amount = 1);
    void Toast(string message);
}

public interface IDialogue
{
    /// <summary>Opens the dialogue box with this entity as the speaker.</summary>
    void Say(string text);
    /// <summary>Offers choices; the chosen index is delivered to <see cref="GameBehaviour.OnChoice"/>.</summary>
    void Choice(string prompt, params string[] options);
}

public interface IQuests
{
    void Start(IPlayer player, string questId);
    /// <summary>Advances the current objective of a quest if it is active. Returns true if progress was made.</summary>
    bool TryAdvance(IPlayer player, string questId, int amount = 1);
    bool IsActive(IPlayer player, string questId);
    bool IsComplete(IPlayer player, string questId);
}

public interface INpc
{
    /// <summary>Switches this NPC to a named daily schedule (e.g. "parkir-pagi").</summary>
    void SetSchedule(string scheduleId);
    void SetMood(string mood);
}

public interface IWorld
{
    /// <summary>Hour of day, 0–24.</summary>
    float TimeOfDay { get; }
    bool IsNight { get; }
    float DeltaTime { get; }
    IScriptEntity? Find(string name);
    IReadOnlyList<IPlayer> Players { get; }
    /// <summary>Spawns a prefab (subject to the experience's spawn quota). Returns the new entity id, or -1.</summary>
    int Spawn(string prefab, float x, float y, float z);
    void Despawn(int entityId);
    void Broadcast(string message);
    float Random(float min, float max);
}

public interface IScriptLog
{
    void Info(string message);
    void Warn(string message);
}

/// <summary>
/// Base class for creator scripts. Override the lifecycle methods you need.
/// All capabilities come through these properties; scripts cannot touch files, network, threads or reflection.
/// </summary>
public abstract class GameBehaviour
{
    public ISelf Self { get; internal set; } = null!;
    public IDialogue Dialogue { get; internal set; } = null!;
    public IQuests Quest { get; internal set; } = null!;
    public INpc Npc { get; internal set; } = null!;
    public IWorld World { get; internal set; } = null!;
    public IScriptLog Log { get; internal set; } = null!;

    public virtual void OnStart() { }
    public virtual void OnUpdate(float dt) { }
    public virtual void OnInteract(IPlayer player) { }
    public virtual void OnChoice(IPlayer player, int choiceIndex) { }
    public virtual void OnPlayerNear(IPlayer player) { }
    public virtual void OnTimeChanged(int hour) { }

    /// <summary>Called by the host to wire capabilities (hosts live in another assembly).</summary>
    public static void Bind(GameBehaviour b, ISelf self, IDialogue dialogue, IQuests quest, INpc npc, IWorld world, IScriptLog log)
    {
        b.Self = self; b.Dialogue = dialogue; b.Quest = quest; b.Npc = npc; b.World = world; b.Log = log;
    }
}

/// <summary>Thrown when a script exceeds its per-callback instruction budget or call depth.</summary>
public sealed class ScriptBudgetExceededException(string message) : Exception(message);

/// <summary>
/// Execution budget injected by the compiler into every loop iteration and method entry.
/// Prevents infinite loops and runaway recursion from freezing the game.
/// </summary>
public static class __Budget
{
    [ThreadStatic] private static long t_ticks;
    [ThreadStatic] private static int t_depth;
    [ThreadStatic] private static long t_limit;
    public const int MaxDepth = 128;

    public static void Reset(long limit) { t_ticks = 0; t_depth = 0; t_limit = limit; }

    public static void Tick()
    {
        if (t_limit > 0 && ++t_ticks > t_limit) throw new ScriptBudgetExceededException($"Script exceeded {t_limit} steps in one callback (infinite loop?).");
    }

    public static void Enter()
    {
        Tick();
        if (++t_depth > MaxDepth) throw new ScriptBudgetExceededException($"Script call depth exceeded {MaxDepth} (runaway recursion?).");
    }

    public static void Exit() => t_depth--;

    public static long Used => t_ticks;
}
