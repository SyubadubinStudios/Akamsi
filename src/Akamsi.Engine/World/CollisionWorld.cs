using System.Numerics;

namespace Akamsi.Engine.World;

/// <summary>Static obstacle (oriented box or circle) in XZ with a height.</summary>
/// <summary>Box, circle, or (when <see cref="Ring"/> is set) an extruded polygon footprint (x,z pairs; Center/HalfExtents = its bounds).</summary>
public readonly record struct Obstacle(Vector3 Center, Vector3 HalfExtents, float Yaw, bool Circle, int Tag, float[]? Ring = null, IReadOnlyList<float[]>? Holes = null);

/// <summary>
/// Static collision for characters: obstacles stored in a uniform spatial hash grid so each character only tests
/// nearby shapes. Characters are vertical capsules approximated by circles in XZ (cheap, robust, deterministic).
/// </summary>
public sealed class CollisionWorld
{
    private readonly List<Obstacle> _obstacles = [];
    private readonly Dictionary<long, List<int>> _cells = new();
    private readonly float _cellSize;
    private readonly List<int> _scratch = [];
    private readonly HashSet<int> _seen = [];

    public CollisionWorld(float cellSize = 4f) => _cellSize = cellSize;

    public IReadOnlyList<Obstacle> Obstacles => _obstacles;
    public float BoundsHalfExtent { get; set; } = 78f;

    public void Clear()
    {
        _obstacles.Clear();
        _cells.Clear();
    }

    private long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

