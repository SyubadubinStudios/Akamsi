using System.Numerics;
using System.Runtime.CompilerServices;

namespace Akamsi.Core;

/// <summary>Deterministic xorshift128+ PRNG (struct, no allocations). Same seed => same sequence on every platform.</summary>
public struct FastRandom
{
    private ulong _s0, _s1;

    public FastRandom(ulong seed)
    {
        _s0 = SplitMix(ref seed);
        _s1 = SplitMix(ref seed);
        if (_s0 == 0 && _s1 == 0) _s1 = 1;
    }

    private static ulong SplitMix(ref ulong x)
    {
        ulong z = x += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong NextULong()
    {
        ulong s1 = _s0, s0 = _s1;
        _s0 = s0;
        s1 ^= s1 << 23;
        _s1 = s1 ^ s0 ^ (s1 >> 17) ^ (s0 >> 26);
        return _s1 + s0;
    }

    public float NextFloat() => (NextULong() >> 40) * (1f / (1 << 24));
    public float Range(float min, float max) => min + (max - min) * NextFloat();
    public int Range(int minInclusive, int maxExclusive) => maxExclusive <= minInclusive ? minInclusive : minInclusive + (int)(NextULong() % (ulong)(maxExclusive - minInclusive));
    public bool Chance(float p) => NextFloat() < p;
    public Vector2 InsideCircle(float radius)
    {
        float a = NextFloat() * MathF.Tau;
        float r = MathF.Sqrt(NextFloat()) * radius;
        return new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r);
    }
    public T Pick<T>(IReadOnlyList<T> items) => items[Range(0, items.Count)];
}
