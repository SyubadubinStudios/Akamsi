using System.Numerics;
using Akamsi.Engine.Geo;
using Akamsi.Engine.World;
using Raylib_cs;

namespace Akamsi.Rendering;

/// <summary>
/// Extrudes real OpenStreetMap building footprints into spatially chunked static meshes below raylib's 16-bit index limit.
/// Applies authentic Hejaz architectural detailing: vertical sandstone/marble pilaster bays, warm recessed arched galleries
/// for mosques, bronze-tinted segmented window bays for hotels/civic buildings, cornice parapets, and polished marble Hijr Ismail.
/// </summary>
internal sealed class GeoMeshes : IDisposable
{
    public readonly List<(Mesh Mesh, Vector3 Center, float Radius)> Chunks = [];
    public int Buildings { get; private set; }

    private const float FloorH = 3.8f;
    private const float MosqueFloorH = 6.2f;
    private const float ChunkSize = 160f;

    // Warm Hejaz architectural facade palette (Makkah/Madinah travertine, sandstone, cream marble, limestone).
    private static readonly Vector3[] Palette =
    [
        new(0.91f, 0.87f, 0.79f), new(0.86f, 0.80f, 0.70f), new(0.82f, 0.75f, 0.64f),
        new(0.88f, 0.85f, 0.78f), new(0.79f, 0.73f, 0.64f), new(0.85f, 0.78f, 0.67f),
    ];

    public void Build(Terrain terrain)
    {
        Dispose();
        var buildings = terrain.Buildings;
        if (buildings.Count == 0) return;
        var groups = new Dictionary<(int, int), List<GeoBuilding>>();
        foreach (var b in buildings)
        {
            if (b.Ring.Length < 6) continue;
            var c = GeoGeometry.Centroid(b.Ring);
            var key = ((int)MathF.Floor(c.X / ChunkSize), (int)MathF.Floor(c.Y / ChunkSize));
            if (!groups.TryGetValue(key, out var list)) groups[key] = list = [];
            list.Add(b);
        }
        var mb = new MeshBuilder();
        var bmin = new Vector3(float.MaxValue);
        var bmax = new Vector3(float.MinValue);
        void Flush()
        {
            if (mb.VertexCount == 0) return;
            var center = (bmin + bmax) * 0.5f;
            Chunks.Add((mb.Upload(), center, Vector3.Distance(bmin, bmax) * 0.5f));
            mb.Clear();
            bmin = new Vector3(float.MaxValue);
            bmax = new Vector3(float.MinValue);
        }
        foreach (var list in groups.Values)
        {
            foreach (var b in list)
            {
                int totalPts = b.Ring.Length / 2 + (b.Holes?.Sum(h => h.Length / 2) ?? 0);
                int levels = Math.Max(1, (int)(b.Height / (b.Kind is "mosque" or "religious" ? MosqueFloorH : FloorH)));
                int estimate = totalPts * levels * 18 + totalPts * 8;
                if (mb.VertexCount + estimate > 58000) Flush();
                if (estimate > 58000)
                {
                    // Very large complex polygon (like Masjidil Haram): flush cleanly before and after so it gets its own chunk!
                    Flush();
                }
                float baseY = GeoGeometry.BaseHeight(terrain, b.Ring);
                AddBuilding(mb, b, baseY, highDetail: estimate < 46000);
                Buildings++;
                for (int k = 0; k + 1 < b.Ring.Length; k += 2)
                {
                    bmin = Vector3.Min(bmin, new Vector3(b.Ring[k], baseY + b.MinHeight, b.Ring[k + 1]));
                    bmax = Vector3.Max(bmax, new Vector3(b.Ring[k], baseY + b.Height, b.Ring[k + 1]));
                }
                if (mb.VertexCount > 48000) Flush();
            }
            Flush();
        }
    }

    private static Vector3 FacadeColor(GeoBuilding b)
    {
        if (b.Color != 0) return new Vector3(((b.Color >> 16) & 0xFF) / 255f, ((b.Color >> 8) & 0xFF) / 255f, (b.Color & 0xFF) / 255f);
        int h = (int)(MathF.Abs(b.Ring[0] * 7.31f + b.Ring[1] * 3.17f) % Palette.Length);
        return b.Kind switch
        {
            "mosque" or "religious" => new Vector3(0.91f, 0.87f, 0.78f),
            "wall" => new Vector3(0.94f, 0.92f, 0.88f),
            "tent" => new Vector3(0.97f, 0.96f, 0.93f),
            "roof" or "canopy" => new Vector3(0.92f, 0.89f, 0.82f),
            _ => Palette[h],
        };
    }

