using System.Numerics;
using Akamsi.Core;
using Akamsi.Engine.Scene;
using Akamsi.Engine.World;

namespace Akamsi.Games;

/// <summary>Small helpers for authoring built-in scenes in code (the same documents Studio edits).</summary>
internal static class SceneKit
{
    public static SceneObject Put(this SceneDocument d, string prefab, float x, float z, float yaw = 0, float scale = 1, string? name = null, float y = 0)
    {
        var o = d.Add(prefab, new Vector3(x, y, z), yaw, scale, name);
        return o;
    }

    public static SceneObject Prop(this SceneObject o, string key, string value) { o.Properties[key] = value; return o; }
    public static SceneObject Talk(this SceneObject o, string lines) { o.Dialogue = lines; return o; }

    public static void Road(this SceneDocument d, float x0, float z0, float x1, float z1, float width = 4, string kind = "road") =>
        d.Terrain.Paths.Add(new TerrainPaint { From = new Vector3(x0, 0, z0), To = new Vector3(x1, 0, z1), Width = width, Kind = kind });

    /// <summary>Approximate ground footprint radius for clearance checks (covers both colliders and decorative visuals).</summary>
    public static float FootprintRadius(string prefab, float scale = 1f)
    {
        var def = PrefabCatalog.Get(prefab);
        float r = def is not null && def.Collider != Vector3.Zero
            ? MathF.Max(def.Collider.X, def.Collider.Z)
            : prefab switch
            {
                "sawah" => 4.2f,
                "kolam" => 4.1f,
                "candi_tua" => 6.0f,
                "gerbang_balap" => 6.4f,
                "gerbang_angin" => 6.0f,
                "lahan_bangun" => 2.5f,
                "dermaga_kayu" => 4.2f,
                "pulau_awan" => 4.2f,
                "spanduk" => 1.8f,
                "pakis_hutan" or "semak" => 1.0f,
                "rumput_liar" => 0.7f,
                _ => 0.9f,
            };
        return r * MathF.Max(0.5f, scale);
    }

    public static float DistanceToSegmentXZ(float px, float pz, Vector3 a, Vector3 b)
    {
        float abx = b.X - a.X, abz = b.Z - a.Z;
        float lenSq = MathF.Max(abx * abx + abz * abz, 1e-5f);
        float t = Math.Clamp(((px - a.X) * abx + (pz - a.Z) * abz) / lenSq, 0f, 1f);
        float dx = px - (a.X + abx * t), dz = pz - (a.Z + abz * t);
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>Returns true when placing <paramref name="prefab"/> at (x,z) stays clear of all roads, rivers, plazas and existing objects.</summary>
    public static bool IsClear(this SceneDocument d, string prefab, float x, float z, float scale = 1f, float roadMargin = 1.6f, bool allowOnRoad = false, bool allowOnPlaza = false)
    {
        float selfR = FootprintRadius(prefab, scale);

        // 1. Check all painted paths (roads, racing tracks, dirt trails, sky causeways, rivers)
        foreach (var p in d.Terrain.Paths)
        {
            bool isWater = p.Kind == "water";
            if (allowOnRoad && !isWater) continue;
            float extra = p.Kind == "race_road" ? MathF.Max(roadMargin, 2.8f) : isWater ? MathF.Max(roadMargin, 2.5f) : roadMargin;
            float minDist = p.Width * 0.5f + selfR + extra;
            if (DistanceToSegmentXZ(x, z, p.From, p.To) < minDist) return false;
        }

        // 2. Check painted polygon areas (water, paved plazas, temple courtyards)
        foreach (var a in d.Terrain.Areas)
        {
            if (a.Ring.Length < 6) continue;
            bool isWater = a.Kind == "water";
            bool isPlaza = a.Kind is "konblok" or "marble" or "stone_plaza" or "plaza";
            if (!isWater && (!isPlaza || allowOnPlaza)) continue;
            float pad = isWater ? selfR + 2.0f : selfR + 1.0f;
            if (Terrain.PointInRing(a.Ring, x, z)
                || Terrain.PointInRing(a.Ring, x + pad, z)
                || Terrain.PointInRing(a.Ring, x - pad, z)
                || Terrain.PointInRing(a.Ring, x, z + pad)
                || Terrain.PointInRing(a.Ring, x, z - pad))
                return false;
        }

        // 3. Keep nature out of Nusantara southern ocean coastline
        if (d.Terrain.Theme == "nusantara" && z < -44f) return false;

        // 4. Avoid overlapping existing buildings, stalls, lanterns, spawns & already-placed props
        foreach (var o in d.Objects)
        {
            if (o.Properties.ContainsKey("noSnap")) continue;
            float otherR = FootprintRadius(o.Prefab, o.Scale);
            float dx = x - o.Position.X, dz = z - o.Position.Z;
            float minSep = selfR + otherR + 0.85f;
            if (dx * dx + dz * dz < minSep * minSep) return false;
        }
        return true;
    }

    /// <summary>Places an object only if the point is clear of roads, rivers, plazas and existing objects.</summary>
    public static SceneObject? TryPutClear(this SceneDocument d, string prefab, float x, float z, float yaw = 0, float scale = 1, string? name = null)
        => d.IsClear(prefab, x, z, scale) ? d.Put(prefab, x, z, yaw, scale, name) : null;

    /// <summary>Scatters a prefab in a ring/area strictly avoiding ALL roads, rivers, plazas, coastlines and existing objects.</summary>
    public static void Scatter(this SceneDocument d, string prefab, int count, float minR, float maxR, ulong seed, float minScale = 0.85f, float maxScale = 1.2f, float roadClear = 5)
    {
        var rng = new FastRandom(seed);
        bool isLitter = prefab == "sampah";
        int placed = 0, guard = 0;
        while (placed < count && guard++ < count * 80)
        {
            float a = rng.Range(0f, MathF.Tau), r = rng.Range(minR, maxR);
            float x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            float sc = rng.Range(minScale, maxScale);
            if (!isLitter && roadClear > 0 && d.Terrain.Paths.Count == 0 && (MathF.Abs(x) < roadClear || MathF.Abs(z) < roadClear)) continue;
            if (!d.IsClear(prefab, x, z, sc, roadMargin: isLitter ? 0.5f : 1.6f, allowOnRoad: isLitter, allowOnPlaza: isLitter)) continue;
            d.Put(prefab, x, z, rng.Range(0f, MathF.Tau), sc);
            placed++;
        }
    }
}
