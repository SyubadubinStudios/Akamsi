using System.Numerics;
using Akamsi.ECS;
using Akamsi.Engine.World;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

// dotnet run -c Release --project benchmarks/Akamsi.Benchmarks -- --filter *
BenchmarkSwitcher.FromAssembly(typeof(EcsBench).Assembly).Run(args);

public struct Pos { public Vector3 V; }
public struct Vel { public Vector3 V; }

[MemoryDiagnoser]
public class EcsBench
{
    private World _w = null!;
    [Params(10_000, 100_000)] public int N;

    [GlobalSetup]
    public void Setup()
    {
        _w = new World();
        for (int i = 0; i < N; i++) { var e = _w.Create(new Pos { V = new(i, 0, 0) }); _w.Add(e, new Vel { V = Vector3.UnitX }); }
    }

    /// <summary>The hot loop of every system: iterate an archetype and integrate. Must not allocate.</summary>
    [Benchmark]
    public void Integrate() => _w.Query<Pos, Vel>((Entity e, ref Pos p, ref Vel v) => p.V += v.V * 0.016f);
}

[MemoryDiagnoser]
public class CollisionBench
{
    private readonly CollisionWorld _cw = new();

    [GlobalSetup]
    public void Setup()
    {
        var rng = new Random(1);
        for (int i = 0; i < 2000; i++)
        {
            float x = rng.Next(-500, 500), z = rng.Next(-500, 500);
            _cw.AddPolygon([x, z, x + 8, z, x + 8, z + 6, x, z + 6], 0, 10);
        }
    }

    [Benchmark]
    public bool ResolveCrowdAgent()
    {
        bool any = false;
        for (int i = 0; i < 200; i++) { var p = new Vector3(i * 3 - 300, 0, i % 50 * 4); any |= _cw.Resolve(ref p, 0.4f, 0, 1.8f); }
        return any;
    }
}

public class GeoBench
{
    [Benchmark]
    public double[] PrayerTimesMakkah() => Akamsi.Geo.PrayerTimes.Compute(new DateOnly(2026, 5, 26), 21.4225, 39.8262);
}
