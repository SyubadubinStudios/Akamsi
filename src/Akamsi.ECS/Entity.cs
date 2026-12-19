namespace Akamsi.ECS;

/// <summary>Generational entity handle. <see cref="Version"/> invalidates stale handles after destruction.</summary>
public readonly record struct Entity(int Id, int Version)
{
    public static readonly Entity Null = new(-1, 0);
    public bool IsNull => Id < 0;
    public override string ToString() => $"E{Id}v{Version}";
}

/// <summary>Bit signature of component types (up to 128 types).</summary>
public readonly record struct Signature(ulong Lo, ulong Hi)
{
    public static readonly Signature Empty = default;
    public Signature With(int bit) => bit < 64 ? new(Lo | (1UL << bit), Hi) : new(Lo, Hi | (1UL << (bit - 64)));
    public Signature Without(int bit) => bit < 64 ? new(Lo & ~(1UL << bit), Hi) : new(Lo, Hi & ~(1UL << (bit - 64)));
    public bool Has(int bit) => bit < 64 ? (Lo & (1UL << bit)) != 0 : (Hi & (1UL << (bit - 64))) != 0;
    public bool ContainsAll(Signature other) => (Lo & other.Lo) == other.Lo && (Hi & other.Hi) == other.Hi;
    public bool Intersects(Signature other) => (Lo & other.Lo) != 0 || (Hi & other.Hi) != 0;
}

/// <summary>Assigns a dense id per component type the first time it is used.</summary>
public static class ComponentRegistry
{
    private static int s_next;
    internal static readonly List<Type> Types = [];
    internal static readonly List<Func<int, IColumn>> Factories = [];
    public const int MaxComponents = 128;

    internal static int Register<T>()
    {
        lock (Types)
        {
            int id = s_next++;
            if (id >= MaxComponents) throw new InvalidOperationException($"Akamsi ECS supports at most {MaxComponents} component types.");
            Types.Add(typeof(T));
            Factories.Add(cap => new Column<T>(cap));
            return id;
        }
    }

    public static int Count => s_next;
}

public static class Component<T>
{
    public static readonly int Id = ComponentRegistry.Register<T>();
    public static readonly Signature Sig = Signature.Empty.With(Id);
}
