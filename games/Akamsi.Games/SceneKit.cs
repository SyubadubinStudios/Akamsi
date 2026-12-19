using System.Numerics;
using Akamsi.Core;
using Akamsi.Engine.Scene;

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

    /// <summary>Scatters a prefab in a ring/area avoiding a keep-out radius around roads at x=0 / z=0.</summary>
    public static void Scatter(this SceneDocument d, string prefab, int count, float minR, float maxR, ulong seed, float minScale = 0.85f, float maxScale = 1.2f, float roadClear = 5)
    {
        var rng = new FastRandom(seed);
        int placed = 0, guard = 0;
        while (placed < count && guard++ < count * 20)
        {
            float a = rng.Range(0f, MathF.Tau), r = rng.Range(minR, maxR);
            float x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            if (MathF.Abs(x) < roadClear || MathF.Abs(z) < roadClear) continue;
            d.Put(prefab, x, z, rng.Range(0f, MathF.Tau), rng.Range(minScale, maxScale));
            placed++;
        }
    }
}
