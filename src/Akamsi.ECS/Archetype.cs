using System.Runtime.CompilerServices;

namespace Akamsi.ECS;

internal interface IColumn
{
    void EnsureCapacity(int capacity);
    void MoveLastTo(int index, int last);
    void CopyTo(int srcIndex, IColumn dst, int dstIndex);
    void Clear(int index);
}

internal sealed class Column<T>(int capacity) : IColumn
{
    public T[] Data = new T[Math.Max(capacity, 8)];

    public void EnsureCapacity(int capacity)
    {
        if (capacity > Data.Length) Array.Resize(ref Data, Math.Max(capacity, Data.Length * 2));
    }

    public void MoveLastTo(int index, int last)
    {
        Data[index] = Data[last];
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) Data[last] = default!;
    }

    public void CopyTo(int srcIndex, IColumn dst, int dstIndex) => ((Column<T>)dst).Data[dstIndex] = Data[srcIndex];

    public void Clear(int index) => Data[index] = default!;
}

/// <summary>
/// All entities with exactly the same component set live in one archetype, stored as parallel arrays (SoA).
/// Iteration walks contiguous memory, which is what makes the ECS cache friendly.
/// </summary>
public sealed class Archetype
{
    internal readonly IColumn?[] Columns = new IColumn?[ComponentRegistry.MaxComponents];
    internal readonly int[] ComponentIds;
    internal Entity[] Entities = new Entity[16];
    internal readonly Dictionary<int, Archetype> AddEdges = new();
    internal readonly Dictionary<int, Archetype> RemoveEdges = new();

    public Signature Signature { get; }
    public int Count { get; internal set; }

    internal Archetype(Signature signature)
    {
        Signature = signature;
        var ids = new List<int>();
        for (int i = 0; i < ComponentRegistry.Count; i++)
        {
            if (!signature.Has(i)) continue;
            ids.Add(i);
            Columns[i] = ComponentRegistry.Factories[i](16);
        }
        ComponentIds = ids.ToArray();
    }

    internal int Add(Entity e)
    {
        int idx = Count++;
        if (idx >= Entities.Length)
        {
            Array.Resize(ref Entities, Entities.Length * 2);
        }
        foreach (int id in ComponentIds) Columns[id]!.EnsureCapacity(Count);
        Entities[idx] = e;
        return idx;
    }

    /// <summary>Swap-remove. Returns the entity that moved into <paramref name="index"/> (or Null).</summary>
    internal Entity RemoveAt(int index)
    {
        int last = --Count;
        Entity moved = Entity.Null;
        if (index != last)
        {
            Entities[index] = Entities[last];
            moved = Entities[index];
            foreach (int id in ComponentIds) Columns[id]!.MoveLastTo(index, last);
        }
        else
        {
            foreach (int id in ComponentIds) Columns[id]!.Clear(last);
        }
        Entities[last] = Entity.Null;
        return moved;
    }

    public bool Has<T>() => Signature.Has(Component<T>.Id);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Span<T> GetSpan<T>() => new(((Column<T>)Columns[Component<T>.Id]!).Data, 0, Count);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ref T GetRef<T>(int index) => ref ((Column<T>)Columns[Component<T>.Id]!).Data[index];

    public ReadOnlySpan<Entity> GetEntities() => new(Entities, 0, Count);
}
