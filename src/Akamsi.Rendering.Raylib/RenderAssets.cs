using System.Numerics;
using System.Runtime.InteropServices;
using Akamsi.Core;
using Akamsi.Engine.Scene;
using Raylib_cs;

namespace Akamsi.Rendering;

public enum QualityLevel { Low, Medium, High }

/// <summary>Full-textured, skeletally rigged &amp; animated Rodin 3D GLB character asset.</summary>
public sealed unsafe class RodinCharacterAsset
{
    public Model Model;
    public ModelAnimation* Anims;
    public int AnimCount;
    public int IdleAnim = -1, WalkAnim = -1, RunAnim = -1, CheerAnim = -1, PrayAnim = -1;
    public int LastAnim = -1, LastFrame = -1;
}

/// <summary>Owns GPU resources: shaders, Blender-crafted prefab meshes, sculpted character rig meshes, Rodin 3D animated GLB characters, and unit primitives.</summary>
public sealed unsafe class RenderAssets : IDisposable
{
    public Shader Lit;           // per-object
    public Shader LitInstanced;  // instanced
    public Shader CharTextured;  // full-textured & animated Rodin 3D GLB characters
    public Shader Sky;           // procedural Rayleigh/Mie sky, sun, volumetric-style clouds, moon & stars
    public Shader Water;         // living rippling water & celestial cloud sea
    public Shader PostFx;
    public Texture2D WhiteTex;   // 1x1 white quad texture for full-screen shader passes
    public Material LitMaterial;
    public Material InstancedMaterial;
    public Material WaterMaterial;
    public Mesh[] PrefabMeshes = [];
    public float[] PrefabRadius = [];
    public readonly Dictionary<string, Mesh> CharMeshes = new(StringComparer.Ordinal);
    public readonly Dictionary<string, RodinCharacterAsset> RodinChars = new(StringComparer.Ordinal);
    public Mesh UnitSphere, UnitCapsule, UnitCapsuleLong, UnitRoundBox, UnitCylinder, UnitCone, UnitDisc;
    public readonly ShaderLocs Locs;
    public readonly ShaderLocs InstLocs;
    public readonly ShaderLocs CharTexturedLocs;
    public readonly SkyShaderLocs SkyLocs;
    public readonly WaterShaderLocs WaterLocs;
    public int PostResLoc, PostVignetteLoc, PostWarmthLoc, PostSatLoc;
    public QualityLevel Quality { get; }

    public sealed class WaterShaderLocs
    {
        public int ViewPos, SunDir, SunColor, SkyTop, SkyHorizon, FogColor, FogDensity, Time, Daylight, CloudSea;
    }

    public sealed class SkyShaderLocs
    {
        public int CamFwd, CamRight, CamUp, Aspect, TanHalfFov, Time;
        public int SunVec, MoonVec, SkyTop, SkyHorizon, SunColor, Daylight, Rain, Desert, Quality;
    }

    public sealed class ShaderLocs
    {
        public int ViewPos, SunDir, SunColor, SkyAmbient, GroundAmbient, FogColor, FogDensity, Time, EmissiveBoost, SpotPos, SpotDir, SpotOn, Alpha, Wind;
        public readonly int[] PointPos = new int[8];
        public readonly int[] PointCol = new int[8];
    }