    private static void AddBuilding(MeshBuilder mb, GeoBuilding b, float baseY, bool highDetail)
    {
        Vector3 facade = FacadeColor(b);
        bool isMosque = b.Kind is "mosque" or "religious";
        bool isWall = b.Kind == "wall";
        bool isCanopy = b.Kind is "roof" or "canopy";
        bool isHijr = isWall && (b.Name?.Contains("Hijr", StringComparison.OrdinalIgnoreCase) ?? false);

        float y0 = baseY + b.MinHeight;
        float y1 = baseY + MathF.Max(b.Height, b.MinHeight + 0.5f);
        // Anchor solid ground buildings slightly below terrain so slopes never create gaps
        float wallY0 = b.MinHeight <= 0.1f ? y0 - 0.8f : y0;

        Vector3 stoneTrim = facade * 0.86f;
        Vector3 plinthCol = facade * 0.78f;
        Vector3 windowCol = isMosque
            ? new Vector3(0.36f, 0.30f, 0.22f)   // warm recessed shadowed gallery archway
            : new Vector3(0.34f, 0.36f, 0.38f);  // warm bronze-tinted Arabian glass

        bool detailed = !isCanopy && !isWall && b.Kind != "tent" && (y1 - y0 > 4.5f);
        AddWalls(mb, b.Ring, wallY0, y0, y1, facade, stoneTrim, plinthCol, windowCol, isMosque, isHijr, detailed, highDetail, invertNormal: false);
        if (b.Holes is not null)
        {
            foreach (var h in b.Holes)
                AddWalls(mb, h, wallY0, y0, y1, facade, stoneTrim, plinthCol, windowCol, isMosque, isHijr, detailed, highDetail, invertNormal: true);
        }

        // Roof cap (and warm coffered underside for raised Mas'a/Jamarat roofs)
        var (pts, tris) = GeoGeometry.Triangulate(b.Ring, b.Holes);
        Vector3 roofCol = isHijr ? new Vector3(0.95f, 0.93f, 0.88f) : facade * 0.91f;
        AddCap(mb, pts, tris, y1, Vector3.UnitY, roofCol, isHijr ? 0.24f : 0.78f, 0f);
        if (b.MinHeight > 0.5f)
        {
            // Bright warm underside for covered galleries (Mas'a corridor ceiling!)
            AddCap(mb, pts, tris, y0, -Vector3.UnitY, new Vector3(0.93f, 0.90f, 0.83f), 0.70f, isCanopy ? 0.10f : 0f);
        }
    }

    private static void AddCap(MeshBuilder mb, List<Vector2> pts, List<int> tris, float y, Vector3 n, Vector3 color, float rough, float emissive)
    {
        int start = mb.VertexCount;
        var c = ToColor(color);
        var m = new Vector2(emissive, rough);
        foreach (var p in pts)
        {
            mb.Positions.Add(new Vector3(p.X, y, p.Y));
            mb.Normals.Add(n);
            mb.Colors.Add(c);
            mb.Material.Add(m);
        }
        foreach (int i in tris) mb.Indices.Add(start + i);
    }

