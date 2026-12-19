using System.Diagnostics;
using Akamsi.Scripting.Compilation;

namespace Akamsi.Scripting;

/// <summary>One live script attached to an entity.</summary>
public sealed class ScriptInstance
{
    public required GameBehaviour Behaviour { get; init; }
    public required string TypeName { get; init; }
    public int EntityId { get; init; }
    public bool Faulted { get; internal set; }
    public string? FaultMessage { get; internal set; }
    public double LastCallMs { get; internal set; }
    internal bool Started;
}

/// <summary>
/// Hosts compiled behaviours: invokes lifecycle callbacks under a step budget, isolates exceptions
/// (a faulty script disables itself instead of crashing the game) and supports hot reload by unloading contexts.
/// </summary>
public sealed class ScriptRuntime : IDisposable
{
    private readonly List<ScriptInstance> _instances = [];
    private readonly List<ScriptLoadContext> _contexts = [];
    private readonly Dictionary<string, Type> _types = new(StringComparer.Ordinal);
    public long StepBudget { get; set; } = 200_000;
    public IReadOnlyList<ScriptInstance> Instances => _instances;
    public IReadOnlyCollection<string> TypeNames => _types.Keys;
    public event Action<ScriptInstance, string>? Faulted;

    public ScriptCompileResult Load(IEnumerable<(string Name, string Source)> sources)
    {
        var result = ScriptCompiler.Compile(sources);
        if (!result.Success) return result;
        _contexts.Add(result.Context!);
        foreach (var t in result.BehaviourTypes) _types[t.Name] = t;
        return result;
    }

    public ScriptInstance? Instantiate(string typeName, int entityId, Func<GameBehaviour, bool> bind)
    {
        if (!_types.TryGetValue(typeName, out var type)) return null;
        GameBehaviour b;
        try
        {
            __Budget.Reset(StepBudget);
            b = (GameBehaviour)Activator.CreateInstance(type)!;
        }
        catch (Exception ex)
        {
            Akamsi.Core.Log.Warn("Script", $"{typeName}: constructor failed: {ex.InnerException?.Message ?? ex.Message}");
            return null;
        }
        if (!bind(b)) return null;
        var inst = new ScriptInstance { Behaviour = b, TypeName = typeName, EntityId = entityId };
        _instances.Add(inst);
        return inst;
    }

    public void Invoke(ScriptInstance inst, Action<GameBehaviour> call, string what)
    {
        if (inst.Faulted) return;
        long start = Stopwatch.GetTimestamp();
        try
        {
            __Budget.Reset(StepBudget);
            call(inst.Behaviour);
        }
        catch (Exception ex)
        {
            inst.Faulted = true;
            inst.FaultMessage = $"{what}: {ex.Message}";
            Akamsi.Core.Log.Warn("Script", $"{inst.TypeName}#{inst.EntityId} disabled — {inst.FaultMessage}");
            Faulted?.Invoke(inst, inst.FaultMessage);
        }
        finally
        {
            inst.LastCallMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
    }

    public void Update(float dt)
    {
        for (int i = 0; i < _instances.Count; i++)
        {
            var inst = _instances[i];
            if (!inst.Started)
            {
                inst.Started = true;
                Invoke(inst, b => b.OnStart(), "OnStart");
            }
            Invoke(inst, b => b.OnUpdate(dt), "OnUpdate");
        }
    }

    public IEnumerable<ScriptInstance> ForEntity(int entityId) => _instances.Where(i => i.EntityId == entityId);

    public void Clear()
    {
        _instances.Clear();
        _types.Clear();
        foreach (var c in _contexts) c.Unload();
        _contexts.Clear();
    }

    public void Dispose() => Clear();
}
