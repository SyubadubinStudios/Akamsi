using System.Runtime.InteropServices;

namespace Akamsi.Native;

/// <summary>
/// Entry point to the high-performance kernels. Calls the Rust <c>akamsi_native</c> library when present,
/// otherwise runs the managed implementation (same algorithm, same results).
/// </summary>
public static partial class NativeKernels
{
    private const string Lib = "akamsi_native";
    private static readonly bool s_available = Probe();

    /// <summary>True when the Rust library was loaded.</summary>
    public static bool IsNativeAvailable => s_available;

    /// <summary>Set to true to force the managed path (benchmarks/tests).</summary>
    public static bool ForceManaged { get; set; }

    [LibraryImport(Lib, EntryPoint = "akamsi_native_version")]
    private static partial uint NativeVersion();

    [LibraryImport(Lib, EntryPoint = "akamsi_fbm_heightmap")]
    private static unsafe partial int NativeFbm(float* output, int width, int height, uint seed, float frequency, int octaves);

    [LibraryImport(Lib, EntryPoint = "akamsi_flow_field")]
    private static unsafe partial int NativeFlowField(byte* blocked, int width, int height, int targetX, int targetY, ushort* outDist);

    private static bool Probe()
    {
        try { return NativeVersion() >= 1; }
        catch (DllNotFoundException) { return false; }
        catch (EntryPointNotFoundException) { return false; }
        catch (BadImageFormatException) { return false; }
    }

    /// <summary>Fractal value noise heightmap in [0,1], row-major.</summary>
    public static unsafe void FbmHeightmap(Span<float> output, int width, int height, uint seed, float frequency, int octaves)
    {
        if (output.Length < width * height) throw new ArgumentException("Output buffer too small.", nameof(output));
        if (s_available && !ForceManaged)
        {
            fixed (float* p = output) NativeFbm(p, width, height, seed, frequency, octaves);
            return;
        }
        ManagedKernels.Fbm(output, width, height, seed, frequency, octaves);
    }

    /// <summary>BFS integration field; unreachable cells get <see cref="ushort.MaxValue"/>.</summary>
    public static unsafe void FlowField(ReadOnlySpan<byte> blocked, int width, int height, int targetX, int targetY, Span<ushort> outDist)
    {
        if (blocked.Length < width * height || outDist.Length < width * height) throw new ArgumentException("Buffer too small.");
        if (s_available && !ForceManaged)
        {
            fixed (byte* b = blocked)
            fixed (ushort* d = outDist)
                NativeFlowField(b, width, height, targetX, targetY, d);
            return;
        }
        ManagedKernels.FlowField(blocked, width, height, targetX, targetY, outDist);
    }

    /// <summary>Single noise sample (managed only; used for sparse queries).</summary>
    public static float ValueNoise(float x, float y, uint seed) => ManagedKernels.ValueNoise(x, y, seed);
}

/// <summary>Managed mirror of native/akamsi-native/src/lib.rs. Keep in sync.</summary>
public static class ManagedKernels
{
    private static uint Hash2(int x, int y, uint seed)
    {
        unchecked
        {
            uint h = ((uint)x * 0x27d4eb2du) ^ ((uint)y * 0x165667b1u) ^ (seed * 0x9e3779b9u);
            h ^= h >> 15;
            h *= 0x85ebca6bu;
            h ^= h >> 13;
            h *= 0xc2b2ae35u;
            h ^= h >> 16;
            return h;
        }
    }

    private static float Lattice(int x, int y, uint seed) => (Hash2(x, y, seed) & 0x00ffffffu) / 16_777_215.0f;
    private static float Smooth(float t) => t * t * (3.0f - 2.0f * t);

    public static float ValueNoise(float x, float y, uint seed)
    {
        float x0 = MathF.Floor(x), y0 = MathF.Floor(y);
        int xi = (int)x0, yi = (int)y0;
        float tx = Smooth(x - x0), ty = Smooth(y - y0);
        float a = Lattice(xi, yi, seed), b = Lattice(xi + 1, yi, seed);
        float c = Lattice(xi, yi + 1, seed), d = Lattice(xi + 1, yi + 1, seed);
        float ab = a + (b - a) * tx, cd = c + (d - c) * tx;
        return ab + (cd - ab) * ty;
    }

    public static void Fbm(Span<float> output, int width, int height, uint seed, float frequency, int octaves)
    {
        float norm = 0, amp = 1;
        for (int o = 0; o < octaves; o++) { norm += amp; amp *= 0.5f; }
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float f = frequency, a = 1, sum = 0;
            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(x * f, y * f, unchecked(seed + (uint)(o * 101))) * a;
                f *= 2; a *= 0.5f;
            }
            output[y * width + x] = sum / norm;
        }
    }

    public static void FlowField(ReadOnlySpan<byte> blocked, int width, int height, int targetX, int targetY, Span<ushort> dist)
    {
        int n = width * height;
        dist[..n].Fill(ushort.MaxValue);
        if (targetX < 0 || targetY < 0 || targetX >= width || targetY >= height) return;
        int start = targetY * width + targetX;
        if (blocked[start] != 0) return;
        var queue = new Queue<int>(n / 4 + 16);
        dist[start] = 0;
        queue.Enqueue(start);
        Span<(int, int)> nb = stackalloc (int, int)[4];
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            int x = i % width, y = i / width;
            ushort nd = dist[i] == ushort.MaxValue ? ushort.MaxValue : (ushort)Math.Min(dist[i] + 1, ushort.MaxValue);
            nb[0] = (x + 1, y); nb[1] = (x - 1, y); nb[2] = (x, y + 1); nb[3] = (x, y - 1);
            foreach (var (nx, ny) in nb)
            {
                if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                int j = ny * width + nx;
                if (blocked[j] != 0 || dist[j] != ushort.MaxValue) continue;
                dist[j] = nd;
                queue.Enqueue(j);
            }
        }
    }
}
