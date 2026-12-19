namespace Akamsi.ECS;

/// <summary>Records structural changes during iteration and applies them afterwards in order.</summary>
public sealed class CommandBuffer
{
    private readonly List<Action<World>> _ops = [];

    public void Destroy(Entity e) => _ops.Add(w => w.Destroy(e));
    public void Add<T>(Entity e, T component) => _ops.Add(w => { if (w.IsAlive(e)) w.Add(e, component); });
    public void Remove<T>(Entity e) => _ops.Add(w => w.Remove<T>(e));
    public void Defer(Action<World> op) => _ops.Add(op);

    public int Count => _ops.Count;

    public void Playback(World world)
    {
        for (int i = 0; i < _ops.Count; i++) _ops[i](world);
        _ops.Clear();
    }
}
