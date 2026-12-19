using System.Numerics;
using Akamsi.Engine.Geo;
using Akamsi.Engine.Scene;
using Akamsi.Native;

namespace Akamsi.Engine.World;

/// <summary>
/// Heightfield terrain centered on the origin. Heights come from the native fBm kernel, flattened in the playable
/// kampung core and around painted paths. Vertex colors carry the painted ground (grass, road, dirt, sand, field).
/// </summary>
public sealed class Terrain
{
    public int Size { get; }          // vertices per side
    public float CellSize { get; }
    public float HalfExtent => (Size - 1) * CellSize * 0.5f;
    public float WaterLevel { get; }
    public float[] Heights { get; }
    public Vector3[] Colors { get; }
    public int Version { get; private set; }

    private static readonly Vector3 Grass = new(0.42f, 0.62f, 0.28f);
    private static readonly Vector3 GrassDry = new(0.58f, 0.62f, 0.32f);
    private static readonly Vector3 Road = new(0.36f, 0.36f, 0.38f);
    private static readonly Vector3 Dirt = new(0.62f, 0.48f, 0.33f);
    private static readonly Vector3 Sand = new(0.86f, 0.78f, 0.58f);
    private static readonly Vector3 Field = new(0.55f, 0.72f, 0.30f);
    private static readonly Vector3 Mud = new(0.30f, 0.36f, 0.34f);
    private static readonly Vector3 Marble = new(0.94f, 0.93f, 0.90f);
    private static readonly Vector3 Plaza = new(0.80f, 0.77f, 0.71f);
    private static readonly Vector3 Asphalt = new(0.29f, 0.29f, 0.31f);
    private static readonly Vector3 Rock = new(0.55f, 0.45f, 0.38f);
    private static readonly Vector3 DesertSand = new(0.84f, 0.72f, 0.53f);
    private static readonly Vector3 DesertRock = new(0.60f, 0.48f, 0.40f);
    private static readonly Vector3 CityGround = new(0.72f, 0.68f, 0.62f);
    private static readonly Vector3 WaterBlue = new(0.25f, 0.45f, 0.55f);

    /// <summary>The real-world data this terrain was built from (null for procedural kampung terrain).</summary>
    public GeoData? Geo { get; private set; }

    /// <summary>All extruded shapes: real buildings from <see cref="Geo"/> plus scene-defined ones.</summary>
    public IReadOnlyList<GeoBuilding> Buildings { get; private set; } = [];

    public Terrain(TerrainSettings s)
    {
        Size = Math.Clamp(s.Size, 16, 1024);
        CellSize = Math.Clamp(s.CellSize, 0.25f, 8f);
        WaterLevel = s.WaterLevel;
        Heights = new float[Size * Size];
        Colors = new Vector3[Size * Size];
        Generate(s);
    }

    public void Generate(TerrainSettings s)
    {
        var noise = new float[Size * Size];
        NativeKernels.FbmHeightmap(noise, Size, Size, s.Seed, 0.035f * CellSize, 5);
        float half = HalfExtent;
        bool night = s.Theme == "horror";
        for (int z = 0; z < Size; z++)
        for (int x = 0; x < Size; x++)
        {
            int i = z * Size + x;
            float wx = x * CellSize - half, wz = z * CellSize - half;
            float r = MathF.Sqrt(wx * wx + wz * wz);
            float hillMask = Akamsi.Core.MathX.SmoothStep(s.FlatRadius, s.FlatRadius + 30f, r);
            float n = noise[i];
            float gentle = (n - 0.5f) * 0.6f;
            Heights[i] = gentle + hillMask * n * s.HillHeight * 2.2f;
            Vector3 g = Vector3.Lerp(Grass, GrassDry, Math.Clamp((n - 0.35f) * 2.2f, 0, 1));
            if (night) g *= new Vector3(0.75f, 0.8f, 0.78f);
            Colors[i] = g;
        }
        Geo = GeoData.Load(s.GeoSource);
        Buildings = [.. (Geo?.Buildings ?? []).Where(b => !Excluded(b, s.ExcludeRings)), .. s.Buildings];
        if (Geo is not null) ApplyGeo(Geo, s);
        foreach (var a in s.Areas) PaintArea(a.Kind, a.Ring, a.FlattenTo);
        foreach (var p in s.Paths) Paint(p);
        Version++;
    }

