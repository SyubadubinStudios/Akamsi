using System.Runtime.CompilerServices;

namespace Akamsi.ECS;

public delegate void ForEach<T1>(Entity e, ref T1 c1);
public delegate void ForEach<T1, T2>(Entity e, ref T1 c1, ref T2 c2);
public delegate void ForEach<T1, T2, T3>(Entity e, ref T1 c1, ref T2 c2, ref T3 c3);

/// <summary>Query filter: entity must have all of <see cref="All"/> and none of <see cref="None"/>.</summary>
public readonly record struct QueryDesc(Signature All, Signature None)
{
    public static QueryDesc Of<T1>() => new(Component<T1>.Sig, default);
    public static QueryDesc Of<T1, T2>() => new(Component<T1>.Sig.With(Component<T2>.Id), default);
    public static QueryDesc Of<T1, T2, T3>() => new(Component<T1>.Sig.With(Component<T2>.Id).With(Component<T3>.Id), default);
    public QueryDesc WithNone<T>() => this with { None = None.With(Component<T>.Id) };
    public QueryDesc WithAll<T>() => this with { All = All.With(Component<T>.Id) };
    internal bool Matches(Signature s) => s.ContainsAll(All) && !s.Intersects(None);
}

/// <summary>
/// The ECS world. Not thread-safe for structural changes; use <see cref="CommandBuffer"/> to defer adds/removes
/// made while iterating. Component data is iterated per archetype as spans.
/// </summary>
public sealed class World
{
    private struct Record
    {
        public Archetype? Archetype;
        public int Index;
        public int Version;
    }

    private Record[] _records = new Record[256];
    private readonly Stack<int> _free = new();
    private int _nextId;
    private readonly Dictionary<Signature, Archetype> _archetypes = new();
    private readonly List<Archetype> _archetypeList = [];
    private readonly Archetype _empty;
    private readonly Dictionary<QueryDesc, List<Archetype>> _queryCache = new();

    public int EntityCount { get; private set; }
    public IReadOnlyList<Archetype> Archetypes => _archetypeList;

    public World()
    {
        _empty = GetOrCreateArchetype(Signature.Empty);
    }

    private Archetype GetOrCreateArchetype(Signature sig)
    {
        if (_archetypes.TryGetValue(sig, out var a)) return a;
        a = new Archetype(sig);
        _archetypes[sig] = a;
        _archetypeList.Add(a);
        foreach (var (desc, list) in _queryCache)
            if (desc.Matches(sig)) list.Add(a);
        return a;
    }

    public Entity Create()
    {
        int id = _free.Count > 0 ? _free.Pop() : _nextId++;
        if (id >= _records.Length) Array.Resize(ref _records, _records.Length * 2);
        ref Record r = ref _records[id];
        var e = new Entity(id, r.Version);
        r.Archetype = _empty;
        r.Index = _empty.Add(e);
        EntityCount++;
        return e;
    }

    public Entity Create<T1>(in T1 c1)
    {
        var e = Create();
        Add(e, c1);
        return e;
    }

    public bool IsAlive(Entity e) => e.Id >= 0 && e.Id < _nextId && _records[e.Id].Version == e.Version && _records[e.Id].Archetype is not null;

    public void Destroy(Entity e)
    {
        if (!IsAlive(e)) return;
        ref Record r = ref _records[e.Id];
        Entity moved = r.Archetype!.RemoveAt(r.Index);
        if (!moved.IsNull) _records[moved.Id].Index = r.Index;
        r.Archetype = null;
        r.Version++;
        _free.Push(e.Id);
        EntityCount--;
    }

    public bool Has<T>(Entity e) => IsAlive(e) && _records[e.Id].Archetype!.Signature.Has(Component<T>.Id);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref T Get<T>(Entity e)
    {
        ref Record r = ref _records[e.Id];
        if (r.Version != e.Version || r.Archetype is null || !r.Archetype.Signature.Has(Component<T>.Id))
            throw new InvalidOperationException($"{e} has no component {typeof(T).Name}.");
        return ref r.Archetype.GetRef<T>(r.Index);
    }

    public bool TryGet<T>(Entity e, out T value)
    {
        if (Has<T>(e)) { value = Get<T>(e); return true; }
        value = default!;
        return false;
    }

