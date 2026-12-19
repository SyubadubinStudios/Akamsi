using System.Numerics;
using Akamsi.Engine.World;
using Akamsi.Native;

namespace Akamsi.AI;

/// <summary>
/// Walkability grid derived from the collision world and terrain (water/steep = blocked).
/// Provides A* paths for individuals and native BFS flow fields for crowds chasing a shared target.
/// </summary>
public sealed class NavGrid
{
    public int Width { get; }
    public int Height { get; }
    public float CellSize { get; }
    public float Origin { get; }  // world coordinate of cell 0 (both axes)
    private readonly byte[] _blocked;
    private readonly ushort[] _flow;
    private int _flowTarget = -1;
    private float _flowAge;

    // A* scratch buffers (reused, no per-query allocation)
    private readonly float[] _g;
    private readonly int[] _parent;
    private readonly int[] _stamp;
    private int _stampId;
    private readonly PriorityQueue<int, float> _open = new();

    public NavGrid(Terrain terrain, CollisionWorld collision, float cellSize = 1f, float agentRadius = 0.35f)
    {
        CellSize = cellSize;
        float half = terrain.HalfExtent - 1;
        Origin = -half;
        Width = Height = (int)(half * 2 / cellSize);
        int n = Width * Height;
        _blocked = new byte[n];
        _flow = new ushort[n];
        _g = new float[n];
        _parent = new int[n];
        _stamp = new int[n];
        for (int z = 0; z < Height; z++)
        for (int x = 0; x < Width; x++)
        {
            Vector3 p = CellCenter(x, z);
            bool blocked = terrain.IsWater(p.X, p.Z) || terrain.NormalAt(p.X, p.Z).Y < 0.72f;
            if (!blocked)
            {
                p.Y = terrain.HeightAt(p.X, p.Z);
                blocked = collision.IsBlocked(p, agentRadius);
            }
            _blocked[z * Width + x] = blocked ? (byte)1 : (byte)0;
        }
    }

    public Vector3 CellCenter(int x, int z) => new(Origin + (x + 0.5f) * CellSize, 0, Origin + (z + 0.5f) * CellSize);

    public bool ToCell(Vector3 p, out int x, out int z)
    {
        x = (int)((p.X - Origin) / CellSize);
        z = (int)((p.Z - Origin) / CellSize);
        return x >= 0 && z >= 0 && x < Width && z < Height;
    }

    public bool IsWalkable(Vector3 p) => ToCell(p, out int x, out int z) && _blocked[z * Width + x] == 0;

    public Vector3 NearestWalkable(Vector3 p, int searchRadius = 6)
    {
        if (IsWalkable(p) || !ToCell(p, out int cx, out int cz)) return p;
        for (int r = 1; r <= searchRadius; r++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            int x = cx + dx, z = cz + dz;
            if (x < 0 || z < 0 || x >= Width || z >= Height) continue;
            if (_blocked[z * Width + x] == 0) return CellCenter(x, z) with { Y = p.Y };
        }
        return p;
    }

