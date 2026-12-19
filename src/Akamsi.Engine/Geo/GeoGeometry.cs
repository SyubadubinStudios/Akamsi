using System.Numerics;
using Akamsi.Engine.World;

namespace Akamsi.Engine.Geo;

/// <summary>Shared geometry helpers so rendering and collision agree on where real buildings stand.</summary>
public static class GeoGeometry
{
    /// <summary>Ground height under a footprint: the lowest terrain sample at its corners (buildings sink slightly into slopes).</summary>
    public static float BaseHeight(Terrain terrain, float[] ring)
    {
        float min = float.MaxValue;
        for (int k = 0; k + 1 < ring.Length; k += 2) min = MathF.Min(min, terrain.HeightAt(ring[k], ring[k + 1]));
        return min == float.MaxValue ? 0 : min - 0.3f;
    }

    public static float SignedArea(float[] ring)
    {
        double a = 0;
        int n = ring.Length / 2;
        for (int i = 0, j = n - 1; i < n; j = i++) a += (double)ring[j * 2] * ring[i * 2 + 1] - (double)ring[i * 2] * ring[j * 2 + 1];
        return (float)(a * 0.5);
    }

    public static Vector2 Centroid(float[] ring)
    {
        Vector2 c = default;
        int n = ring.Length / 2;
        for (int i = 0; i < n; i++) c += new Vector2(ring[i * 2], ring[i * 2 + 1]);
        return n > 0 ? c / n : c;
    }

    /// <summary>
    /// Triangulates a simple polygon with optional holes (ear clipping; holes are bridged to the outer ring).
    /// Returns the merged vertex list and triangle indices into it. Orientation of the output is normalized by the caller.
    /// </summary>
    public static (List<Vector2> Points, List<int> Triangles) Triangulate(float[] outer, IReadOnlyList<float[]>? holes = null)
    {
        var pts = ToList(outer);
        if (Area(pts) < 0) pts.Reverse();                     // outer: counter-clockwise in (x,z)
        if (holes is not null)
        {
            // Bridge holes from the one with the right-most vertex first (standard approach).
            var hs = holes.Select(ToList).Where(h => h.Count >= 3).ToList();
            foreach (var h in hs) if (Area(h) > 0) h.Reverse(); // holes: clockwise
            hs.Sort((a, b) => b.Max(p => p.X).CompareTo(a.Max(p => p.X)));
            foreach (var h in hs) Bridge(pts, h);
        }
        var tris = new List<int>();
        var idx = Enumerable.Range(0, pts.Count).ToList();
        int guard = idx.Count * idx.Count + 16;
        while (idx.Count > 3 && guard-- > 0)
        {
            bool clipped = false;
            for (int i = 0; i < idx.Count; i++)
            {
                int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                if (Cross(pts[a], pts[b], pts[c]) <= 1e-7f) continue;   // reflex
                bool ear = true;
                for (int k = 0; k < idx.Count && ear; k++)
                {
                    int p = idx[k];
                    if (p == a || p == b || p == c) continue;
                    if (pts[p] == pts[a] || pts[p] == pts[b] || pts[p] == pts[c]) continue; // bridge duplicates
                    if (InTri(pts[p], pts[a], pts[b], pts[c])) ear = false;
                }
                if (!ear) continue;
                tris.Add(a); tris.Add(b); tris.Add(c);
                idx.RemoveAt(i);
                clipped = true;
                break;
            }
            if (!clipped) break; // degenerate input: stop rather than loop
        }
        if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
        return (pts, tris);
    }

    private static List<Vector2> ToList(float[] r)
    {
        var l = new List<Vector2>(r.Length / 2);
        for (int k = 0; k + 1 < r.Length; k += 2)
        {
            var p = new Vector2(r[k], r[k + 1]);
            if (l.Count == 0 || Vector2.DistanceSquared(l[^1], p) > 1e-6f) l.Add(p);
        }
        if (l.Count > 1 && Vector2.DistanceSquared(l[0], l[^1]) < 1e-6f) l.RemoveAt(l.Count - 1);
        return l;
    }

    private static float Area(List<Vector2> p)
    {
        float a = 0;
        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) a += p[j].X * p[i].Y - p[i].X * p[j].Y;
        return a * 0.5f;
    }

    private static void Bridge(List<Vector2> outer, List<Vector2> hole)
    {
        int hi = 0;
        for (int i = 1; i < hole.Count; i++) if (hole[i].X > hole[hi].X) hi = i;
        var hp = hole[hi];
        int best = -1;
        float bestD = float.MaxValue;
        for (int i = 0; i < outer.Count; i++)
        {
            if (outer[i].X < hp.X) continue;
            float d = Vector2.DistanceSquared(outer[i], hp);
            if (d < bestD) { bestD = d; best = i; }
        }
        if (best < 0)
            for (int i = 0; i < outer.Count; i++)
            {
                float d = Vector2.DistanceSquared(outer[i], hp);
                if (d < bestD) { bestD = d; best = i; }
            }
        var insert = new List<Vector2>(hole.Count + 2);
        for (int k = 0; k <= hole.Count; k++) insert.Add(hole[(hi + k) % hole.Count]);
        insert.Add(outer[best]);
        outer.InsertRange(best + 1, insert);
    }

    private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c) =>
        Cross(a, b, p) >= 0 && Cross(b, c, p) >= 0 && Cross(c, a, p) >= 0;
}