    private static bool Excluded(GeoBuilding b, List<float[]> rings)
    {
        if (rings.Count == 0 || b.Ring.Length < 6) return false;
        var c = GeoGeometry.Centroid(b.Ring);
        foreach (var r in rings) if (PointInRing(r, c.X, c.Y)) return true;
        return false;
    }

    private static Vector3 KindColor(string kind) => kind switch
    {
        "road" => Road, "dirt" => Dirt, "sand" => DesertSand, "field" => Field, "water" => WaterBlue, "marble" => Marble,
        "plaza" or "jamarat" => Plaza, "haram" or "haram_courtyard" or "landmark_floor" => Marble, "asphalt" => Asphalt, "rock" => Rock, "grass" => Grass, "parking" => Asphalt * 1.15f, _ => Dirt,
    };

    /// <summary>Real heights (SRTM) replace the noise; the theme picks desert or city ground; OSM areas and lines are painted.</summary>
    private void ApplyGeo(GeoData g, TerrainSettings s)
    {
        float half = HalfExtent;
        bool city = s.Theme is "kota" or "haram";
        var noise = new float[Size * Size];
        NativeKernels.FbmHeightmap(noise, Size, Size, s.Seed, 0.08f * CellSize, 4);
        for (int z = 0; z < Size; z++)
        for (int x = 0; x < Size; x++)
        {
            int i = z * Size + x;
            float wx = x * CellSize - half, wz = z * CellSize - half;
            float h = g.HeightAt(wx, wz);
            Heights[i] = h;
            float slope = MathF.Abs(g.HeightAt(wx + 6, wz) - g.HeightAt(wx - 6, wz)) + MathF.Abs(g.HeightAt(wx, wz + 6) - g.HeightAt(wx, wz - 6));
            float rocky = Math.Clamp(slope * 0.14f + (noise[i] - 0.5f) * 0.55f, 0, 1);
            Colors[i] = city
                ? Vector3.Lerp(CityGround, CityGround * 0.90f, noise[i])
                : Vector3.Lerp(
                    Vector3.Lerp(DesertSand, new Vector3(0.76f, 0.65f, 0.48f), noise[i]),
                    Vector3.Lerp(DesertRock, new Vector3(0.42f, 0.34f, 0.28f), Math.Clamp(slope * 0.08f, 0, 1)),
                    rocky);
        }
        foreach (var a in g.Areas)
        {
            bool flat = a.Kind is "marble" or "plaza" or "parking" or "haram" or "haram_courtyard" or "jamarat" or "landmark_floor";
            PaintArea(a.Kind, a.Ring, flat ? float.NaN : null);
        }
        foreach (var l in g.Lines)
            for (int k = 0; k + 3 < l.Points.Length; k += 2)
                Paint(new TerrainPaint { From = new Vector3(l.Points[k], 0, l.Points[k + 1]), To = new Vector3(l.Points[k + 2], 0, l.Points[k + 3]), Width = l.Width, Kind = l.Kind }, flatten: false);
    }

    /// <summary>Paints a polygon (x,z pairs). <paramref name="flattenTo"/>: NaN = flatten to the polygon's mean height.
    /// Applies a smooth height-blend skirt outside flattened areas so SRTM elevation transitions cleanly without vertical cliffs.</summary>
    public void PaintArea(string kind, float[] ring, float? flattenTo = null)
    {
        if (ring.Length < 6) return;
        Vector3 color = KindColor(kind);
        bool isMarble = kind is "marble" or "haram" or "haram_courtyard" or "landmark_floor";
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        for (int k = 0; k < ring.Length; k += 2)
        {
            minX = MathF.Min(minX, ring[k]); maxX = MathF.Max(maxX, ring[k]);
            minZ = MathF.Min(minZ, ring[k + 1]); maxZ = MathF.Max(maxZ, ring[k + 1]);
        }
        float half = HalfExtent;
        int x0 = Math.Max(0, (int)((minX + half) / CellSize)), x1 = Math.Min(Size - 1, (int)((maxX + half) / CellSize) + 1);
        int z0 = Math.Max(0, (int)((minZ + half) / CellSize)), z1 = Math.Min(Size - 1, (int)((maxZ + half) / CellSize) + 1);
        if (x0 > x1 || z0 > z1) return;
        var inside = new List<int>();
        double sum = 0;
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            float wx = x * CellSize - half, wz = z * CellSize - half;
            if (!PointInRing(ring, wx, wz)) continue;
            int i = z * Size + x;
            inside.Add(i);
            sum += Heights[i];
        }
        if (inside.Count == 0) return;
        float? target = flattenTo is { } f ? (float.IsNaN(f) ? (float)(sum / inside.Count) : f) : null;
        foreach (int i in inside)
        {
            if (isMarble)
            {
                // Subtle Makkah white marble paving grid joints so large courtyards feel tiled and grounded
                int gx = i % Size, gz = i / Size;
                float wx = gx * CellSize - half, wz = gz * CellSize - half;
                float gxMod = MathF.Abs(((wx % 6f) + 6f) % 6f - 3f);
                float gzMod = MathF.Abs(((wz % 6f) + 6f) % 6f - 3f);
                bool seam = gxMod > 2.82f || gzMod > 2.82f;
                Colors[i] = seam ? color * 0.94f : color;
            }
            else Colors[i] = color;

            if (target is { } t) Heights[i] = t;
            else if (kind == "water") Heights[i] = MathF.Min(Heights[i], WaterLevel - 0.5f);
        }