    public int Add(Obstacle o)
    {
        int id = _obstacles.Count;
        _obstacles.Add(o);
        float r = o.Circle ? o.HalfExtents.X : MathF.Sqrt(o.HalfExtents.X * o.HalfExtents.X + o.HalfExtents.Z * o.HalfExtents.Z);
        int x0 = (int)MathF.Floor((o.Center.X - r) / _cellSize), x1 = (int)MathF.Floor((o.Center.X + r) / _cellSize);
        int z0 = (int)MathF.Floor((o.Center.Z - r) / _cellSize), z1 = (int)MathF.Floor((o.Center.Z + r) / _cellSize);
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            long k = Key(x, z);
            if (!_cells.TryGetValue(k, out var list)) _cells[k] = list = [];
            list.Add(id);
        }
        return id;
    }

    /// <summary>Adds an extruded polygon (real building footprint). Concave shapes are fine.</summary>
    public int AddPolygon(float[] ring, float bottom, float top, int tag = 0, IReadOnlyList<float[]>? holes = null)
    {
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        for (int k = 0; k + 1 < ring.Length; k += 2)
        {
            minX = MathF.Min(minX, ring[k]); maxX = MathF.Max(maxX, ring[k]);
            minZ = MathF.Min(minZ, ring[k + 1]); maxZ = MathF.Max(maxZ, ring[k + 1]);
        }
        var center = new Vector3((minX + maxX) * 0.5f, (bottom + top) * 0.5f, (minZ + maxZ) * 0.5f);
        var half = new Vector3((maxX - minX) * 0.5f, (top - bottom) * 0.5f, (maxZ - minZ) * 0.5f);
        return Add(new Obstacle(center, half, 0, false, tag, ring, holes is { Count: > 0 } ? holes : null));
    }

    /// <summary>Obstacles whose cells overlap the circle.</summary>
    public List<int> Query(Vector3 center, float radius)
    {
        _scratch.Clear();
        _seen.Clear();
        int x0 = (int)MathF.Floor((center.X - radius) / _cellSize), x1 = (int)MathF.Floor((center.X + radius) / _cellSize);
        int z0 = (int)MathF.Floor((center.Z - radius) / _cellSize), z1 = (int)MathF.Floor((center.Z + radius) / _cellSize);
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            if (!_cells.TryGetValue(Key(x, z), out var list)) continue;
            foreach (int id in list) if (_seen.Add(id)) _scratch.Add(id);
        }
        return _scratch;
    }

    /// <summary>Pushes a circle out of all overlapping obstacles. Returns true if any collision happened.</summary>
    public bool Resolve(ref Vector3 position, float radius, float feetY, float height)
    {
        bool hit = false;
        for (int iter = 0; iter < 2; iter++)
        {
            foreach (int id in Query(position, radius + 0.1f))
            {
                var o = _obstacles[id];
                float top = o.Center.Y + o.HalfExtents.Y;
                float bottom = o.Center.Y - o.HalfExtents.Y;
                if (feetY >= top - 0.05f || feetY + height <= bottom) continue;
                if (PushOut(ref position, radius, o)) hit = true;
            }
        }
        float b = BoundsHalfExtent;
        position.X = Math.Clamp(position.X, -b, b);
        position.Z = Math.Clamp(position.Z, -b, b);
        return hit;
    }

    private static bool PushOut(ref Vector3 p, float r, in Obstacle o)
    {
        if (o.Ring is { } ring) return PushOutPolygon(ref p, r, ring, o.Holes);
        if (o.Circle)
        {
            float dx = p.X - o.Center.X, dz = p.Z - o.Center.Z;
            float rr = r + o.HalfExtents.X;
            float d2 = dx * dx + dz * dz;
            if (d2 >= rr * rr) return false;
            float d = MathF.Sqrt(MathF.Max(d2, 1e-6f));
            float push = rr - d;
            p.X += dx / d * push;
            p.Z += dz / d * push;
            return true;
        }
        // To obstacle local space (rotate by -yaw)
        float c = MathF.Cos(-o.Yaw), s = MathF.Sin(-o.Yaw);
        float lx = p.X - o.Center.X, lz = p.Z - o.Center.Z;
        float rx = lx * c + lz * s, rz = -lx * s + lz * c;
        float cx = Math.Clamp(rx, -o.HalfExtents.X, o.HalfExtents.X);
        float cz = Math.Clamp(rz, -o.HalfExtents.Z, o.HalfExtents.Z);
        float ddx = rx - cx, ddz = rz - cz;
        float dist2 = ddx * ddx + ddz * ddz;
        if (dist2 > r * r) return false;
        if (dist2 < 1e-8f)
        {
            // Center inside the box: push along the shallowest axis
            float px = o.HalfExtents.X - MathF.Abs(rx), pz = o.HalfExtents.Z - MathF.Abs(rz);
            if (px < pz) rx = MathF.Sign(rx == 0 ? 1 : rx) * (o.HalfExtents.X + r);
            else rz = MathF.Sign(rz == 0 ? 1 : rz) * (o.HalfExtents.Z + r);
        }
        else
        {
            float dist = MathF.Sqrt(dist2);
            float push = r - dist;
            rx += ddx / dist * push;
            rz += ddz / dist * push;
        }
        // back to world
        float c2 = MathF.Cos(o.Yaw), s2 = MathF.Sin(o.Yaw);
        p.X = o.Center.X + rx * c2 + rz * s2;
        p.Z = o.Center.Z - rx * s2 + rz * c2;
        return true;
    }

    private static bool PushOutPolygon(ref Vector3 p, float r, float[] ring, IReadOnlyList<float[]>? holes)
    {
        int n = ring.Length / 2;
        if (n < 3) return false;
        bool inside = Terrain.PointInRing(ring, p.X, p.Z);
        if (inside && holes is not null)
            foreach (var h in holes) if (Terrain.PointInRing(h, p.X, p.Z)) { inside = false; break; }
        float best = float.MaxValue;
        Vector2 bestPt = default;
        var q = new Vector2(p.X, p.Z);
        void Edges(float[] rg)
        {
            int m = rg.Length / 2;
            for (int i = 0, j = m - 1; i < m; j = i++)
            {
                var a = new Vector2(rg[j * 2], rg[j * 2 + 1]);
                var b = new Vector2(rg[i * 2], rg[i * 2 + 1]);
                var ab = b - a;
                float t = Math.Clamp(Vector2.Dot(q - a, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0, 1);
                var c = a + ab * t;
                float d = Vector2.DistanceSquared(q, c);
                if (d < best) { best = d; bestPt = c; }
            }
        }
        Edges(ring);
        if (holes is not null) foreach (var h in holes) Edges(h);
        float dist = MathF.Sqrt(best);
        if (!inside && dist >= r) return false;
        Vector2 dir = dist > 1e-5f ? (q - bestPt) / dist : Vector2.UnitX;
        if (inside) dir = -dir;                 // move across the nearest edge to the outside
        var target = bestPt + dir * (r + 0.01f);
        p.X = target.X;
        p.Z = target.Y;
        return true;
    }

    public bool IsBlocked(Vector3 p, float radius)
    {
        foreach (int id in Query(p, radius))
        {
            var o = _obstacles[id];
            var q = p;
            if (PushOut(ref q, radius, o)) return true;
        }
        return false;
    }

    /// <summary>
    /// How far (0..1) a camera can travel from <paramref name="target"/> toward <paramref name="desired"/>
    /// before entering an obstacle volume (XZ footprint plus vertical extent), keeping <paramref name="radius"/> clearance.
    /// </summary>
    public float CameraClip(Vector3 target, Vector3 desired, float radius = 0.35f)
    {
        Vector3 d = desired - target;
        float len = d.Length();
        if (len < 0.01f) return 1f;
        int steps = Math.Max(2, (int)(len / 0.25f));
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector3 p = target + d * t;
            foreach (int id in Query(p, radius))
            {
                var o = _obstacles[id];
                if (p.Y > o.Center.Y + o.HalfExtents.Y + radius || p.Y < o.Center.Y - o.HalfExtents.Y - radius) continue;
                var q = p;
                if (PushOut(ref q, radius, o)) return MathF.Max(0.08f, (i - 1) / (float)steps);
            }
        }
        return 1f;
    }

    /// <summary>Line of sight in XZ (sampled), used by AI perception.</summary>
    public bool LineOfSight(Vector3 from, Vector3 to, float eyeHeight = 1.5f)
    {
        Vector3 d = to - from;
        float len = MathF.Sqrt(d.X * d.X + d.Z * d.Z);
        int steps = Math.Max(1, (int)(len / 0.75f));
        for (int i = 1; i < steps; i++)
        {
            Vector3 p = from + d * (i / (float)steps);
            foreach (int id in Query(p, 0.05f))
            {
                var o = _obstacles[id];
                if (o.Center.Y + o.HalfExtents.Y < from.Y + eyeHeight * 0.6f) continue;
                var q = p;
                if (PushOut(ref q, 0.05f, o)) return false;
            }
        }
        return true;
    }
}
