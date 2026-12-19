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
    public string Theme { get; }
    public float[] Heights { get; }
    public Vector3[] Colors { get; }
    public int Version { get; private set; }

    private static readonly Vector3 Grass = new(0.28f, 0.50f, 0.19f);
    private static readonly Vector3 GrassDry = new(0.45f, 0.56f, 0.24f);
    private static readonly Vector3 JungleMoss = new(0.16f, 0.37f, 0.15f);
    private static readonly Vector3 JungleHumus = new(0.26f, 0.23f, 0.14f);
    private static readonly Vector3 SkyTurf = new(0.24f, 0.55f, 0.24f);
    private static readonly Vector3 SkyTurfGold = new(0.44f, 0.65f, 0.27f);
    private static readonly Vector3 SkyCliff = new(0.76f, 0.74f, 0.67f);
    private static readonly Vector3 KarstRock = new(0.60f, 0.58f, 0.53f);
    private static readonly Vector3 VolcanicRock = new(0.36f, 0.35f, 0.34f);
    private static readonly Vector3 StonePlaza = new(0.50f, 0.49f, 0.45f);
    private static readonly Vector3 Konblok = new(0.64f, 0.61f, 0.56f);
    private static readonly Vector3 Road = new(0.32f, 0.32f, 0.35f);
    private static readonly Vector3 Dirt = new(0.54f, 0.41f, 0.27f);
    private static readonly Vector3 Sand = new(0.84f, 0.75f, 0.54f);
    private static readonly Vector3 Field = new(0.46f, 0.64f, 0.24f);
    private static readonly Vector3 Mud = new(0.30f, 0.32f, 0.24f);
    private static readonly Vector3 Marble = new(0.94f, 0.93f, 0.90f);
    private static readonly Vector3 Plaza = new(0.78f, 0.74f, 0.67f);
    private static readonly Vector3 Asphalt = new(0.24f, 0.25f, 0.28f);
    private static readonly Vector3 Rock = new(0.52f, 0.46f, 0.40f);
    private static readonly Vector3 DesertSand = new(0.84f, 0.72f, 0.53f);
    private static readonly Vector3 DesertRock = new(0.60f, 0.48f, 0.40f);
    private static readonly Vector3 CityGround = new(0.72f, 0.68f, 0.62f);
    private static readonly Vector3 WaterBlue = new(0.22f, 0.42f, 0.48f);

    /// <summary>The real-world data this terrain was built from (null for procedural kampung terrain).</summary>
    public GeoData? Geo { get; private set; }

    /// <summary>All extruded shapes: real buildings from <see cref="Geo"/> plus scene-defined ones.</summary>
    public IReadOnlyList<GeoBuilding> Buildings { get; private set; } = [];

    public Terrain(TerrainSettings s)
    {
        Size = Math.Clamp(s.Size, 16, 1024);
        CellSize = Math.Clamp(s.CellSize, 0.25f, 8f);
        WaterLevel = s.WaterLevel;
        Theme = s.Theme;
        Heights = new float[Size * Size];
        Colors = new Vector3[Size * Size];
        Generate(s);
    }

    public void Generate(TerrainSettings s)
    {
        var noise = new float[Size * Size];
        var detail = new float[Size * Size];
        NativeKernels.FbmHeightmap(noise, Size, Size, s.Seed, 0.035f * CellSize, 5);
        NativeKernels.FbmHeightmap(detail, Size, Size, s.Seed + 911u, 0.13f * CellSize, 4);
        float half = HalfExtent;
        bool night = s.Theme == "horror";
        bool nusantara = s.Theme == "nusantara";
        bool rimba = s.Theme == "rimba";
        bool langit = s.Theme == "langit";
        bool pasar = s.Theme == "pasar";

        for (int z = 0; z < Size; z++)
        for (int x = 0; x < Size; x++)
        {
            int i = z * Size + x;
            float wx = x * CellSize - half, wz = z * CellSize - half;
            float n = noise[i];
            float d = detail[i];

            if (langit)
            {
                // Sculpted elevated floating sky-island plateaus connected by elevated land-bridges above a Cloud Sea!
                float mCenter = 1f - Akamsi.Core.MathX.SmoothStep(21f, 30f, MathF.Sqrt((wx * 1.15f) * (wx * 1.15f) + (wz + 6f) * (wz + 6f)));
                float mEast   = 1f - Akamsi.Core.MathX.SmoothStep(16.5f, 23.5f, MathF.Sqrt((wx - 40f) * (wx - 40f) + wz * wz));
                float mWest   = 1f - Akamsi.Core.MathX.SmoothStep(16.5f, 23.5f, MathF.Sqrt((wx + 40f) * (wx + 40f) + wz * wz));
                float mNorth  = 1f - Akamsi.Core.MathX.SmoothStep(16.5f, 23.5f, MathF.Sqrt(wx * wx + (wz - 44f) * (wz - 44f)));
                float mBrE = BridgeMask(wx, wz, 0, -10, 40, 0, 4.6f, 8.6f);
                float mBrW = BridgeMask(wx, wz, 0, -10, -40, 0, 4.6f, 8.6f);
                float mBrN = BridgeMask(wx, wz, 0, -10, 0, 44, 4.6f, 8.6f);
                float island = MathF.Max(MathF.Max(mCenter, mEast), MathF.Max(MathF.Max(mWest, mNorth), MathF.Max(mBrE, MathF.Max(mBrW, mBrN))));
                float plateauY = 2.2f + (n - 0.5f) * 0.55f + (d - 0.5f) * 0.22f;
                float abyssY = -2.2f + (n - 0.5f) * 0.4f;
                Heights[i] = Akamsi.Core.MathX.Lerp(abyssY, plateauY, island);
            }
            else
            {
                float r = MathF.Sqrt(wx * wx + wz * wz);
                float hillMask = Akamsi.Core.MathX.SmoothStep(s.FlatRadius, s.FlatRadius + 30f, r);
                float gentle = (n - 0.5f) * 0.55f + (d - 0.5f) * 0.16f;
                float h = gentle + hillMask * n * s.HillHeight * 2.2f;
                // Legenda Nusantara: gentle slope down to golden Pantai Selatan southern coast (z < -48)
                if (nusantara && wz < -46f)
                {
                    float coast = Akamsi.Core.MathX.SmoothStep(-46f, -64f, wz);
                    h = Akamsi.Core.MathX.Lerp(h, WaterLevel - 0.55f, coast);
                }
                Heights[i] = h;
            }
        }

        // Second pass: biome-rich, slope-aware & shoreline-aware natural ground coloration!
        for (int z = 0; z < Size; z++)
        for (int x = 0; x < Size; x++)
        {
            int i = z * Size + x;
            float wx = x * CellSize - half, wz = z * CellSize - half;
            float h = Heights[i];
            float n = noise[i];
            float d = detail[i];
            int xl = Math.Max(0, x - 1), xr = Math.Min(Size - 1, x + 1);
            int zd = Math.Max(0, z - 1), zu = Math.Min(Size - 1, z + 1);
            float slope = (MathF.Abs(Heights[z * Size + xr] - Heights[z * Size + xl]) + MathF.Abs(Heights[zu * Size + x] - Heights[zd * Size + x])) / (2f * CellSize);

            Vector3 col;
            if (langit)
            {
                col = Vector3.Lerp(SkyTurf, SkyTurfGold, Math.Clamp(n * 0.7f + d * 0.45f - 0.15f, 0, 1));
                float cliff = Akamsi.Core.MathX.SmoothStep(0.18f, 0.52f, slope);
                col = Vector3.Lerp(col, Vector3.Lerp(SkyCliff, SkyCliff * 0.82f, d), cliff);
                if (h < WaterLevel + 0.35f) col = Vector3.Lerp(SkyCliff * 0.78f, col, Akamsi.Core.MathX.SmoothStep(WaterLevel - 0.4f, WaterLevel + 0.35f, h));
            }
            else if (nusantara)
            {
                col = Vector3.Lerp(JungleMoss, Grass, Math.Clamp(n * 0.85f + d * 0.35f - 0.18f, 0, 1));
                float humus = Akamsi.Core.MathX.SmoothStep(0.58f, 0.82f, d) * (1f - Akamsi.Core.MathX.SmoothStep(2.0f, 5.5f, h));
                col = Vector3.Lerp(col, JungleHumus, humus * 0.42f);
                float rock = Akamsi.Core.MathX.SmoothStep(0.26f, 0.62f, slope);
                col = Vector3.Lerp(col, Vector3.Lerp(VolcanicRock, JungleMoss * 0.85f, d * 0.4f), rock);
                if (wz < -42f || h < WaterLevel + 0.85f)
                {
                    float beach = MathF.Max(Akamsi.Core.MathX.SmoothStep(-42f, -54f, wz) * 0.85f, 1f - Akamsi.Core.MathX.SmoothStep(WaterLevel - 0.1f, WaterLevel + 0.85f, h));
                    col = Vector3.Lerp(col, Vector3.Lerp(Sand, Sand * 0.86f, d), Math.Clamp(beach, 0, 1));
                }
            }
            else if (rimba)
            {
                col = Vector3.Lerp(JungleMoss, new Vector3(0.32f, 0.52f, 0.18f), Math.Clamp(n * 0.75f + d * 0.45f - 0.15f, 0, 1));
                float loam = Akamsi.Core.MathX.SmoothStep(0.55f, 0.82f, d);
                col = Vector3.Lerp(col, JungleHumus, loam * 0.38f);
                float karst = Akamsi.Core.MathX.SmoothStep(0.24f, 0.58f, slope);
                col = Vector3.Lerp(col, Vector3.Lerp(KarstRock, JungleMoss, 0.25f * d), karst);
                float shore = 1f - Akamsi.Core.MathX.SmoothStep(WaterLevel - 0.05f, WaterLevel + 0.75f, h);
                col = Vector3.Lerp(col, Vector3.Lerp(Mud, Sand * 0.85f, d), shore * 0.85f);
            }
            else if (pasar)
            {
                col = Vector3.Lerp(new Vector3(0.23f, 0.44f, 0.17f), new Vector3(0.38f, 0.55f, 0.22f), Math.Clamp(n * 0.7f + d * 0.4f - 0.12f, 0, 1));
                float rock = Akamsi.Core.MathX.SmoothStep(0.30f, 0.65f, slope);
                col = Vector3.Lerp(col, Rock, rock * 0.75f);
                float shore = 1f - Akamsi.Core.MathX.SmoothStep(WaterLevel - 0.05f, WaterLevel + 0.65f, h);
                col = Vector3.Lerp(col, Sand * 0.85f, shore * 0.75f);
            }
            else
            {
                col = Vector3.Lerp(Grass, GrassDry, Math.Clamp(n * 0.85f + d * 0.35f - 0.22f, 0, 1));
                float rock = Akamsi.Core.MathX.SmoothStep(0.28f, 0.65f, slope);
                col = Vector3.Lerp(col, Rock, rock * 0.70f);
                float shore = 1f - Akamsi.Core.MathX.SmoothStep(WaterLevel - 0.05f, WaterLevel + 0.60f, h);
                col = Vector3.Lerp(col, Sand, shore * 0.70f);
                if (night) col *= new Vector3(0.75f, 0.80f, 0.78f);
            }
            Colors[i] = col;
        }
        Geo = GeoData.Load(s.GeoSource);
        Buildings = [.. (Geo?.Buildings ?? []).Where(b => !Excluded(b, s.ExcludeRings)), .. s.Buildings];
        if (Geo is not null) ApplyGeo(Geo, s);
        foreach (var a in s.Areas) PaintArea(a.Kind, a.Ring, a.FlattenTo);
        foreach (var p in s.Paths) Paint(p);
        Version++;
    }

    private static float BridgeMask(float wx, float wz, float ax, float az, float bx, float bz, float innerHalfW, float outerHalfW)
    {
        float abx = bx - ax, abz = bz - az;
        float lenSq = MathF.Max(abx * abx + abz * abz, 1e-4f);
        float t = Math.Clamp(((wx - ax) * abx + (wz - az) * abz) / lenSq, 0f, 1f);
        float dx = wx - (ax + abx * t), dz = wz - (az + abz * t);
        return 1f - Akamsi.Core.MathX.SmoothStep(innerHalfW, outerHalfW, MathF.Sqrt(dx * dx + dz * dz));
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
        "road" => Road, "race_road" => Asphalt, "dirt" => Dirt, "sand" => DesertSand, "field" => Field, "water" => WaterBlue, "marble" => Marble,
        "plaza" or "jamarat" => Plaza, "stone_plaza" => StonePlaza, "konblok" => Konblok,
        "haram" or "haram_courtyard" or "landmark_floor" => Marble, "asphalt" => Asphalt, "rock" => Rock, "grass" => Grass, "parking" => Asphalt * 1.15f, _ => Dirt,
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
        bool isPaved = kind is "stone_plaza" or "konblok" or "plaza";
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
            else if (isPaved)
            {
                // Authentic Indonesian paving blocks / Javanese flagstone subtle checker & joint variation
                int gx = i % Size, gz = i / Size;
                float wx = gx * CellSize - half, wz = gz * CellSize - half;
                float tile = kind == "stone_plaza" ? 2.5f : 2.0f;
                int tx = (int)MathF.Floor(wx / tile), tz = (int)MathF.Floor(wz / tile);
                float tone = ((tx + tz) & 1) == 0 ? 1.03f : 0.94f;
                Colors[i] = color * tone;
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
        float abLen = MathF.Max(ab.Length(), 1e-4f);
        float abLenSq = abLen * abLen;
        bool isRiver = p.Kind == "water";
        bool isRace = p.Kind == "race_road";
        bool isRoad = p.Kind is "road" or "asphalt" or "race_road";
        float margin = isRiver ? 2.6f : 1.3f;
        for (int z = minZ; z <= maxZ; z++)
        for (int x = minX; x <= maxX; x++)
        {
            Vector2 w = new(x * CellSize - half, z * CellSize - half);
            float t = Math.Clamp(Vector2.Dot(w - a, ab) / abLenSq, 0, 1);
            float d = Vector2.Distance(w, a + ab * t);
            if (d > hw + margin) continue;
            float k = 1f - Akamsi.Core.MathX.SmoothStep(hw - 0.4f, hw + 1.2f, d);
            int i = z * Size + x;
            if (isRiver)
            {
                // Carved natural riverbed with wet sandy/pebble embankment along both shores!
                float bank = 1f - Akamsi.Core.MathX.SmoothStep(hw - 0.2f, hw + margin, d);
                Colors[i] = Vector3.Lerp(Colors[i], Vector3.Lerp(Sand * 0.82f, Mud, 0.45f), bank * 0.85f);
                Colors[i] = Vector3.Lerp(Colors[i], color, k);
                Heights[i] = Akamsi.Core.MathX.Lerp(Heights[i], WaterLevel - 1.05f, k);
            }
            else
            {
                Vector3 c = color;
                if (isRace)
                {
                    // Crisp racing asphalt + red/white track edge shoulder + dashed white center lane!
                    float along = t * abLen;
                    if (d < 0.35f && ((int)(along * 0.35f) & 1) == 0) c = new Vector3(0.86f, 0.84f, 0.78f);
                    else if (d > hw - 0.75f && d <= hw + 0.15f) c = ((int)(along * 0.5f) & 1) == 0 ? new Vector3(0.80f, 0.22f, 0.18f) : new Vector3(0.88f, 0.86f, 0.82f);
                }
                else if (isRoad && d > hw - 0.55f && d <= hw + 0.25f)
                {
                    c = Vector3.Lerp(color, Plaza * 0.78f, 0.55f); // light concrete roadside shoulder curb
                }
                Colors[i] = Vector3.Lerp(Colors[i], c, k);
                if (flatten && Theme != "langit") Heights[i] = Akamsi.Core.MathX.Lerp(Heights[i], Heights[i] * 0.3f, k * 0.8f);
            }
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