    /// <summary>8-connected A* with octile heuristic. Writes smoothed waypoints (world XZ) into <paramref name="path"/>.</summary>
    public bool FindPath(Vector3 from, Vector3 to, List<Vector3> path, int maxExpansions = 6000)
    {
        path.Clear();
        from = NearestWalkable(from);
        to = NearestWalkable(to);
        if (!ToCell(from, out int sx, out int sz) || !ToCell(to, out int tx, out int tz)) return false;
        int start = sz * Width + sx, goal = tz * Width + tx;
        if (start == goal) { path.Add(to); return true; }
        _stampId++;
        _open.Clear();
        _g[start] = 0; _parent[start] = -1; _stamp[start] = _stampId;
        _open.Enqueue(start, H(sx, sz, tx, tz));
        int expansions = 0;
        while (_open.Count > 0 && expansions++ < maxExpansions)
        {
            int cur = _open.Dequeue();
            if (cur == goal) break;
            int cx = cur % Width, cz = cur / Width;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dz == 0) continue;
                int nx = cx + dx, nz = cz + dz;
                if (nx < 0 || nz < 0 || nx >= Width || nz >= Height) continue;
                int ni = nz * Width + nx;
                if (_blocked[ni] != 0) continue;
                if (dx != 0 && dz != 0 && (_blocked[cz * Width + nx] != 0 || _blocked[nz * Width + cx] != 0)) continue; // no corner cutting
                float ng = _g[cur] + (dx != 0 && dz != 0 ? 1.4142f : 1f);
                if (_stamp[ni] == _stampId && ng >= _g[ni]) continue;
                _stamp[ni] = _stampId; _g[ni] = ng; _parent[ni] = cur;
                _open.Enqueue(ni, ng + H(nx, nz, tx, tz));
            }
        }
        if (_stamp[goal] != _stampId) return false;
        var raw = new List<int>();
        for (int c = goal; c != -1; c = _parent[c]) raw.Add(c);
        raw.Reverse();
        // String-pulling: keep waypoints only where line of walkability breaks
        int anchor = 0;
        for (int i = 2; i < raw.Count; i++)
        {
            if (!Walkable(raw[anchor], raw[i]))
            {
                path.Add(CellCenter(raw[i - 1] % Width, raw[i - 1] / Width));
                anchor = i - 1;
            }
        }
        path.Add(to);
        return true;
    }

    private static float H(int x0, int z0, int x1, int z1)
    {
        int dx = Math.Abs(x1 - x0), dz = Math.Abs(z1 - z0);
        return dx + dz + (1.4142f - 2f) * Math.Min(dx, dz);
    }

    private bool Walkable(int a, int b)
    {
        int x0 = a % Width, z0 = a / Width, x1 = b % Width, z1 = b / Width;
        int dx = Math.Abs(x1 - x0), dz = Math.Abs(z1 - z0);
        int sx = x0 < x1 ? 1 : -1, sz = z0 < z1 ? 1 : -1, err = dx - dz;
        while (true)
        {
            if (_blocked[z0 * Width + x0] != 0) return false;
            if (x0 == x1 && z0 == z1) return true;
            int e2 = 2 * err;
            if (e2 > -dz) { err -= dz; x0 += sx; }
            if (e2 < dx) { err += dx; z0 += sz; }
        }
    }

    /// <summary>Rebuilds the crowd flow field toward <paramref name="target"/> when it moves to another cell (or every 0.5 s).</summary>
    public void UpdateFlowField(Vector3 target, float dt)
    {
        _flowAge += dt;
        if (!ToCell(NearestWalkable(target), out int x, out int z)) return;
        int idx = z * Width + x;
        if (idx == _flowTarget && _flowAge < 0.5f) return;
        _flowTarget = idx;
        _flowAge = 0;
        NativeKernels.FlowField(_blocked, Width, Height, x, z, _flow);
    }

    /// <summary>Direction of steepest descent in the flow field at <paramref name="p"/> (zero if unreachable).</summary>
    public Vector3 FlowDirection(Vector3 p)
    {
        if (_flowTarget < 0 || !ToCell(p, out int x, out int z)) return Vector3.Zero;
        int best = _flow[z * Width + x];
        int bx = x, bz = z;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int nx = x + dx, nz = z + dz;
            if (nx < 0 || nz < 0 || nx >= Width || nz >= Height) continue;
            int v = _flow[nz * Width + nx];
            if (v < best) { best = v; bx = nx; bz = nz; }
        }
        if (bx == x && bz == z) return Vector3.Zero;
        Vector3 d = CellCenter(bx, bz) - CellCenter(x, z);
        return Vector3.Normalize(d);
    }

    public int BlockedCount() { int n = 0; foreach (byte b in _blocked) n += b; return n; }
}
