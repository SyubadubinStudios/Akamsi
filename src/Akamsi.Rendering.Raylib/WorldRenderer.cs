using System.Numerics;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Engine.World;
using Raylib_cs;
using Transform = Akamsi.Engine.Transform;

namespace Akamsi.Rendering;

/// <summary>Per-frame options from the game/editor.</summary>
public struct RenderOptions
{
    public bool ShowEditorMarkers;
    public Entity Selected;
    public Entity Hovered;
    public bool FlashlightOn;
    public Vector3 FlashlightPos;
    public Vector3 FlashlightDir;
    public bool PostProcess;
    public bool ShowGrid;
    public float Wind;
}

/// <summary>Render statistics for the debug overlay and Studio profiler.</summary>
public struct RenderStats
{
    public int DrawCalls, Instances, Characters, Culled, Lights, TerrainChunks;
}

/// <summary>
/// Draws a game world: sky, terrain chunks, instanced prefabs, procedural characters, lights, water,
/// clouds, rain, blob shadows, and the final post-process pass.
/// </summary>
public sealed unsafe class WorldRenderer : IDisposable
{
    private readonly RenderAssets _a;
    private readonly CharacterRig _rig;
    private readonly List<(Mesh Mesh, Vector3 Center, float Radius)> _terrainChunks = [];
    private int _terrainVersion = -1;
    private Terrain? _terrain;
    private readonly Dictionary<int, List<Matrix4x4>> _batches = new();
    private Matrix4x4[] _instanceBuffer = new Matrix4x4[256];
    private readonly List<(Vector3 Pos, float Dist, PointLight Light)> _lights = [];
    private readonly Mesh _water;
    private RenderTexture2D _target;
    private int _targetW, _targetH;
    private float _time;
    public RenderStats Stats;
    public Camera3D Camera;

    public RenderAssets Assets => _a;

    public WorldRenderer(RenderAssets assets)
    {
        _a = assets;
        _rig = new CharacterRig(assets);
        var mb = new MeshBuilder();
        mb.SetPart(Matrix4x4.Identity, new Vector3(0.25f, 0.52f, 0.58f), 0, 0.06f);
        mb.Disc(48);
        _water = mb.Upload();
    }

    public static Camera3D ToCamera(CameraRig rig) => new(rig.Position, rig.Target, Vector3.UnitY, rig.FovY, CameraProjection.Perspective);