    private static void AddWalls(
        MeshBuilder mb, float[] ring, float wallY0, float groundY, float y1,
        Vector3 facade, Vector3 trim, Vector3 plinth, Vector3 window,
        bool isMosque, bool isHijr, bool detailed, bool highDetail, bool invertNormal)
    {
        int n = ring.Length / 2;
        float area = GeoGeometry.SignedArea(ring);
        float orientSign = (area > 0 ? -1f : 1f) * (invertNormal ? -1f : 1f);
        float floorH = isMosque ? MosqueFloorH : FloorH;
        float wallRough = isHijr ? 0.22f : isMosque ? 0.55f : 0.74f;

        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            var a = new Vector3(ring[i * 2], 0, ring[i * 2 + 1]);
            var b = new Vector3(ring[j * 2], 0, ring[j * 2 + 1]);
            var edge = b - a;
            float len = edge.Length();
            if (len < 0.15f) continue;

            var nrm = Vector3.Normalize(new Vector3(edge.Z, 0, -edge.X)) * orientSign;

            if (isHijr)
            {
                // Polished cream-marble Hijr Ismail arc wall with subtle gold upper trim band!
                float bandY = y1 - 0.16f;
                Quad(mb, a, b, wallY0, bandY, nrm, facade, 0f, 0.22f);
                Quad(mb, a, b, bandY, y1, nrm, new Vector3(0.86f, 0.74f, 0.42f), 0.04f, 0.28f);
                continue;
            }

            if (!detailed)
            {
                Quad(mb, a, b, wallY0, y1, nrm, facade, 0f, wallRough);
                continue;
            }

            // 1. Stone ground-floor plinth / dado band (anchors building cleanly to terrain)
            float plinthTop = MathF.Min(groundY + 1.4f, y1 - 1.0f);
            Quad(mb, a, b, wallY0, plinthTop, nrm, plinth, 0f, 0.80f);

            // 2. Crown parapet cornice at top of building
            float corniceBot = MathF.Max(plinthTop, y1 - 1.05f);
            Quad(mb, a, b, corniceBot, y1, nrm, trim, 0f, 0.65f);

            // 3. Multi-story architectural bays segmented BOTH vertically (pilasters) and horizontally (cornice sills)!
            // Keep bay count reasonable so huge complexes stay well under the 16-bit vertex cap.
            float bayPitch = isMosque ? 9.5f : 7.0f;
            int bays = (highDetail && len > 4.2f) ? Math.Clamp((int)MathF.Round(len / bayPitch), 1, 10) : 1;

            for (float y = plinthTop; y < corniceBot - 0.1f; y += floorH)
            {
                float top = MathF.Min(y + floorH, corniceBot);
                float bandH = top - y;
                float sillH = bandH * (isMosque ? 0.34f : 0.48f);
                float winBot = y + sillH;
                float winTop = top - bandH * 0.12f;

                // Continuous horizontal floor slab / spandrel band
                Quad(mb, a, b, y, winBot, nrm, facade, 0f, wallRough);
                Quad(mb, a, b, winTop, top, nrm, trim, 0f, wallRough);

                if (len < 3.2f || bandH < 1.8f)
                {
                    Quad(mb, a, b, winBot, winTop, nrm, facade, 0f, wallRough);
                    continue;
                }

                // Segmented vertical pilaster piers + recessed window/arch bays!
                float winEmissive = isMosque ? 0.15f : 0.05f;
                float winRough = isMosque ? 0.62f : 0.14f;
                for (int k = 0; k < bays; k++)
                {
                    float t0 = k / (float)bays;
                    float t1 = (k + 1) / (float)bays;
                    float pierFrac = isMosque ? 0.18f : 0.14f;
                    float wt0 = t0 + (t1 - t0) * pierFrac;
                    float wt1 = t1 - (t1 - t0) * pierFrac;

                    var p0 = Vector3.Lerp(a, b, t0);
                    var pw0 = Vector3.Lerp(a, b, wt0);
                    var pw1 = Vector3.Lerp(a, b, wt1);
                    var p1 = Vector3.Lerp(a, b, t1);

                    // Left pier, recessed window/gallery opening, right pier
                    Quad(mb, p0, pw0, winBot, winTop, nrm, facade * 0.97f, 0f, wallRough);
                    Quad(mb, pw0, pw1, winBot, winTop, nrm, window, winEmissive, winRough);
                    Quad(mb, pw1, p1, winBot, winTop, nrm, facade * 0.97f, 0f, wallRough);
                }
            }
        }
    }

    private static void Quad(MeshBuilder mb, Vector3 a, Vector3 b, float y0, float y1, Vector3 n, Vector3 color, float emissive, float rough)
    {
        if (y1 <= y0 + 0.01f) return;
        int s = mb.VertexCount;
        var c = ToColor(color);
        var mat = new Vector2(emissive, rough);
        foreach (var p in new[] { a with { Y = y0 }, b with { Y = y0 }, b with { Y = y1 }, a with { Y = y1 } })
        {
            mb.Positions.Add(p);
            mb.Normals.Add(n);
            mb.Colors.Add(c);
            mb.Material.Add(mat);
        }
        mb.Indices.Add(s); mb.Indices.Add(s + 1); mb.Indices.Add(s + 2);
        mb.Indices.Add(s); mb.Indices.Add(s + 2); mb.Indices.Add(s + 3);
    }

    private static Color ToColor(Vector3 c) =>
        new((byte)Math.Clamp(c.X * 255, 0, 255), (byte)Math.Clamp(c.Y * 255, 0, 255), (byte)Math.Clamp(c.Z * 255, 0, 255), (byte)255);

    public void Dispose()
    {
        foreach (var c in Chunks) Raylib.UnloadMesh(c.Mesh);
        Chunks.Clear();
        Buildings = 0;
    }
}