    public RenderAssets(QualityLevel quality = QualityLevel.High)
    {
        Quality = quality;
        string dir = AkamsiPaths.Asset("shaders");
        Lit = Raylib.LoadShader(Path.Combine(dir, "stylized.vs"), Path.Combine(dir, "stylized.fs"));
        LitInstanced = Raylib.LoadShader(Path.Combine(dir, "stylized_instanced.vs"), Path.Combine(dir, "stylized.fs"));
        CharTextured = Raylib.LoadShader(Path.Combine(dir, "char_textured.vs"), Path.Combine(dir, "char_textured.fs"));
        Sky = Raylib.LoadShader(null, Path.Combine(dir, "sky.fs"));
        Water = Raylib.LoadShader(Path.Combine(dir, "stylized.vs"), Path.Combine(dir, "water.fs"));
        PostFx = Raylib.LoadShader(null, Path.Combine(dir, "postfx.fs"));
        var img1x1 = Raylib.GenImageColor(1, 1, Color.White);
        WhiteTex = Raylib.LoadTextureFromImage(img1x1);
        Raylib.UnloadImage(img1x1);
        Lit.Locs[(int)ShaderLocationIndex.MatrixModel] = Raylib.GetShaderLocation(Lit, "matModel");
        Lit.Locs[(int)ShaderLocationIndex.MatrixNormal] = Raylib.GetShaderLocation(Lit, "matNormal");
        CharTextured.Locs[(int)ShaderLocationIndex.MatrixModel] = Raylib.GetShaderLocation(CharTextured, "matModel");
        CharTextured.Locs[(int)ShaderLocationIndex.MatrixNormal] = Raylib.GetShaderLocation(CharTextured, "matNormal");
        Water.Locs[(int)ShaderLocationIndex.MatrixModel] = Raylib.GetShaderLocation(Water, "matModel");
        Water.Locs[(int)ShaderLocationIndex.MatrixNormal] = Raylib.GetShaderLocation(Water, "matNormal");
        LitInstanced.Locs[(int)ShaderLocationIndex.MatrixMvp] = Raylib.GetShaderLocation(LitInstanced, "mvp");
        LitInstanced.Locs[(int)ShaderLocationIndex.MatrixModel] = Raylib.GetShaderLocationAttrib(LitInstanced, "instanceTransform");
        Locs = Resolve(Lit);
        InstLocs = Resolve(LitInstanced);
        CharTexturedLocs = Resolve(CharTextured);
        WaterLocs = new WaterShaderLocs
        {
            ViewPos = Raylib.GetShaderLocation(Water, "uViewPos"),
            SunDir = Raylib.GetShaderLocation(Water, "uSunDir"),
            SunColor = Raylib.GetShaderLocation(Water, "uSunColor"),
            SkyTop = Raylib.GetShaderLocation(Water, "uSkyTop"),
            SkyHorizon = Raylib.GetShaderLocation(Water, "uSkyHorizon"),
            FogColor = Raylib.GetShaderLocation(Water, "uFogColor"),
            FogDensity = Raylib.GetShaderLocation(Water, "uFogDensity"),
            Time = Raylib.GetShaderLocation(Water, "uTime"),
            Daylight = Raylib.GetShaderLocation(Water, "uDaylight"),
            CloudSea = Raylib.GetShaderLocation(Water, "uCloudSea"),
        };
        SkyLocs = new SkyShaderLocs
        {
            CamFwd = Raylib.GetShaderLocation(Sky, "uCamFwd"),
            CamRight = Raylib.GetShaderLocation(Sky, "uCamRight"),
            CamUp = Raylib.GetShaderLocation(Sky, "uCamUp"),
            Aspect = Raylib.GetShaderLocation(Sky, "uAspect"),
            TanHalfFov = Raylib.GetShaderLocation(Sky, "uTanHalfFov"),
            Time = Raylib.GetShaderLocation(Sky, "uTime"),
            SunVec = Raylib.GetShaderLocation(Sky, "uSunVec"),
            MoonVec = Raylib.GetShaderLocation(Sky, "uMoonVec"),
            SkyTop = Raylib.GetShaderLocation(Sky, "uSkyTop"),
            SkyHorizon = Raylib.GetShaderLocation(Sky, "uSkyHorizon"),
            SunColor = Raylib.GetShaderLocation(Sky, "uSunColor"),
            Daylight = Raylib.GetShaderLocation(Sky, "uDaylight"),
            Rain = Raylib.GetShaderLocation(Sky, "uRain"),
            Desert = Raylib.GetShaderLocation(Sky, "uDesert"),
            Quality = Raylib.GetShaderLocation(Sky, "uQuality"),
        };
        PostResLoc = Raylib.GetShaderLocation(PostFx, "uResolution");
        PostVignetteLoc = Raylib.GetShaderLocation(PostFx, "uVignette");
        PostWarmthLoc = Raylib.GetShaderLocation(PostFx, "uWarmth");
        PostSatLoc = Raylib.GetShaderLocation(PostFx, "uSaturation");

        LitMaterial = Raylib.LoadMaterialDefault();
        LitMaterial.Shader = Lit;
        InstancedMaterial = Raylib.LoadMaterialDefault();
        InstancedMaterial.Shader = LitInstanced;
        WaterMaterial = Raylib.LoadMaterialDefault();
        WaterMaterial.Shader = Water;

        int detail = quality == QualityLevel.Low ? 0 : 1;
        var mb = new MeshBuilder();
        var prefabs = PrefabCatalog.All;
        PrefabMeshes = new Mesh[prefabs.Count];
        PrefabRadius = new float[prefabs.Count];
        string prefabModelDir = AkamsiPaths.Asset("models", "prefabs");
        int loadedBlenderPrefabs = 0;

        for (int i = 0; i < prefabs.Count; i++)
        {
            string meshPath = Path.Combine(prefabModelDir, $"{prefabs[i].Id}.akmesh");
            if (AkMeshLoader.TryLoad(meshPath, out var loadedMesh, out float loadedRadius))
            {
                PrefabMeshes[i] = loadedMesh;
                PrefabRadius[i] = loadedRadius;
                loadedBlenderPrefabs++;
                continue;
            }
            mb.Clear();
            foreach (var part in prefabs[i].Parts) mb.AddPart(part, detail);
            float r = 0.5f;
            foreach (var p in mb.Positions) r = MathF.Max(r, p.Length());
            PrefabRadius[i] = r;
            PrefabMeshes[i] = mb.Upload();
        }

        // Load Blender-sculpted character rig meshes & full-textured animated Rodin 3D GLB characters
        string charModelDir = AkamsiPaths.Asset("models", "characters");
        if (Directory.Exists(charModelDir))
        {
            foreach (string file in Directory.EnumerateFiles(charModelDir, "*.akmesh"))
            {
                string key = Path.GetFileNameWithoutExtension(file);
                if (AkMeshLoader.TryLoad(file, out var cm, out _))
                    CharMeshes[key] = cm;
            }
            foreach (string file in Directory.EnumerateFiles(charModelDir, "rodin_*.glb"))
            {
                string key = Path.GetFileNameWithoutExtension(file);
                var model = Raylib.LoadModel(file);
                if (model.MeshCount <= 0) { Raylib.UnloadModel(model); continue; }
                for (int m = 0; m < model.MaterialCount; m++)
                {
                    model.Materials[m].Shader = CharTextured;
                    if (model.Materials[m].Maps[(int)MaterialMapIndex.Albedo].Texture.Id == 0)
                        model.Materials[m].Maps[(int)MaterialMapIndex.Albedo].Texture = WhiteTex;
                }
                int animCount = 0;
                var anims = Raylib.LoadModelAnimations(file, ref animCount);
                var rc = new RodinCharacterAsset { Model = model, Anims = anims, AnimCount = animCount };
                for (int ai = 0; ai < animCount; ai++)
                {
                    string aname = Marshal.PtrToStringUTF8((IntPtr)anims[ai].Name) ?? "";
                    if (aname.Equals("Idle", StringComparison.OrdinalIgnoreCase)) rc.IdleAnim = ai;
                    else if (aname.Equals("Walk", StringComparison.OrdinalIgnoreCase)) rc.WalkAnim = ai;
                    else if (aname.Equals("Run", StringComparison.OrdinalIgnoreCase)) rc.RunAnim = ai;
                    else if (aname.Equals("Cheer", StringComparison.OrdinalIgnoreCase)) rc.CheerAnim = ai;
                    else if (aname.Equals("Pray", StringComparison.OrdinalIgnoreCase)) rc.PrayAnim = ai;
                }
                if (rc.IdleAnim < 0 && animCount > 0) rc.IdleAnim = 0;
                RodinChars[key] = rc;
            }
        }

        UnitSphere = Build(b => { b.SetPart(Matrix4x4.Identity, Vector3.One, 0, 0.6f); b.Sphere(detail >= 1 ? 12 : 7, detail >= 1 ? 16 : 10); });
        UnitCapsule = Build(b => { b.SetPart(Matrix4x4.Identity, Vector3.One, 0, 0.6f); b.CapsuleUnit(2.2f, detail >= 1 ? 14 : 8); });
        UnitCapsuleLong = Build(b => { b.SetPart(Matrix4x4.Identity, Vector3.One, 0, 0.6f); b.CapsuleUnit(4f, detail >= 1 ? 12 : 8); });
        UnitRoundBox = Build(b => { b.SetPart(Matrix4x4.Identity, Vector3.One, 0, 0.6f); b.RoundBox(Vector3.One, 0.22f, 2); });
        UnitCylinder = Build(b => { b.SetPart(Matrix4x4.Identity, Vector3.One, 0, 0.6f); b.Cylinder(16); });
        UnitCone = Build(b => { b.SetPart(Matrix4x4.Identity, Vector3.One, 0, 0.6f); b.Cylinder(16, true, 0f); });
        UnitDisc = Build(b => { b.SetPart(Matrix4x4.Identity, Vector3.One, 0, 0.9f); b.Disc(28); });
        Log.Info("Render", $"Loaded {loadedBlenderPrefabs}/{prefabs.Count} Blender prefab meshes, {CharMeshes.Count} character parts, and {RodinChars.Count} Rodin 3D GLB characters (quality {quality}).");
    }