    // ---------------- terrain ----------------
    private void EnsureTerrain(Terrain terrain)
    {
        if (ReferenceEquals(terrain, _terrain) && terrain.Version == _terrainVersion) return;
        foreach (var c in _terrainChunks) Raylib.UnloadMesh(c.Mesh);
        _terrainChunks.Clear();
        _terrain = terrain;
        _terrainVersion = terrain.Version;
        const int chunk = 32;
        int cells = terrain.Size - 1;
        float half = terrain.HalfExtent;
        var mb = new MeshBuilder();
        for (int cz = 0; cz < cells; cz += chunk)
        for (int cx = 0; cx < cells; cx += chunk)
        {
            mb.Clear();
            int nx = Math.Min(chunk, cells - cx), nz = Math.Min(chunk, cells - cz);
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
            {
                int gx = cx + x, gz = cz + z;
                float wx = gx * terrain.CellSize - half, wz = gz * terrain.CellSize - half;
                float y = terrain.Heights[gz * terrain.Size + gx];
                minY = MathF.Min(minY, y); maxY = MathF.Max(maxY, y);
                Vector3 col = terrain.Colors[gz * terrain.Size + gx];
                // subtle per-vertex variation so grass doesn't look flat
                float jitter = (Akamsi.Native.ManagedKernels.ValueNoise(wx * 0.9f, wz * 0.9f, 5) - 0.5f) * 0.08f;
                mb.Positions.Add(new Vector3(wx, y, wz));
                mb.Normals.Add(terrain.NormalAt(wx, wz));
                mb.Colors.Add(new Color((byte)Math.Clamp((col.X + jitter) * 255, 0, 255), (byte)Math.Clamp((col.Y + jitter) * 255, 0, 255), (byte)Math.Clamp((col.Z + jitter * 0.5f) * 255, 0, 255), (byte)255));
                mb.Material.Add(new Vector2(0, 0.9f));
            }
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int a = z * (nx + 1) + x, b = a + nx + 1;
                mb.Indices.Add(a); mb.Indices.Add(b); mb.Indices.Add(a + 1);
                mb.Indices.Add(a + 1); mb.Indices.Add(b); mb.Indices.Add(b + 1);
            }
            float sizeX = nx * terrain.CellSize, sizeZ = nz * terrain.CellSize;
            var center = new Vector3(cx * terrain.CellSize - half + sizeX * 0.5f, (minY + maxY) * 0.5f, cz * terrain.CellSize - half + sizeZ * 0.5f);
            float radius = MathF.Sqrt(sizeX * sizeX + sizeZ * sizeZ) * 0.5f + (maxY - minY);
            _terrainChunks.Add((mb.Upload(), center, radius));
        }
        _geo.Build(terrain);
    }

    private readonly GeoMeshes _geo = new();

    /// <summary>Number of real-world buildings currently meshed (0 for procedural scenes).</summary>
    public int GeoBuildings => _geo.Buildings;

    // ---------------- culling ----------------
    private Vector3 _camPos, _camFwd;
    private float _cullCos, _farDist;

    private bool Visible(Vector3 center, float radius)
    {
        Vector3 d = center - _camPos;
        float dist = d.Length();
        if (dist - radius > _farDist) return false;
        if (dist < radius + 2) return true;
        float cos = Vector3.Dot(d / dist, _camFwd);
        float angular = MathF.Asin(MathF.Min(1, radius / dist));
        return cos > MathF.Cos(MathF.Acos(_cullCos) + angular);
    }

    // ---------------- main entry ----------------
    /// <summary>Renders into an internal target sized to (w,h), then draws it to <paramref name="dest"/> with post-processing.
    /// Must not be called inside another texture mode; use <see cref="RenderOffscreen"/> + <see cref="Composite"/> for that.</summary>
    public void Render(World world, Terrain terrain, EnvironmentState env, CameraRig rig, Rectangle dest, in RenderOptions opt, float dt)
    {
        RenderOffscreen(world, terrain, env, rig, (int)dest.Width, (int)dest.Height, opt, dt);
        Composite(dest, env, opt.PostProcess);
    }

    /// <summary>Scene pass into the internal render target. Call outside BeginDrawing/BeginTextureMode.</summary>
    public void RenderOffscreen(World world, Terrain terrain, EnvironmentState env, CameraRig rig, int w, int h, in RenderOptions opt, float dt)
    {
        w = Math.Max(16, w); h = Math.Max(16, h);
        if (_target.Id == 0 || w != _targetW || h != _targetH)
        {
            if (_target.Id != 0) Raylib.UnloadRenderTexture(_target);
            _target = Raylib.LoadRenderTexture(w, h);
            Raylib.SetTextureFilter(_target.Texture, TextureFilter.Bilinear);
            _targetW = w; _targetH = h;
        }
        Raylib.BeginTextureMode(_target);
        RenderScene(world, terrain, env, rig, w, h, opt, dt);
        Raylib.EndTextureMode();
    }

    /// <summary>Draws the last rendered scene into <paramref name="dest"/> (grade, vignette, FXAA-lite).</summary>
    public void Composite(Rectangle dest, EnvironmentState env, bool postProcess)
    {
        if (_target.Id == 0) return;
        int w = _targetW, h = _targetH;
        var src = new Rectangle(0, 0, w, -h);
        if (postProcess && _a.Quality != QualityLevel.Low)
        {
            Raylib.BeginShaderMode(_a.PostFx);
            Raylib.SetShaderValue(_a.PostFx, _a.PostResLoc, new Vector2(w, h), ShaderUniformDataType.Vec2);
            Raylib.SetShaderValue(_a.PostFx, _a.PostVignetteLoc, env.IsNight ? 0.9f : 0.55f, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(_a.PostFx, _a.PostWarmthLoc, env.IsNight ? 0.0f : 0.6f, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(_a.PostFx, _a.PostSatLoc, env.IsNight ? 0.85f : 1.1f, ShaderUniformDataType.Float);
            Raylib.DrawTexturePro(_target.Texture, src, dest, Vector2.Zero, 0, Color.White);
            Raylib.EndShaderMode();
        }
        else Raylib.DrawTexturePro(_target.Texture, src, dest, Vector2.Zero, 0, Color.White);
    }

    private static Color C(Vector3 v, float a = 1) => new((byte)Math.Clamp(v.X * 255, 0, 255), (byte)Math.Clamp(v.Y * 255, 0, 255), (byte)Math.Clamp(v.Z * 255, 0, 255), (byte)Math.Clamp(a * 255, 0, 255));

    private void RenderScene(World world, Terrain terrain, EnvironmentState env, CameraRig rig, int w, int h, in RenderOptions options, float dt)
    {
        var opt = options;
        _time += dt;
        Stats = default;
        EnsureTerrain(terrain);
        Camera = ToCamera(rig);
        _camPos = Camera.Position;
        _camFwd = Vector3.Normalize(Camera.Target - Camera.Position);
        float aspect = w / (float)h;
        float halfV = rig.FovY * 0.5f * MathX.Deg2Rad;
        float halfDiag = MathF.Atan(MathF.Tan(halfV) * MathF.Sqrt(1 + aspect * aspect));
        _cullCos = MathF.Cos(halfDiag);
        _farDist = _a.Quality == QualityLevel.Low ? 110 : 190;
        bool geoScene = terrain.Geo is not null;
        if (geoScene) _farDist = MathF.Min(_a.Quality == QualityLevel.Low ? 260 : 620, MathF.Max(_farDist, terrain.HalfExtent * 1.5f));

        // ---- procedural 3D atmospheric sky, sun, volumetric-style clouds, moon & starfield ----
        Raylib.ClearBackground(C(env.SkyHorizon));
        DrawSky(env, geoScene, w, h);

        Raylib.BeginMode3D(Camera);
        Rlgl.SetClipPlanes(0.1, geoScene ? 1400 : 600);
        SetupShaders(env, opt, world);

        // ---- terrain ----
        var mat = _a.LitMaterial;
        mat.Maps[(int)MaterialMapIndex.Albedo].Color = Color.White;
        foreach (var (mesh, center, radius) in _terrainChunks)
        {
            if (!Visible(center, radius)) { Stats.Culled++; continue; }
            Raylib.DrawMesh(mesh, mat, Matrix4x4.Identity);
            Stats.TerrainChunks++; Stats.DrawCalls++;
        }
        foreach (var (mesh, center, radius) in _geo.Chunks)
        {
            if (!Visible(center, radius)) { Stats.Culled++; continue; }
            Raylib.DrawMesh(mesh, mat, Matrix4x4.Identity);
            Stats.DrawCalls++;
        }

        // ---- prefab instances ----
        foreach (var list in _batches.Values) list.Clear();
        var selected = opt.Selected;
        world.Query<Transform, Renderable>((Entity e, ref Transform t, ref Renderable r) =>
        {
            if (r.Hidden || r.PrefabIndex < 0) return;
            var def = PrefabCatalog.Get(r.PrefabIndex);
            if (def.EditorOnly && !opt.ShowEditorMarkers) return;
            float scale = MathF.Max(t.Scale.X, MathF.Max(t.Scale.Y, t.Scale.Z));
            if (!Visible(t.Position, _a.PrefabRadius[r.PrefabIndex] * scale)) { Stats.Culled++; return; }
            var m = t.Matrix;
            if (r.Bob > 0) m *= Matrix4x4.CreateTranslation(0, MathF.Sin(_time * 2.5f + e.Id) * r.Bob + r.Bob, 0);
            bool tinted = r.Tint != Vector3.One && r.Tint != Vector3.Zero;
            if (tinted || e == selected || e == opt.Hovered)
            {
                Vector3 tint = tinted ? r.Tint : Vector3.One;
                if (e == selected) tint *= 1.35f; else if (e == opt.Hovered) tint *= 1.15f;
                var lm = _a.LitMaterial;
                lm.Maps[(int)MaterialMapIndex.Albedo].Color = C(tint);
                Raylib.DrawMesh(_a.PrefabMeshes[r.PrefabIndex], lm, Matrix4x4.Transpose(m));
                Stats.DrawCalls++;
                return;
            }
            if (!_batches.TryGetValue(r.PrefabIndex, out var batch)) _batches[r.PrefabIndex] = batch = [];
            batch.Add(Matrix4x4.Transpose(m));
        });
        var inst = _a.InstancedMaterial;
        inst.Maps[(int)MaterialMapIndex.Albedo].Color = Color.White;
        float baseWind = opt.Wind <= 0 ? 1f : opt.Wind;
        foreach (var (prefab, list) in _batches)
        {
            if (list.Count == 0) continue;
            if (_instanceBuffer.Length < list.Count) _instanceBuffer = new Matrix4x4[list.Count * 2];
            list.CopyTo(_instanceBuffer);
            // Only foliage/trees sway in the breeze; buildings, rocks, vehicles & props stay solid!
            if (_a.InstLocs.Wind >= 0)
            {
                var pdef = PrefabCatalog.Get(prefab);
                bool sways = pdef.Category == PrefabCategory.Nature
                    && !pdef.Id.StartsWith("batu", StringComparison.Ordinal)
                    && pdef.Id is not ("kolam" or "api_liar" or "kayu_tumbang" or "sawah" or "pulau_awan");
                Raylib.SetShaderValue(_a.LitInstanced, _a.InstLocs.Wind, sways ? baseWind : 0f, ShaderUniformDataType.Float);
            }
            fixed (Matrix4x4* p = _instanceBuffer) Raylib.DrawMeshInstanced(_a.PrefabMeshes[prefab], inst, p, list.Count);
            Stats.Instances += list.Count; Stats.DrawCalls++;
        }

        // ---- characters ----
        world.Query<Transform, CharacterBody, Appearance>((Entity e, ref Transform t, ref CharacterBody b, ref Appearance a) =>
        {
            if (world.TryGet<Renderable>(e, out var rr) && rr.Hidden) return;
            if (!Visible(t.Position + new Vector3(0, 1, 0), 1.5f)) { Stats.Culled++; return; }
            float hl = e == selected ? 0.8f : e == opt.Hovered ? 0.4f : 0f;
            _rig.Draw(a, b, t, _time, e.Id, hl);
            Stats.Characters++;
        });
        var lmat = _a.LitMaterial;
        lmat.Maps[(int)MaterialMapIndex.Albedo].Color = Color.White;

        // ---- living water or celestial cloud sea ----
        bool isCloudSea = terrain.Theme == "langit";
        float waterSize = terrain.HalfExtent * (isCloudSea ? 4.8f : 2.8f);
        var wl = _a.WaterLocs;
        Raylib.SetShaderValue(_a.Water, wl.ViewPos, Camera.Position, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Water, wl.SunDir, env.SunDirection, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Water, wl.SunColor, env.SunColor, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Water, wl.SkyTop, env.SkyTop, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Water, wl.SkyHorizon, env.SkyHorizon, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Water, wl.FogColor, env.FogColor, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Water, wl.FogDensity, env.FogDensity, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_a.Water, wl.Time, _time, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_a.Water, wl.Daylight, env.Daylight, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_a.Water, wl.CloudSea, isCloudSea ? 1f : 0f, ShaderUniformDataType.Float);
        float waterY = terrain.WaterLevel + (isCloudSea ? 0f : MathF.Sin(_time * 0.6f) * 0.03f);
        Raylib.DrawMesh(_water, _a.WaterMaterial, Matrix4x4.Transpose(Matrix4x4.CreateScale(waterSize, 1, waterSize) * Matrix4x4.CreateTranslation(0, waterY, 0)));
        Stats.DrawCalls++;

        // ---- blob shadows (cheap, stylized contact shadows) ----
        Rlgl.DisableDepthMask();
        world.Query<Transform, CharacterBody>((Entity e, ref Transform t, ref CharacterBody b) =>
        {
            float ground = terrain.HeightAt(t.Position.X, t.Position.Z);
            float height = MathF.Max(0, t.Position.Y - ground);
            float r = b.Radius * 1.25f / (1 + height * 0.4f);
            Raylib.DrawCylinder(new Vector3(t.Position.X, ground + 0.03f, t.Position.Z), r, r, 0.01f, 14, new Color(0, 0, 0, (int)(90 * env.Daylight + 30)));
        });

        // ---- living ambient world life (fireflies, sunlit pollen/butterflies, wind wisps & soaring birds!) ----
        if (!geoScene && _a.Quality != QualityLevel.Low) DrawAmbientLife(terrain, env);
        Rlgl.EnableDepthMask();

        // ---- rain ----
        if (env.Rain > 0.05f)
        {
            var rng = new FastRandom((ulong)(_time * 30));
            int n = (int)(400 * env.Rain);
            for (int i = 0; i < n; i++)
            {
                var off = new Vector3(rng.Range(-18f, 18f), rng.Range(0f, 14f), rng.Range(-18f, 18f));
                var p = _camPos + off;
                Raylib.DrawLine3D(p, p + new Vector3(0.1f, -0.9f, 0), new Color(200, 210, 230, 120));
            }
        }

        if (opt.ShowGrid) DrawGrid(terrain);
        if (opt.ShowEditorMarkers && world.IsAlive(selected) && world.Has<Transform>(selected))
        {
            var t = world.Get<Transform>(selected);
            Raylib.DrawCircle3D(t.Position + new Vector3(0, 0.05f, 0), 1.6f, Vector3.UnitX, 90, new Color(245, 197, 66, 255));
        }
        Raylib.EndMode3D();
    }

    private void DrawAmbientLife(Terrain terrain, EnvironmentState env)
    {
        Vector3 anchor = Camera.Target;
        bool isLangit = terrain.Theme == "langit";
        bool isNusantara = terrain.Theme == "nusantara";
        bool isRimba = terrain.Theme == "rimba";
        bool warmFireflies = env.IsNight || isNusantara || env.Daylight < 0.45f;

        // 1. Floating atmospheric motes (golden-emerald fireflies at dusk/night/sacred forest, sunlit pollen or crystal wind wisps by day!)
        int count = isLangit ? 26 : 22;
        for (int i = 0; i < count; i++)
        {
            float fi = i * 2.39996f;
            float ring = 4f + (i % 7) * 3.8f;
            float speed = isLangit ? 0.36f : 0.16f;
            float ang = fi + _time * speed * (i % 2 == 0 ? 1f : -0.7f);
            float wx = anchor.X + MathF.Cos(ang) * ring + (isLangit ? ((_time * 3.2f + i * 7f) % 34f - 17f) : 0f);
            float wz = anchor.Z + MathF.Sin(ang) * ring;
            float ground = terrain.HeightAt(wx, wz);
            float wy = MathF.Max(ground, terrain.WaterLevel) + 0.7f + (i % 5) * 0.65f + MathF.Sin(_time * (1.8f + (i % 3) * 0.6f) + fi) * 0.35f;
            float pulse = 0.55f + 0.45f * MathF.Sin(_time * (3.0f + (i % 4)) + fi * 2f);
            Color c;
            float rad;
            if (isLangit)
            {
                c = i % 2 == 0 ? new Color(180, 248, 255, (int)(165 * pulse)) : new Color(255, 240, 175, (int)(155 * pulse));
                rad = 0.085f;
                // Subtle horizontal wind streak on celestial motes
                Raylib.DrawLine3D(new Vector3(wx, wy, wz), new Vector3(wx - 0.65f, wy, wz - 0.18f), new Color(c.R, c.G, c.B, (int)(c.A * 0.55f)));
            }
            else if (warmFireflies)
            {
                c = (isNusantara && i % 3 == 0)
                    ? new Color(120, 255, 190, (int)(225 * pulse))
                    : new Color(255, 224, 110, (int)(230 * pulse));
                rad = 0.075f + 0.025f * pulse;
            }
            else
            {
                // Sunlit tropical pollen & tiny golden/white fluttering butterflies in Rimba & Kampung!
                c = (isRimba && i % 4 == 0)
                    ? new Color(255, 214, 92, 200)
                    : new Color(255, 250, 220, (int)(135 * pulse));
                rad = (isRimba && i % 4 == 0) ? 0.075f : 0.048f;
            }
            Raylib.DrawSphere(new Vector3(wx, wy, wz), rad, c);
        }

        // 2. Graceful soaring tropical / celestial birds wheeling high in the daytime sky!
        if (!env.IsNight && env.Rain < 0.4f)
        {
            int birds = isLangit ? 8 : 6;
            Color birdCol = isLangit ? new Color(245, 250, 255, 215) : new Color(42, 46, 54, 185);
            for (int i = 0; i < birds; i++)
            {
                float orbit = 24f + i * 6.5f;
                float a = _time * (0.14f + (i % 3) * 0.03f) + i * 1.15f;
                float bx = anchor.X + MathF.Cos(a) * orbit;
                float bz = anchor.Z + MathF.Sin(a) * orbit;
                float by = 14f + (i % 4) * 3.5f + MathF.Sin(_time * 1.4f + i) * 0.9f;
                Vector3 pos = new(bx, by, bz);
                Vector3 fwd = new(-MathF.Sin(a), 0, MathF.Cos(a));
                Vector3 side = new(MathF.Cos(a), 0, MathF.Sin(a));
                float flap = MathF.Sin(_time * 6.5f + i * 1.9f) * 0.28f;
                Vector3 wingL = pos - fwd * 0.25f - side * 0.55f + new Vector3(0, flap, 0);
                Vector3 wingR = pos - fwd * 0.25f + side * 0.55f + new Vector3(0, flap, 0);
                Raylib.DrawLine3D(pos, wingL, birdCol);
                Raylib.DrawLine3D(pos, wingR, birdCol);
            }
        }
    }

    private void DrawGrid(Terrain terrain)
    {
        var col = new Color(239, 232, 214, 40);
        for (int i = -40; i <= 40; i += 2)
        {
            Raylib.DrawLine3D(new Vector3(i, terrain.HeightAt(i, 0) + 0.05f, -40), new Vector3(i, terrain.HeightAt(i, 0) + 0.05f, 40), col);
            Raylib.DrawLine3D(new Vector3(-40, terrain.HeightAt(0, i) + 0.05f, i), new Vector3(40, terrain.HeightAt(0, i) + 0.05f, i), col);
        }
    }

    private void DrawSky(EnvironmentState env, bool desertSky, int w, int h)
    {
        var fwd = _camFwd;
        var right = Vector3.Cross(fwd, Vector3.UnitY);
        if (right.LengthSquared() < 1e-5f) right = Vector3.UnitX;
        else right = Vector3.Normalize(right);
        var up = Vector3.Normalize(Vector3.Cross(right, fwd));

        var sl = _a.SkyLocs;
        Raylib.SetShaderValue(_a.Sky, sl.CamFwd, fwd, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Sky, sl.CamRight, right, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Sky, sl.CamUp, up, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Sky, sl.Aspect, w / (float)h, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_a.Sky, sl.TanHalfFov, MathF.Tan(Camera.FovY * 0.5f * MathX.Deg2Rad), ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_a.Sky, sl.Time, _time, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_a.Sky, sl.SunVec, env.SunVector, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Sky, sl.MoonVec, env.MoonVector, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Sky, sl.SkyTop, env.SkyTop, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Sky, sl.SkyHorizon, env.SkyHorizon, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Sky, sl.SunColor, env.SunColor, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(_a.Sky, sl.Daylight, env.Daylight, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_a.Sky, sl.Rain, env.Rain, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_a.Sky, sl.Desert, desertSky ? 1f : 0f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(_a.Sky, sl.Quality, (float)(int)_a.Quality, ShaderUniformDataType.Float);

        Rlgl.DisableDepthTest();
        Rlgl.DisableDepthMask();
        Raylib.BeginShaderMode(_a.Sky);
        Raylib.DrawTexturePro(_a.WhiteTex, new Rectangle(0, 0, 1, 1), new Rectangle(0, 0, w, h), Vector2.Zero, 0f, Color.White);
        Raylib.EndShaderMode();
        Rlgl.EnableDepthMask();
        Rlgl.EnableDepthTest();
    }

    private void SetupShaders(EnvironmentState env, in RenderOptions opt, World world)
    {
        // Collect the 8 most relevant point lights (closest to camera target)
        _lights.Clear();
        Vector3 focus = Camera.Target;
        world.Query<Transform, PointLight>((Entity e, ref Transform t, ref PointLight l) =>
        {
            Vector3 p = t.Position + Vector3.Transform(l.Offset, t.Rotation);
            _lights.Add((p, Vector3.DistanceSquared(p, focus), l));
        });
        _lights.Sort((a, b) => a.Dist.CompareTo(b.Dist));
        Stats.Lights = Math.Min(8, _lights.Count);
        float nightBoost = 0.25f + (1 - env.Daylight) * 0.75f;
        foreach (var (shader, locs) in new[] { (_a.Lit, _a.Locs), (_a.LitInstanced, _a.InstLocs), (_a.CharTextured, _a.CharTexturedLocs) })
        {
            Raylib.SetShaderValue(shader, locs.ViewPos, Camera.Position, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, locs.SunDir, env.SunDirection, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, locs.SunColor, env.SunColor, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, locs.SkyAmbient, env.Ambient, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, locs.GroundAmbient, env.GroundAmbient, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, locs.FogColor, env.FogColor, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, locs.FogDensity, env.FogDensity, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, locs.Time, _time, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, locs.EmissiveBoost, (1 - env.Daylight) * 1.5f, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, locs.SpotOn, opt.FlashlightOn ? 1f : 0f, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(shader, locs.SpotPos, opt.FlashlightPos, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, locs.SpotDir, opt.FlashlightDir, ShaderUniformDataType.Vec3);
            Raylib.SetShaderValue(shader, locs.Alpha, 1f, ShaderUniformDataType.Float);
            if (locs.Wind >= 0) Raylib.SetShaderValue(shader, locs.Wind, opt.Wind <= 0 ? 1f : opt.Wind, ShaderUniformDataType.Float);
            for (int i = 0; i < 8; i++)
            {
                Vector4 pos = Vector4.Zero, col = Vector4.Zero;
                if (i < _lights.Count)
                {
                    var (p, _, l) = _lights[i];
                    float flicker = l.Flicker > 0 ? 1 - l.Flicker * (0.5f + 0.5f * MathF.Sin(_time * 13 + i * 3.1f) * MathF.Sin(_time * 7.3f + i)) : 1;
                    pos = new Vector4(p, l.Radius);
                    col = new Vector4(l.Color, l.Intensity * flicker * nightBoost);
                }
                Raylib.SetShaderValue(shader, locs.PointPos[i], pos, ShaderUniformDataType.Vec4);
                Raylib.SetShaderValue(shader, locs.PointCol[i], col, ShaderUniformDataType.Vec4);
            }
        }
    }

    /// <summary>World → screen within a rendered viewport rectangle.</summary>
    public Vector2 WorldToScreen(Vector3 world, Rectangle viewport)
    {
        var p = Raylib.GetWorldToScreenEx(world, Camera, (int)viewport.Width, (int)viewport.Height);
        return new Vector2(viewport.X + p.X, viewport.Y + p.Y);
    }

    public bool IsInFront(Vector3 world) => Vector3.Dot(world - Camera.Position, Camera.Target - Camera.Position) > 0;

    /// <summary>Picking ray from a point inside the viewport rectangle.</summary>
    public Ray ScreenRay(Vector2 screen, Rectangle viewport) =>
        Raylib.GetScreenToWorldRayEx(screen - new Vector2(viewport.X, viewport.Y), Camera, (int)viewport.Width, (int)viewport.Height);

    public void Dispose()
    {
        foreach (var c in _terrainChunks) Raylib.UnloadMesh(c.Mesh);
        _geo.Dispose();
        Raylib.UnloadMesh(_water);
        if (_target.Id != 0) Raylib.UnloadRenderTexture(_target);
    }
}