        // Smooth feathered height transition outside flattened footprints (prevents spiky SRTM walls along Masjidil Haram & plazas!)
        if (target is { } flatY && inside.Count > 12)
        {
            const float feather = 30f;
            int fx0 = Math.Max(0, (int)((minX - feather + half) / CellSize));
            int fx1 = Math.Min(Size - 1, (int)((maxX + feather + half) / CellSize) + 1);
            int fz0 = Math.Max(0, (int)((minZ - feather + half) / CellSize));
            int fz1 = Math.Min(Size - 1, (int)((maxZ + feather + half) / CellSize) + 1);
            int n = ring.Length / 2;
            for (int z = fz0; z <= fz1; z++)
            for (int x = fx0; x <= fx1; x++)
            {
                float wx = x * CellSize - half, wz = z * CellSize - half;
                if (PointInRing(ring, wx, wz)) continue;
                float bestSq = feather * feather;
                var pt = new Vector2(wx, wz);
                for (int a = 0, b = n - 1; a < n; b = a++)
                {
                    var pa = new Vector2(ring[b * 2], ring[b * 2 + 1]);
                    var pb = new Vector2(ring[a * 2], ring[a * 2 + 1]);
                    var ab = pb - pa;
                    float lenSq = ab.LengthSquared();
                    float u = lenSq > 1e-5f ? Math.Clamp(Vector2.Dot(pt - pa, ab) / lenSq, 0f, 1f) : 0f;
                    float dSq = Vector2.DistanceSquared(pt, pa + ab * u);
                    if (dSq < bestSq) bestSq = dSq;
                }
                if (bestSq < feather * feather)
                {
                    float d = MathF.Sqrt(bestSq);
                    float blend = Akamsi.Core.MathX.SmoothStep(0f, feather, d);
                    int idx = z * Size + x;
                    Heights[idx] = Akamsi.Core.MathX.Lerp(flatY, Heights[idx], blend);
                }
            }
        }
    }

    public static bool PointInRing(float[] ring, float x, float z)
    {
        bool inside = false;
        int n = ring.Length / 2;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            float xi = ring[i * 2], zi = ring[i * 2 + 1], xj = ring[j * 2], zj = ring[j * 2 + 1];
            if ((zi > z) != (zj > z) && x < (xj - xi) * (z - zi) / (zj - zi + 1e-9f) + xi) inside = !inside;
        }
        return inside;
    }

    public void Paint(TerrainPaint p) => Paint(p, flatten: true);

    public void Paint(TerrainPaint p, bool flatten)
    {
        Vector3 color = KindColor(p.Kind);
        Vector2 a = new(p.From.X, p.From.Z), b = new(p.To.X, p.To.Z);
        float half = HalfExtent;
        float hw = p.Width * 0.5f;
        int minX = Math.Max(0, (int)((MathF.Min(a.X, b.X) - hw - 2 + half) / CellSize));
        int maxX = Math.Min(Size - 1, (int)((MathF.Max(a.X, b.X) + hw + 2 + half) / CellSize));
        int minZ = Math.Max(0, (int)((MathF.Min(a.Y, b.Y) - hw - 2 + half) / CellSize));
        int maxZ = Math.Min(Size - 1, (int)((MathF.Max(a.Y, b.Y) + hw + 2 + half) / CellSize));
        Vector2 ab = b - a;
        float abLenSq = MathF.Max(ab.LengthSquared(), 1e-4f);
        for (int z = minZ; z <= maxZ; z++)
        for (int x = minX; x <= maxX; x++)
        {
            Vector2 w = new(x * CellSize - half, z * CellSize - half);
            float t = Math.Clamp(Vector2.Dot(w - a, ab) / abLenSq, 0, 1);
            float d = Vector2.Distance(w, a + ab * t);
            if (d > hw + 1.2f) continue;
            float k = 1f - Akamsi.Core.MathX.SmoothStep(hw - 0.4f, hw + 1.2f, d);
            int i = z * Size + x;
            Colors[i] = Vector3.Lerp(Colors[i], color, k);
            if (p.Kind == "water") Heights[i] = Akamsi.Core.MathX.Lerp(Heights[i], WaterLevel - 0.8f, k);
            else if (flatten) Heights[i] = Akamsi.Core.MathX.Lerp(Heights[i], Heights[i] * 0.3f, k * 0.8f);
        }
    }

    public bool InBounds(float x, float z) => MathF.Abs(x) < HalfExtent - CellSize && MathF.Abs(z) < HalfExtent - CellSize;

    /// <summary>Bilinear height sample at world XZ.</summary>
    public float HeightAt(float x, float z)
    {
        float half = HalfExtent;
        float fx = Math.Clamp((x + half) / CellSize, 0, Size - 1.001f);
        float fz = Math.Clamp((z + half) / CellSize, 0, Size - 1.001f);
        int ix = (int)fx, iz = (int)fz;
        float tx = fx - ix, tz = fz - iz;
        float h00 = Heights[iz * Size + ix], h10 = Heights[iz * Size + ix + 1];
        float h01 = Heights[(iz + 1) * Size + ix], h11 = Heights[(iz + 1) * Size + ix + 1];
        return Akamsi.Core.MathX.Lerp(Akamsi.Core.MathX.Lerp(h00, h10, tx), Akamsi.Core.MathX.Lerp(h01, h11, tx), tz);
    }

    public Vector3 NormalAt(float x, float z)
    {
        float e = CellSize;
        float hl = HeightAt(x - e, z), hr = HeightAt(x + e, z);
        float hd = HeightAt(x, z - e), hu = HeightAt(x, z + e);
        return Vector3.Normalize(new Vector3(hl - hr, 2 * e, hd - hu));
    }

    public Vector3 Snap(Vector3 p) => new(p.X, HeightAt(p.X, p.Z), p.Z);

    public bool IsWater(float x, float z) => HeightAt(x, z) < WaterLevel;

    /// <summary>Studio sculpt brush: raise (+) or lower (-) heights in a radius with smooth falloff.</summary>
    public void Sculpt(Vector3 center, float radius, float amount)
    {
        float half = HalfExtent;
        int r = (int)MathF.Ceiling(radius / CellSize);
        int cx = (int)((center.X + half) / CellSize), cz = (int)((center.Z + half) / CellSize);
        for (int z = Math.Max(0, cz - r); z <= Math.Min(Size - 1, cz + r); z++)
        for (int x = Math.Max(0, cx - r); x <= Math.Min(Size - 1, cx + r); x++)
        {
            float dx = x * CellSize - half - center.X, dz = z * CellSize - half - center.Z;
            float d = MathF.Sqrt(dx * dx + dz * dz);
            if (d > radius) continue;
            float k = 1 - Akamsi.Core.MathX.SmoothStep(0, radius, d);
            Heights[z * Size + x] += amount * k;
        }
        Version++;
    }

    /// <summary>Ray vs heightfield (ray-march + bisection). Used by Studio picking.</summary>
    public bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out Vector3 hit)
    {
        float step = CellSize * 0.5f;
        float prevT = 0;
        for (float t = 0; t < maxDist; t += step)
        {
            Vector3 p = origin + dir * t;
            if (p.Y <= HeightAt(p.X, p.Z))
            {
                float lo = prevT, hi = t;
                for (int i = 0; i < 12; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    Vector3 m = origin + dir * mid;
                    if (m.Y <= HeightAt(m.X, m.Z)) hi = mid; else lo = mid;
                }
                hit = origin + dir * hi;
                return true;
            }
            prevT = t;
        }
        hit = default;
        return false;
    }
}