    private static Mesh Build(Action<MeshBuilder> build)
    {
        var b = new MeshBuilder();
        build(b);
        return b.Upload();
    }

    private static ShaderLocs Resolve(Shader s)
    {
        var l = new ShaderLocs
        {
            ViewPos = Raylib.GetShaderLocation(s, "uViewPos"), SunDir = Raylib.GetShaderLocation(s, "uSunDir"), SunColor = Raylib.GetShaderLocation(s, "uSunColor"),
            SkyAmbient = Raylib.GetShaderLocation(s, "uSkyAmbient"), GroundAmbient = Raylib.GetShaderLocation(s, "uGroundAmbient"),
            FogColor = Raylib.GetShaderLocation(s, "uFogColor"), FogDensity = Raylib.GetShaderLocation(s, "uFogDensity"), Time = Raylib.GetShaderLocation(s, "uTime"),
            EmissiveBoost = Raylib.GetShaderLocation(s, "uEmissiveBoost"), SpotPos = Raylib.GetShaderLocation(s, "uSpotPos"), SpotDir = Raylib.GetShaderLocation(s, "uSpotDir"),
            SpotOn = Raylib.GetShaderLocation(s, "uSpotOn"), Alpha = Raylib.GetShaderLocation(s, "uAlpha"), Wind = Raylib.GetShaderLocation(s, "uWind"),
        };
        for (int i = 0; i < 8; i++)
        {
            l.PointPos[i] = Raylib.GetShaderLocation(s, $"uPointPos[{i}]");
            l.PointCol[i] = Raylib.GetShaderLocation(s, $"uPointCol[{i}]");
        }
        return l;
    }

    public void Dispose()
    {
        foreach (var m in PrefabMeshes) Raylib.UnloadMesh(m);
        foreach (var m in CharMeshes.Values) Raylib.UnloadMesh(m);
        CharMeshes.Clear();
        foreach (var rc in RodinChars.Values)
        {
            if (rc.Anims != null && rc.AnimCount > 0) Raylib.UnloadModelAnimations(rc.Anims, rc.AnimCount);
            Raylib.UnloadModel(rc.Model);
        }
        RodinChars.Clear();
        foreach (var m in new[] { UnitSphere, UnitCapsule, UnitCapsuleLong, UnitRoundBox, UnitCylinder, UnitCone, UnitDisc }) Raylib.UnloadMesh(m);
        Raylib.UnloadTexture(WhiteTex);
        Raylib.UnloadShader(Lit);
        Raylib.UnloadShader(LitInstanced);
        Raylib.UnloadShader(CharTextured);
        Raylib.UnloadShader(Sky);
        Raylib.UnloadShader(Water);
        Raylib.UnloadShader(PostFx);
    }
}