    /// <summary>Adds or replaces a component. Adding moves the entity to the archetype with one more column.</summary>
    public void Add<T>(Entity e, in T component)
    {
        if (!IsAlive(e)) throw new InvalidOperationException($"{e} is not alive.");
        ref Record r = ref _records[e.Id];
        int cid = Component<T>.Id;
        Archetype src = r.Archetype!;
        if (src.Signature.Has(cid))
        {
            src.GetRef<T>(r.Index) = component;
            return;
        }
        if (!src.AddEdges.TryGetValue(cid, out Archetype? dst))
        {
            dst = GetOrCreateArchetype(src.Signature.With(cid));
            src.AddEdges[cid] = dst;
        }
        Move(e, ref r, src, dst);
        dst.GetRef<T>(r.Index) = component;
    }

    public void Set<T>(Entity e, in T component) => Add(e, component);

    public void Remove<T>(Entity e)
    {
        if (!IsAlive(e)) return;
        ref Record r = ref _records[e.Id];
        int cid = Component<T>.Id;
        Archetype src = r.Archetype!;
        if (!src.Signature.Has(cid)) return;
        if (!src.RemoveEdges.TryGetValue(cid, out Archetype? dst))
        {
            dst = GetOrCreateArchetype(src.Signature.Without(cid));
            src.RemoveEdges[cid] = dst;
        }
        Move(e, ref r, src, dst);
    }

    private void Move(Entity e, ref Record r, Archetype src, Archetype dst)
    {
        int oldIndex = r.Index;
        int newIndex = dst.Add(e);
        foreach (int id in src.ComponentIds)
        {
            if (dst.Columns[id] is { } dstCol) src.Columns[id]!.CopyTo(oldIndex, dstCol, newIndex);
        }
        Entity moved = src.RemoveAt(oldIndex);
        if (!moved.IsNull) _records[moved.Id].Index = oldIndex;
        r.Archetype = dst;
        r.Index = newIndex;
    }

    /// <summary>Archetypes matching a query (cached; new archetypes are appended automatically).</summary>
    public List<Archetype> Match(in QueryDesc q)
    {
        if (_queryCache.TryGetValue(q, out var list)) return list;
        list = [];
        foreach (var a in _archetypeList) if (q.Matches(a.Signature)) list.Add(a);
        _queryCache[q] = list;
        return list;
    }

    public int Count(in QueryDesc q)
    {
        int n = 0;
        foreach (var a in Match(q)) n += a.Count;
        return n;
    }

    public void Query<T1>(ForEach<T1> action) => Query(QueryDesc.Of<T1>(), action);

    public void Query<T1>(in QueryDesc q, ForEach<T1> action)
    {
        foreach (var a in Match(q))
        {
            var ents = a.Entities;
            var c1 = ((Column<T1>)a.Columns[Component<T1>.Id]!).Data;
            for (int i = 0; i < a.Count; i++) action(ents[i], ref c1[i]);
        }
    }

    public void Query<T1, T2>(ForEach<T1, T2> action) => Query(QueryDesc.Of<T1, T2>(), action);

    public void Query<T1, T2>(in QueryDesc q, ForEach<T1, T2> action)
    {
        foreach (var a in Match(q))
        {
            var ents = a.Entities;
            var c1 = ((Column<T1>)a.Columns[Component<T1>.Id]!).Data;
            var c2 = ((Column<T2>)a.Columns[Component<T2>.Id]!).Data;
            for (int i = 0; i < a.Count; i++) action(ents[i], ref c1[i], ref c2[i]);
        }
    }

    public void Query<T1, T2, T3>(ForEach<T1, T2, T3> action) => Query(QueryDesc.Of<T1, T2, T3>(), action);

    public void Query<T1, T2, T3>(in QueryDesc q, ForEach<T1, T2, T3> action)
    {
        foreach (var a in Match(q))
        {
            var ents = a.Entities;
            var c1 = ((Column<T1>)a.Columns[Component<T1>.Id]!).Data;
            var c2 = ((Column<T2>)a.Columns[Component<T2>.Id]!).Data;
            var c3 = ((Column<T3>)a.Columns[Component<T3>.Id]!).Data;
            for (int i = 0; i < a.Count; i++) action(ents[i], ref c1[i], ref c2[i], ref c3[i]);
        }
    }

    /// <summary>Collects matching entities into a reusable list (handy when the loop body makes structural changes).</summary>
    public void Collect(in QueryDesc q, List<Entity> into)
    {
        into.Clear();
        foreach (var a in Match(q))
            for (int i = 0; i < a.Count; i++) into.Add(a.Entities[i]);
    }

    public void Clear()
    {
        for (int i = 0; i < _nextId; i++)
        {
            if (_records[i].Archetype is null) continue;
            Destroy(new Entity(i, _records[i].Version));
        }
    }
}
