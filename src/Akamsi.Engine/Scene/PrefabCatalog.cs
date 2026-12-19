using System.Collections.Frozen;
using System.Numerics;

namespace Akamsi.Engine.Scene;

public enum PartShape : byte { Sphere, Capsule, RoundBox, Cylinder, Cone, Prism, Box, Disc }

/// <summary>One smooth primitive of a prefab's visual. Size is the full extent in meters.</summary>
public readonly record struct PrefabPart(PartShape Shape, Vector3 Offset, Vector3 Size, Vector3 Color, Vector3 RotationDeg = default, float Emissive = 0, float Roughness = 0.7f);

public enum PrefabCategory : byte { Building, Nature, Prop, Vehicle, Light, Gameplay, Character, Marker, Horror }

public sealed class PrefabDef
{
    public required string Id { get; init; }
    public required string NameId { get; init; }
    public required string NameEn { get; init; }
    public PrefabCategory Category { get; init; }
    public PrefabPart[] Parts { get; init; } = [];
    /// <summary>Collision footprint half extents (XZ) and height (Y). Zero = no collision.</summary>
    public Vector3 Collider { get; init; }
    public bool CircleCollider { get; init; }
    public PointLight? Light { get; init; }
    public bool IsCharacterSpawn { get; init; }
    public bool EditorOnly { get; init; }
    public bool Dynamic { get; init; }
    public string Name => Akamsi.Core.Loc.Current == Akamsi.Core.Language.Indonesian ? NameId : NameEn;
}

/// <summary>
/// Built-in prefab library. Visuals are composed from smooth primitives (rounded boxes, capsules, spheres)
/// so the world reads as stylized semi-realistic instead of blocky, while staying extremely light to render (instancing-friendly).
/// </summary>
public static class PrefabCatalog
{
    private static readonly List<PrefabDef> s_list = [];
    private static FrozenDictionary<string, int> s_index = FrozenDictionary<string, int>.Empty;

    public static IReadOnlyList<PrefabDef> All => s_list;

    static PrefabCatalog() => Build();

    public static int IndexOf(string id) => s_index.TryGetValue(id, out int i) ? i : -1;
    public static PrefabDef? Get(string id) => s_index.TryGetValue(id, out int i) ? s_list[i] : null;
    public static PrefabDef Get(int index) => s_list[index];

    // ---- palette (warm kampung tones) ----
    private static readonly Vector3 Cream = new(0.93f, 0.87f, 0.74f);
    private static readonly Vector3 Terracotta = new(0.74f, 0.34f, 0.22f);
    private static readonly Vector3 Teal = new(0.20f, 0.58f, 0.56f);
    private static readonly Vector3 Mint = new(0.62f, 0.84f, 0.72f);
    private static readonly Vector3 WoodDark = new(0.40f, 0.26f, 0.16f);
    private static readonly Vector3 Wood = new(0.62f, 0.44f, 0.27f);
    private static readonly Vector3 Leaf = new(0.27f, 0.55f, 0.24f);
    private static readonly Vector3 LeafDeep = new(0.17f, 0.40f, 0.20f);
    private static readonly Vector3 Bamboo = new(0.66f, 0.70f, 0.32f);
    private static readonly Vector3 Stone = new(0.56f, 0.55f, 0.52f);
    private static readonly Vector3 Red = new(0.86f, 0.18f, 0.18f);
    private static readonly Vector3 White = new(0.95f, 0.95f, 0.93f);
    private static readonly Vector3 Yellow = new(0.98f, 0.80f, 0.22f);
    private static readonly Vector3 Blue = new(0.20f, 0.42f, 0.78f);
    private static readonly Vector3 Dark = new(0.12f, 0.12f, 0.14f);
    private static readonly Vector3 Metal = new(0.55f, 0.58f, 0.62f);
    private static readonly Vector3 Glass = new(0.55f, 0.75f, 0.85f);
    private static readonly Vector3 Warm = new(1.0f, 0.78f, 0.45f);

    private static PrefabPart P(PartShape s, float x, float y, float z, float sx, float sy, float sz, Vector3 c, float rx = 0, float ry = 0, float rz = 0, float emissive = 0, float rough = 0.7f)
        => new(s, new Vector3(x, y, z), new Vector3(sx, sy, sz), c, new Vector3(rx, ry, rz), emissive, rough);

    private static void Add(string id, string nameId, string nameEn, PrefabCategory cat, Vector3 collider, params PrefabPart[] parts)
        => s_list.Add(new PrefabDef { Id = id, NameId = nameId, NameEn = nameEn, Category = cat, Collider = collider, Parts = parts });

    private static void Build()
    {
        // ---------------- Buildings ----------------
        Add("rumah_kampung", "Rumah Kampung", "Kampung House", PrefabCategory.Building, new(3.1f, 3.2f, 2.6f),
            P(PartShape.RoundBox, 0, 0.15f, 0, 6.6f, 0.3f, 5.6f, Stone),
            P(PartShape.RoundBox, 0, 1.6f, 0, 6f, 2.9f, 5f, Cream),
            P(PartShape.Prism, 0, 3.75f, 0, 6.9f, 1.6f, 5.9f, Terracotta, rough: 0.55f),
            P(PartShape.RoundBox, 0, 1.15f, 2.52f, 1.1f, 2.0f, 0.12f, WoodDark),
            P(PartShape.RoundBox, -1.9f, 1.75f, 2.52f, 1.2f, 0.9f, 0.1f, Glass, rough: 0.2f),
            P(PartShape.RoundBox, 1.9f, 1.75f, 2.52f, 1.2f, 0.9f, 0.1f, Glass, rough: 0.2f),
            P(PartShape.RoundBox, 0, 3.05f, 2.75f, 6.4f, 0.12f, 0.6f, Teal));
        Add("rumah_joglo", "Rumah Joglo", "Joglo House", PrefabCategory.Building, new(4.4f, 4.5f, 4.4f),
            P(PartShape.RoundBox, 0, 0.25f, 0, 9.4f, 0.5f, 9.4f, Stone),
            P(PartShape.RoundBox, 0, 1.8f, 0, 7.4f, 2.6f, 7.4f, Wood),
            P(PartShape.Cylinder, -3.9f, 1.8f, 3.9f, 0.35f, 3.1f, 0.35f, WoodDark),
            P(PartShape.Cylinder, 3.9f, 1.8f, 3.9f, 0.35f, 3.1f, 0.35f, WoodDark),
            P(PartShape.Cylinder, -3.9f, 1.8f, -3.9f, 0.35f, 3.1f, 0.35f, WoodDark),
            P(PartShape.Cylinder, 3.9f, 1.8f, -3.9f, 0.35f, 3.1f, 0.35f, WoodDark),
            P(PartShape.Prism, 0, 3.75f, 0, 10.4f, 1.3f, 10.4f, Terracotta, rough: 0.55f),
            P(PartShape.Prism, 0, 5.1f, 0, 5.2f, 1.9f, 5.2f, Terracotta, rough: 0.55f),
            P(PartShape.RoundBox, 0, 1.4f, 3.72f, 1.6f, 2.2f, 0.12f, WoodDark));
        Add("warung", "Warung", "Food Stall", PrefabCategory.Building, new(1.9f, 1.6f, 1.3f),
            P(PartShape.RoundBox, 0, 0.55f, 0.4f, 3.6f, 1.1f, 1.0f, Teal),
            P(PartShape.RoundBox, 0, 1.15f, 0.4f, 3.8f, 0.08f, 1.2f, Wood),
            P(PartShape.RoundBox, 0, 1.3f, -0.7f, 3.6f, 2.6f, 1.2f, Cream),
            P(PartShape.Prism, 0, 2.85f, 0, 4.4f, 0.7f, 3.0f, Red, rough: 0.6f),
            P(PartShape.Cylinder, -1.7f, 1.4f, 1.1f, 0.12f, 2.8f, 0.12f, WoodDark),
            P(PartShape.Cylinder, 1.7f, 1.4f, 1.1f, 0.12f, 2.8f, 0.12f, WoodDark),
            P(PartShape.Sphere, -0.9f, 1.32f, 0.4f, 0.32f, 0.26f, 0.32f, Yellow),
            P(PartShape.Cylinder, 0.6f, 1.35f, 0.35f, 0.25f, 0.35f, 0.25f, Red),
            P(PartShape.Cylinder, 1.0f, 1.35f, 0.45f, 0.22f, 0.32f, 0.22f, Glass, rough: 0.2f));
        Add("minimarket", "Minimarket SerbaAda", "SerbaAda Minimarket", PrefabCategory.Building, new(3.6f, 2f, 3.1f),
            P(PartShape.RoundBox, 0, 1.75f, 0, 7.2f, 3.5f, 6.2f, White),
            P(PartShape.RoundBox, 0, 3.65f, 0.1f, 7.5f, 0.35f, 6.5f, Blue),
            P(PartShape.RoundBox, 0, 3.0f, 3.12f, 6.8f, 0.7f, 0.1f, Red, emissive: 0.35f),
            P(PartShape.RoundBox, 0, 1.35f, 3.12f, 4.6f, 2.3f, 0.08f, Glass, rough: 0.1f),
            P(PartShape.RoundBox, 0, 3.0f, 3.2f, 3.2f, 0.36f, 0.04f, Yellow, emissive: 0.6f));
        Add("pos_ronda", "Pos Ronda", "Night-Watch Hut", PrefabCategory.Building, new(1.3f, 1.4f, 1.1f),
            P(PartShape.RoundBox, 0, 0.55f, 0, 2.4f, 0.12f, 2.0f, Bamboo),
            P(PartShape.Cylinder, -1.1f, 1.3f, -0.9f, 0.14f, 2.6f, 0.14f, Bamboo),
            P(PartShape.Cylinder, 1.1f, 1.3f, -0.9f, 0.14f, 2.6f, 0.14f, Bamboo),
            P(PartShape.Cylinder, -1.1f, 1.3f, 0.9f, 0.14f, 2.6f, 0.14f, Bamboo),
            P(PartShape.Cylinder, 1.1f, 1.3f, 0.9f, 0.14f, 2.6f, 0.14f, Bamboo),
            P(PartShape.Prism, 0, 2.85f, 0, 2.9f, 0.7f, 2.5f, Wood),
            P(PartShape.Cylinder, 1.25f, 1.6f, 1.0f, 0.18f, 0.7f, 0.18f, WoodDark));
        Add("rumah_kosong", "Rumah Kosong", "Abandoned House", PrefabCategory.Horror, new(4.2f, 3.5f, 3.6f),
            P(PartShape.RoundBox, 0, 0.2f, 0, 8.8f, 0.4f, 7.6f, Stone * 0.6f),
            P(PartShape.RoundBox, 0, 1.9f, 0, 8.2f, 3.4f, 7f, new Vector3(0.48f, 0.47f, 0.42f)),
            P(PartShape.Prism, 0, 4.4f, 0, 9.2f, 1.8f, 8f, new Vector3(0.30f, 0.22f, 0.20f)),
            P(PartShape.RoundBox, 0, 1.3f, 3.52f, 1.3f, 2.3f, 0.12f, Dark),
            P(PartShape.RoundBox, -2.6f, 2.1f, 3.52f, 1.3f, 1.1f, 0.1f, Dark),
            P(PartShape.RoundBox, 2.6f, 2.1f, 3.52f, 1.3f, 1.1f, 0.1f, new Vector3(0.9f, 0.7f, 0.35f), emissive: 0.5f),
            P(PartShape.RoundBox, 2.4f, 2.1f, 3.6f, 1.6f, 0.12f, 0.08f, WoodDark, rz: 25));
        Add("gapura", "Gapura 17-an", "Independence Gate", PrefabCategory.Building, new(2.8f, 2.5f, 0.4f),
            P(PartShape.RoundBox, -2.4f, 1.8f, 0, 0.8f, 3.6f, 0.8f, White),
            P(PartShape.RoundBox, 2.4f, 1.8f, 0, 0.8f, 3.6f, 0.8f, White),
            P(PartShape.RoundBox, 0, 3.9f, 0, 5.8f, 0.7f, 0.9f, Red),
            P(PartShape.RoundBox, 0, 4.45f, 0, 5.4f, 0.35f, 0.7f, White),
            P(PartShape.Cone, -2.4f, 3.95f, 0, 0.9f, 0.9f, 0.9f, Red),
            P(PartShape.Cone, 2.4f, 3.95f, 0, 0.9f, 0.9f, 0.9f, Red));

        // ---------------- Nature ----------------
        Add("pohon_kelapa", "Pohon Kelapa", "Coconut Palm", PrefabCategory.Nature, new(0.3f, 4, 0.3f),
            P(PartShape.Cylinder, 0, 1.5f, 0, 0.36f, 3.0f, 0.36f, Wood, rz: 4),
            P(PartShape.Cylinder, 0.18f, 4.3f, 0, 0.3f, 2.8f, 0.3f, Wood, rz: 7),
            P(PartShape.Capsule, 1.3f, 5.7f, 0, 2.9f, 0.18f, 0.7f, Leaf, rz: -24),
            P(PartShape.Capsule, -1.0f, 5.75f, 0, 2.9f, 0.18f, 0.7f, Leaf, rz: 22),
            P(PartShape.Capsule, 0.2f, 5.75f, 1.2f, 0.7f, 0.18f, 2.9f, LeafDeep, rx: 22),
            P(PartShape.Capsule, 0.2f, 5.7f, -1.2f, 0.7f, 0.18f, 2.9f, LeafDeep, rx: -24),
            P(PartShape.Sphere, 0.35f, 5.55f, 0.15f, 0.32f, 0.32f, 0.32f, new Vector3(0.45f, 0.36f, 0.12f)),
            P(PartShape.Sphere, 0.05f, 5.5f, -0.2f, 0.3f, 0.3f, 0.3f, new Vector3(0.40f, 0.42f, 0.14f)));
        Add("pohon_beringin", "Pohon Beringin", "Banyan Tree", PrefabCategory.Nature, new(1.0f, 6, 1.0f),
            P(PartShape.Cylinder, 0, 1.8f, 0, 1.4f, 3.6f, 1.4f, WoodDark),
            P(PartShape.Sphere, 0, 5.0f, 0, 6.5f, 4.2f, 6.5f, LeafDeep),
            P(PartShape.Sphere, 2.0f, 4.4f, 1.0f, 3.6f, 2.8f, 3.6f, Leaf),
            P(PartShape.Sphere, -2.1f, 4.6f, -0.8f, 3.8f, 3.0f, 3.8f, Leaf),
            P(PartShape.Cylinder, 1.6f, 2.4f, 0.8f, 0.12f, 3.2f, 0.12f, Wood),
            P(PartShape.Cylinder, -1.5f, 2.5f, -0.6f, 0.12f, 3.0f, 0.12f, Wood));
        Add("pohon_mangga", "Pohon Mangga", "Mango Tree", PrefabCategory.Nature, new(0.4f, 4, 0.4f),
            P(PartShape.Cylinder, 0, 1.2f, 0, 0.5f, 2.4f, 0.5f, Wood),
            P(PartShape.Sphere, 0, 3.4f, 0, 3.6f, 3.0f, 3.6f, Leaf),
            P(PartShape.Sphere, 0.9f, 3.0f, 0.6f, 0.3f, 0.36f, 0.3f, Yellow),
            P(PartShape.Sphere, -0.8f, 2.9f, 0.9f, 0.3f, 0.36f, 0.3f, new Vector3(0.85f, 0.65f, 0.15f)));
        Add("rumpun_bambu", "Rumpun Bambu", "Bamboo Grove", PrefabCategory.Nature, new(0.9f, 5, 0.9f),
            P(PartShape.Cylinder, 0, 3f, 0, 0.16f, 6f, 0.16f, Bamboo, rz: 3),
            P(PartShape.Cylinder, 0.5f, 2.8f, 0.3f, 0.15f, 5.6f, 0.15f, Bamboo, rz: -6),
            P(PartShape.Cylinder, -0.4f, 2.6f, 0.4f, 0.14f, 5.2f, 0.14f, Bamboo, rx: 5),
            P(PartShape.Cylinder, 0.2f, 3.2f, -0.5f, 0.15f, 6.4f, 0.15f, Bamboo, rx: -5),
            P(PartShape.Sphere, 0.1f, 5.6f, 0, 2.4f, 1.6f, 2.4f, Leaf));
        Add("semak", "Semak", "Bush", PrefabCategory.Nature, default,
            P(PartShape.Sphere, 0, 0.45f, 0, 1.4f, 0.9f, 1.4f, Leaf),
            P(PartShape.Sphere, 0.5f, 0.35f, 0.3f, 0.9f, 0.7f, 0.9f, LeafDeep));
        Add("batu", "Batu", "Rock", PrefabCategory.Nature, new(0.7f, 0.6f, 0.6f),
            P(PartShape.Sphere, 0, 0.3f, 0, 1.5f, 0.9f, 1.2f, Stone, rough: 0.9f),
            P(PartShape.Sphere, 0.5f, 0.2f, 0.3f, 0.8f, 0.5f, 0.7f, Stone * 0.9f, rough: 0.9f));
        Add("pohon_mati", "Pohon Mati", "Dead Tree", PrefabCategory.Horror, new(0.4f, 4, 0.4f),
            P(PartShape.Cylinder, 0, 2f, 0, 0.5f, 4f, 0.5f, new Vector3(0.28f, 0.24f, 0.22f), rz: 6),
            P(PartShape.Cylinder, 0.7f, 3.4f, 0, 0.16f, 1.8f, 0.16f, new Vector3(0.28f, 0.24f, 0.22f), rz: -45),
            P(PartShape.Cylinder, -0.6f, 3.0f, 0.2f, 0.14f, 1.6f, 0.14f, new Vector3(0.28f, 0.24f, 0.22f), rz: 50));
        Add("sawah", "Petak Sawah", "Rice Paddy", PrefabCategory.Nature, default,
            P(PartShape.RoundBox, 0, 0.05f, 0, 8f, 0.1f, 6f, new Vector3(0.36f, 0.52f, 0.62f), rough: 0.15f),
            P(PartShape.RoundBox, 0, 0.18f, 0, 7.6f, 0.25f, 5.6f, new Vector3(0.52f, 0.78f, 0.30f)));
        Add("kolam", "Empang", "Fish Pond", PrefabCategory.Nature, default,
            P(PartShape.Disc, 0, 0.04f, 0, 7f, 1f, 5f, new Vector3(0.20f, 0.45f, 0.48f), rough: 0.05f),
            P(PartShape.Cylinder, 0, 0.02f, 0, 7.6f, 0.06f, 5.6f, Stone));

        // ---------------- Props ----------------
        Add("gerobak_bakso", "Gerobak Bakso", "Bakso Cart", PrefabCategory.Vehicle, new(0.9f, 1.4f, 0.5f),
            P(PartShape.RoundBox, 0, 0.95f, 0, 1.6f, 0.9f, 0.8f, Red),
            P(PartShape.RoundBox, 0, 1.45f, 0, 1.7f, 0.08f, 0.9f, Glass, rough: 0.2f),
            P(PartShape.RoundBox, 0, 1.95f, 0, 1.9f, 0.08f, 1.1f, Yellow),
            P(PartShape.Cylinder, -0.75f, 1.7f, 0, 0.06f, 0.5f, 0.06f, Metal),
            P(PartShape.Cylinder, 0.75f, 1.7f, 0, 0.06f, 0.5f, 0.06f, Metal),
            P(PartShape.Cylinder, -0.45f, 0.32f, 0.42f, 0.6f, 0.12f, 0.6f, Dark, rx: 90),
            P(PartShape.Cylinder, 0.45f, 0.32f, 0.42f, 0.6f, 0.12f, 0.6f, Dark, rx: 90),
            P(PartShape.Cylinder, 0.3f, 1.55f, 0, 0.35f, 0.25f, 0.35f, Metal, rough: 0.3f));
        Add("angkot", "Angkot", "Minibus (Angkot)", PrefabCategory.Vehicle, new(1.0f, 1.2f, 2.3f),
            P(PartShape.RoundBox, 0, 1.05f, 0, 1.9f, 1.4f, 4.4f, new Vector3(0.16f, 0.66f, 0.84f)),
            P(PartShape.RoundBox, 0, 1.45f, 0.3f, 1.94f, 0.5f, 3.4f, Glass, rough: 0.15f),
            P(PartShape.RoundBox, 0, 0.55f, 0, 1.96f, 0.18f, 4.5f, White),
            P(PartShape.Cylinder, -0.85f, 0.34f, 1.4f, 0.66f, 0.26f, 0.66f, Dark, rz: 90),
            P(PartShape.Cylinder, 0.85f, 0.34f, 1.4f, 0.66f, 0.26f, 0.66f, Dark, rz: 90),
            P(PartShape.Cylinder, -0.85f, 0.34f, -1.4f, 0.66f, 0.26f, 0.66f, Dark, rz: 90),
            P(PartShape.Cylinder, 0.85f, 0.34f, -1.4f, 0.66f, 0.26f, 0.66f, Dark, rz: 90),
            P(PartShape.Sphere, -0.6f, 0.95f, 2.2f, 0.25f, 0.25f, 0.1f, Warm, emissive: 0.8f),
            P(PartShape.Sphere, 0.6f, 0.95f, 2.2f, 0.25f, 0.25f, 0.1f, Warm, emissive: 0.8f));
        Add("motor_bebek", "Motor Bebek", "Scooter", PrefabCategory.Vehicle, new(0.3f, 0.6f, 0.9f),
            P(PartShape.Capsule, 0, 0.6f, 0, 0.4f, 0.5f, 1.5f, Red),
            P(PartShape.RoundBox, 0, 0.85f, -0.25f, 0.34f, 0.12f, 0.7f, Dark),
            P(PartShape.Cylinder, 0, 0.3f, 0.65f, 0.56f, 0.12f, 0.56f, Dark, rz: 90),
            P(PartShape.Cylinder, 0, 0.3f, -0.65f, 0.56f, 0.12f, 0.56f, Dark, rz: 90),
            P(PartShape.Cylinder, 0, 1.05f, 0.62f, 0.05f, 0.6f, 0.05f, Metal),
            P(PartShape.Cylinder, 0, 1.3f, 0.62f, 0.7f, 0.05f, 0.05f, Metal, rz: 90));
        Add("lampu_jalan", "Lampu Jalan", "Street Lamp", PrefabCategory.Light, new(0.15f, 2, 0.15f),
            P(PartShape.Cylinder, 0, 2f, 0, 0.14f, 4f, 0.14f, Metal),
            P(PartShape.Cylinder, 0.45f, 3.95f, 0, 0.9f, 0.08f, 0.08f, Metal, rz: 90),
            P(PartShape.Sphere, 0.85f, 3.8f, 0, 0.35f, 0.25f, 0.35f, Warm, emissive: 1.6f));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = Warm, Radius = 11, Intensity = 1.3f, Offset = new(0.85f, 3.6f, 0) });
        Add("obor", "Obor", "Torch", PrefabCategory.Light, default,
            P(PartShape.Cylinder, 0, 0.8f, 0, 0.08f, 1.6f, 0.08f, Bamboo),
            P(PartShape.Cone, 0, 1.75f, 0, 0.25f, 0.4f, 0.25f, new Vector3(1f, 0.55f, 0.15f), emissive: 2f));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = new(1f, 0.6f, 0.25f), Radius = 7, Intensity = 1.2f, Offset = new(0, 1.8f, 0), Flicker = 0.35f });
        Add("api_liar", "Api Liar", "Wildfire", PrefabCategory.Nature, default,
            P(PartShape.Cylinder, -0.3f, 0.12f, 0.1f, 0.14f, 1.1f, 0.14f, new Vector3(0.22f, 0.14f, 0.08f), rz: 80),
            P(PartShape.Cylinder, 0.25f, 0.12f, -0.15f, 0.12f, 1.0f, 0.12f, new Vector3(0.22f, 0.14f, 0.08f), rx: 75),
            P(PartShape.Cone, 0, 0.75f, 0, 0.9f, 1.5f, 0.9f, new Vector3(1f, 0.42f, 0.08f), emissive: 2.2f),
            P(PartShape.Cone, 0.35f, 0.55f, 0.25f, 0.5f, 1.0f, 0.5f, new Vector3(1f, 0.7f, 0.15f), emissive: 2.6f),
            P(PartShape.Cone, -0.35f, 0.5f, -0.2f, 0.5f, 0.9f, 0.5f, new Vector3(0.95f, 0.25f, 0.06f), emissive: 2.2f),
            P(PartShape.Sphere, 0.1f, 2.3f, 0.05f, 0.9f, 0.6f, 0.9f, new Vector3(0.35f, 0.33f, 0.32f), rough: 1f),
            P(PartShape.Sphere, -0.2f, 3.0f, 0.2f, 1.2f, 0.7f, 1.2f, new Vector3(0.45f, 0.43f, 0.42f), rough: 1f));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = new(1f, 0.5f, 0.2f), Radius = 9, Intensity = 1.6f, Offset = new(0, 1f, 0), Flicker = 0.6f });
        Add("lilin", "Lilin", "Candle", PrefabCategory.Horror, default,
            P(PartShape.Cylinder, 0, 0.12f, 0, 0.08f, 0.24f, 0.08f, White),
            P(PartShape.Sphere, 0, 0.29f, 0, 0.05f, 0.09f, 0.05f, new Vector3(1f, 0.7f, 0.3f), emissive: 3f));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = new(1f, 0.65f, 0.3f), Radius = 4, Intensity = 0.9f, Offset = new(0, 0.35f, 0), Flicker = 0.5f });
        Add("pagar_bambu", "Pagar Bambu", "Bamboo Fence", PrefabCategory.Prop, new(1.5f, 0.6f, 0.08f),
            P(PartShape.Cylinder, -1.4f, 0.55f, 0, 0.1f, 1.1f, 0.1f, Bamboo),
            P(PartShape.Cylinder, 0, 0.55f, 0, 0.1f, 1.1f, 0.1f, Bamboo),
            P(PartShape.Cylinder, 1.4f, 0.55f, 0, 0.1f, 1.1f, 0.1f, Bamboo),
            P(PartShape.Cylinder, 0, 0.75f, 0, 3f, 0.07f, 0.07f, Bamboo, rz: 90),
            P(PartShape.Cylinder, 0, 0.35f, 0, 3f, 0.07f, 0.07f, Bamboo, rz: 90));
        Add("meja_kursi", "Meja & Bangku", "Table & Bench", PrefabCategory.Prop, new(0.8f, 0.5f, 0.6f),
            P(PartShape.RoundBox, 0, 0.75f, 0, 1.6f, 0.08f, 0.8f, Wood),
            P(PartShape.RoundBox, 0, 0.37f, 0, 0.12f, 0.74f, 0.6f, WoodDark),
            P(PartShape.RoundBox, 0, 0.42f, 0.75f, 1.6f, 0.07f, 0.35f, Wood),
            P(PartShape.RoundBox, 0, 0.42f, -0.75f, 1.6f, 0.07f, 0.35f, Wood));
        Add("tiang_pinang", "Panjat Pinang", "Greased Pole", PrefabCategory.Gameplay, new(0.2f, 4, 0.2f),
            P(PartShape.Cylinder, 0, 4f, 0, 0.3f, 8f, 0.3f, new Vector3(0.55f, 0.40f, 0.25f), rough: 0.2f),
            P(PartShape.Cylinder, 0, 7.7f, 0, 2.2f, 0.12f, 2.2f, Bamboo),
            P(PartShape.Sphere, 0.8f, 7.3f, 0, 0.4f, 0.4f, 0.4f, Red),
            P(PartShape.Sphere, -0.8f, 7.3f, 0, 0.4f, 0.4f, 0.4f, Yellow),
            P(PartShape.Sphere, 0, 7.3f, 0.8f, 0.4f, 0.4f, 0.4f, Blue));
        Add("gawang", "Gawang", "Football Goal", PrefabCategory.Gameplay, default,
            P(PartShape.Cylinder, -2.5f, 1.1f, 0, 0.12f, 2.2f, 0.12f, White),
            P(PartShape.Cylinder, 2.5f, 1.1f, 0, 0.12f, 2.2f, 0.12f, White),
            P(PartShape.Cylinder, 0, 2.2f, 0, 5.1f, 0.12f, 0.12f, White, rz: 90));
        Add("bola", "Bola Plastik", "Plastic Ball", PrefabCategory.Gameplay, default,
            P(PartShape.Sphere, 0, 0.22f, 0, 0.44f, 0.44f, 0.44f, White, rough: 0.4f));
        s_list[^1] = new PrefabDef { Id = s_list[^1].Id, NameId = s_list[^1].NameId, NameEn = s_list[^1].NameEn, Category = s_list[^1].Category, Parts = s_list[^1].Parts, Dynamic = true };
        Add("sampah", "Kantong Sampah", "Trash Bag", PrefabCategory.Gameplay, default,
            // a lumpy plastic bag with knotted ears, a stray bottle and a crumpled paper beside it
            P(PartShape.Sphere, 0, 0.22f, 0, 0.5f, 0.42f, 0.46f, new Vector3(0.16f, 0.36f, 0.24f), rough: 0.25f),
            P(PartShape.Sphere, 0.08f, 0.4f, 0.02f, 0.34f, 0.26f, 0.32f, new Vector3(0.18f, 0.4f, 0.27f), rough: 0.25f),
            P(PartShape.Cone, -0.06f, 0.56f, 0, 0.1f, 0.16f, 0.1f, new Vector3(0.18f, 0.4f, 0.27f), rz: 25),
            P(PartShape.Cone, 0.07f, 0.56f, 0, 0.1f, 0.16f, 0.1f, new Vector3(0.18f, 0.4f, 0.27f), rz: -25),
            P(PartShape.Capsule, 0.42f, 0.06f, 0.1f, 0.24f, 0.09f, 0.09f, new Vector3(0.55f, 0.8f, 0.9f), rough: 0.15f),
            P(PartShape.Sphere, -0.36f, 0.05f, 0.16f, 0.13f, 0.1f, 0.12f, new Vector3(0.92f, 0.9f, 0.84f)));
        Add("spanduk", "Spanduk Kampanye Fiktif", "Fictional Campaign Banner", PrefabCategory.Prop, default,
            P(PartShape.Cylinder, -1.6f, 1.2f, 0, 0.08f, 2.4f, 0.08f, Bamboo),
            P(PartShape.Cylinder, 1.6f, 1.2f, 0, 0.08f, 2.4f, 0.08f, Bamboo),
            P(PartShape.RoundBox, 0, 1.8f, 0, 3.1f, 0.9f, 0.03f, Yellow),
            P(PartShape.RoundBox, 0, 1.8f, 0.02f, 2.4f, 0.3f, 0.02f, Red));
        Add("petunjuk", "Petunjuk", "Clue", PrefabCategory.Horror, default,
            P(PartShape.RoundBox, 0, 0.6f, 0, 0.4f, 0.04f, 0.55f, new Vector3(0.95f, 0.9f, 0.7f), rx: 15, emissive: 0.6f));
        Add("meja_ritual", "Meja Ritual (Fiktif)", "Ritual Table (Fictional)", PrefabCategory.Horror, new(0.8f, 0.5f, 0.5f),
            P(PartShape.RoundBox, 0, 0.45f, 0, 1.6f, 0.9f, 1.0f, WoodDark),
            P(PartShape.Disc, 0, 0.92f, 0, 0.9f, 1f, 0.9f, new Vector3(0.6f, 0.1f, 0.1f), emissive: 0.3f),
            P(PartShape.Cylinder, 0.55f, 1.05f, 0.3f, 0.08f, 0.26f, 0.08f, White),
            P(PartShape.Cylinder, -0.55f, 1.05f, -0.3f, 0.08f, 0.26f, 0.08f, White));
        Add("kursi_goyang", "Kursi Goyang", "Rocking Chair", PrefabCategory.Horror, new(0.4f, 0.5f, 0.4f),
            P(PartShape.RoundBox, 0, 0.5f, 0, 0.6f, 0.06f, 0.6f, Wood),
            P(PartShape.RoundBox, 0, 0.95f, -0.3f, 0.6f, 0.9f, 0.06f, Wood, rx: -10),
            P(PartShape.Capsule, -0.28f, 0.1f, 0, 0.06f, 0.06f, 0.9f, WoodDark),
            P(PartShape.Capsule, 0.28f, 0.1f, 0, 0.06f, 0.06f, 0.9f, WoodDark));

        // ---------------- Manasik (Haji & Umrah) ----------------
        // Kaaba at real proportions: 11.7 m door wall (local X, door on +Z), 10.1 m side wall, 13.1 m tall.
        // The Hajar Aswad sits at the local (-X, +Z) corner; the Hijr Ismail side is local +X.
        var kiswah = new Vector3(0.045f, 0.045f, 0.05f);
        var gold = new Vector3(0.80f, 0.63f, 0.26f);
        var marble = new Vector3(0.93f, 0.92f, 0.89f);
        Add("kabah", "Ka'bah", "Kaaba", PrefabCategory.Building, new(5.85f, 6.6f, 5.05f),
            P(PartShape.RoundBox, 0, 0.22f, 0, 12.7f, 0.44f, 11.1f, marble, rough: 0.35f),
            P(PartShape.Box, 0, 6.75f, 0, 11.7f, 12.7f, 10.1f, kiswah, rough: 0.9f),
            P(PartShape.Box, 0, 9.2f, 0, 11.78f, 0.95f, 10.18f, gold, emissive: 0.05f, rough: 0.35f),
            P(PartShape.Box, 0, 7.9f, 0, 11.76f, 0.12f, 10.16f, gold * 0.85f, rough: 0.4f),
            P(PartShape.Box, 0, 13.2f, 0, 11.74f, 0.2f, 10.14f, kiswah * 1.4f),
            P(PartShape.Box, -3.3f, 4.1f, 5.07f, 2.6f, 4.6f, 0.06f, kiswah * 2.2f, rough: 0.8f),
            P(PartShape.RoundBox, -3.3f, 3.75f, 5.1f, 1.9f, 3.1f, 0.12f, gold, emissive: 0.08f, rough: 0.3f),
            P(PartShape.Sphere, -5.86f, 1.5f, 5.06f, 0.6f, 0.75f, 0.6f, new Vector3(0.82f, 0.82f, 0.84f), rough: 0.2f),
            P(PartShape.Sphere, -5.95f, 1.5f, 5.15f, 0.3f, 0.38f, 0.3f, new Vector3(0.1f, 0.05f, 0.05f), rough: 0.3f),
            P(PartShape.Box, 6.7f, 12.9f, 0, 1.8f, 0.22f, 0.3f, gold, rough: 0.3f));
        Add("maqam_ibrahim", "Maqam Ibrahim", "Station of Ibrahim", PrefabCategory.Building, new(0.75f, 1.3f, 0.75f),
            P(PartShape.Cylinder, 0, 0.18f, 0, 1.7f, 0.36f, 1.7f, marble, rough: 0.35f),
            P(PartShape.Cylinder, 0, 1.15f, 0, 1.05f, 1.6f, 1.05f, new Vector3(0.62f, 0.74f, 0.78f), rough: 0.08f),
            P(PartShape.Cylinder, 0, 0.75f, 0, 0.55f, 0.6f, 0.55f, new Vector3(0.75f, 0.68f, 0.52f)),
            P(PartShape.Cylinder, 0, 1.15f, 0, 1.2f, 0.12f, 1.2f, gold, rough: 0.3f),
            P(PartShape.Sphere, 0, 2.05f, 0, 1.2f, 0.75f, 1.2f, gold, emissive: 0.05f, rough: 0.3f),
            P(PartShape.Cone, 0, 2.65f, 0, 0.12f, 0.5f, 0.12f, gold, rough: 0.3f));
        Add("tiang_masjid", "Tiang Masjid", "Mosque Column", PrefabCategory.Building, new(0.45f, 4.3f, 0.45f),
            P(PartShape.RoundBox, 0, 0.3f, 0, 1.1f, 0.6f, 1.1f, marble * 0.92f, rough: 0.4f),
            P(PartShape.Cylinder, 0, 4.3f, 0, 0.72f, 7.6f, 0.72f, new Vector3(0.90f, 0.87f, 0.80f), rough: 0.35f),
            P(PartShape.RoundBox, 0, 8.3f, 0, 1.15f, 0.5f, 1.15f, gold * 0.9f, rough: 0.4f));
        s_list[^1] = new PrefabDef { Id = s_list[^1].Id, NameId = s_list[^1].NameId, NameEn = s_list[^1].NameEn, Category = s_list[^1].Category, Parts = s_list[^1].Parts, Collider = s_list[^1].Collider, CircleCollider = true };
        Add("menara", "Menara Masjid", "Minaret", PrefabCategory.Building, new(3.2f, 10, 3.2f),
            P(PartShape.RoundBox, 0, 12, 0, 6.5f, 24, 6.5f, new Vector3(0.88f, 0.86f, 0.80f)),
            P(PartShape.Disc, 0, 24.3f, 0, 8, 1, 8, marble),
            P(PartShape.Cylinder, 0, 46, 0, 4.6f, 44, 4.6f, new Vector3(0.90f, 0.88f, 0.82f)),
            P(PartShape.Disc, 0, 68.3f, 0, 6.5f, 1, 6.5f, marble),
            P(PartShape.Cylinder, 0, 80, 0, 3.4f, 23, 3.4f, new Vector3(0.92f, 0.90f, 0.85f)),
            P(PartShape.Cone, 0, 95, 0, 3.6f, 7, 3.6f, new Vector3(0.75f, 0.73f, 0.68f)),
            P(PartShape.Cone, 0, 100.5f, 0, 0.5f, 4, 0.5f, gold, emissive: 0.15f, rough: 0.3f));
        Add("bukit_safa", "Bukit Shafa/Marwah", "Safa/Marwah Hill", PrefabCategory.Building, new(3.2f, 1.6f, 3.2f),
            P(PartShape.Sphere, 0, 0.6f, 0, 9, 3.8f, 7, new Vector3(0.52f, 0.43f, 0.35f), rough: 0.95f),
            P(PartShape.Sphere, 1.2f, 1.4f, -0.8f, 5, 3.6f, 4.4f, new Vector3(0.58f, 0.48f, 0.38f), rough: 0.95f),
            P(PartShape.Sphere, -2, 0.5f, 1.4f, 3.6f, 2, 3, new Vector3(0.47f, 0.39f, 0.32f), rough: 0.95f),
            P(PartShape.RoundBox, 0, 0.5f, 4.4f, 9, 1, 0.12f, new Vector3(0.7f, 0.82f, 0.86f), rough: 0.1f));
        s_list[^1] = new PrefabDef { Id = s_list[^1].Id, NameId = s_list[^1].NameId, NameEn = s_list[^1].NameEn, Category = s_list[^1].Category, Parts = s_list[^1].Parts, Collider = s_list[^1].Collider, CircleCollider = true };
        var greenLight = new Vector3(0.15f, 0.95f, 0.35f);
        Add("lampu_hijau", "Lampu Hijau (Mil Akhdar)", "Green Lights (Mil Akhdar)", PrefabCategory.Light, default,
            P(PartShape.Cylinder, -7, 4.5f, 0, 0.6f, 9, 0.6f, marble),
            P(PartShape.Cylinder, 7, 4.5f, 0, 0.6f, 9, 0.6f, marble),
            P(PartShape.RoundBox, -7, 7.6f, 0, 0.75f, 1.4f, 0.75f, greenLight, emissive: 2.2f, rough: 0.3f),
            P(PartShape.RoundBox, 7, 7.6f, 0, 0.75f, 1.4f, 0.75f, greenLight, emissive: 2.2f, rough: 0.3f),
            P(PartShape.RoundBox, 0, 9.4f, 0, 15, 0.3f, 0.4f, greenLight, emissive: 1.6f, rough: 0.3f));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = greenLight, Radius = 12, Intensity = 1.1f, Offset = new(0, 8, 0) });
        Add("dispenser_zamzam", "Air Zamzam", "Zamzam Water", PrefabCategory.Prop, new(0.4f, 0.6f, 0.4f),
            P(PartShape.RoundBox, 0, 0.45f, 0, 0.8f, 0.9f, 0.6f, new Vector3(0.75f, 0.68f, 0.55f)),
            P(PartShape.Cylinder, 0, 1.25f, 0, 0.6f, 0.75f, 0.6f, new Vector3(0.94f, 0.93f, 0.9f), rough: 0.3f),
            P(PartShape.Cylinder, 0, 1.66f, 0, 0.62f, 0.08f, 0.62f, new Vector3(0.2f, 0.45f, 0.75f)),
            P(PartShape.RoundBox, 0, 1.05f, 0.31f, 0.1f, 0.1f, 0.12f, Metal),
            P(PartShape.Cylinder, 0.28f, 0.98f, 0.18f, 0.12f, 0.16f, 0.12f, new Vector3(0.95f, 0.95f, 0.95f)));
        Add("tenda_arafah", "Tenda Arafah", "Arafah Tent", PrefabCategory.Building, new(4.1f, 1.6f, 3.1f),
            P(PartShape.RoundBox, 0, 1.3f, 0, 8.2f, 2.6f, 6.2f, new Vector3(0.96f, 0.96f, 0.93f), rough: 0.9f),
            P(PartShape.Prism, 0, 3.2f, 0, 8.6f, 1.3f, 6.6f, new Vector3(0.98f, 0.98f, 0.96f), rough: 0.9f),
            P(PartShape.RoundBox, 0, 1.1f, 3.12f, 2.2f, 2.2f, 0.05f, new Vector3(0.25f, 0.45f, 0.35f)));
        Add("tenda_mina", "Tenda Mina", "Mina Tent", PrefabCategory.Building, new(3.1f, 1.6f, 3.1f),
            P(PartShape.RoundBox, 0, 1.2f, 0, 6.2f, 2.4f, 6.2f, new Vector3(0.97f, 0.97f, 0.95f), rough: 0.85f),
            P(PartShape.Cone, 0, 3.3f, 0, 6.6f, 1.9f, 6.6f, new Vector3(0.99f, 0.99f, 0.97f), rough: 0.8f),
            P(PartShape.Cylinder, 0, 4.35f, 0, 0.12f, 0.6f, 0.12f, Metal),
            P(PartShape.RoundBox, 0, 1.0f, 3.12f, 1.8f, 2.0f, 0.05f, new Vector3(0.2f, 0.4f, 0.6f)));
        Add("kipas_misting", "Kipas Pengabut", "Misting Fan", PrefabCategory.Prop, new(0.2f, 2.3f, 0.2f),
            P(PartShape.Cylinder, 0, 2.3f, 0, 0.18f, 4.6f, 0.18f, Metal),
            P(PartShape.Cylinder, 0, 4.4f, 0.2f, 1.1f, 0.32f, 1.1f, new Vector3(0.88f, 0.9f, 0.92f), rx: 90),
            P(PartShape.Sphere, 0, 4.4f, 0.4f, 0.25f, 0.25f, 0.12f, Metal),
            P(PartShape.Cone, 0, 4.4f, 1.4f, 1.6f, 1.8f, 1.6f, new Vector3(0.85f, 0.93f, 1.0f), rx: 90, emissive: 0.25f, rough: 0.1f));
        Add("jamrah", "Jamrah", "Jamrah Pillar", PrefabCategory.Building, new(13.5f, 6, 1.2f),
            P(PartShape.RoundBox, 0, 0.55f, 0, 30, 1.1f, 7, new Vector3(0.78f, 0.76f, 0.72f)),
            P(PartShape.RoundBox, 0, 1.1f, 0, 28.6f, 0.1f, 5.6f, new Vector3(0.45f, 0.43f, 0.4f), rough: 0.95f),
            P(PartShape.RoundBox, 0, 7, 0, 26, 12, 1.8f, new Vector3(0.62f, 0.6f, 0.57f), rough: 0.9f),
            P(PartShape.RoundBox, 0, 13.2f, 0, 26.4f, 0.4f, 2.2f, new Vector3(0.82f, 0.8f, 0.75f)));
        Add("kerikil", "Kerikil", "Pebbles", PrefabCategory.Gameplay, default,
            P(PartShape.Sphere, 0, 0.05f, 0, 0.13f, 0.09f, 0.11f, new Vector3(0.45f, 0.42f, 0.38f), rough: 0.95f),
            P(PartShape.Sphere, 0.1f, 0.04f, 0.05f, 0.1f, 0.08f, 0.1f, new Vector3(0.55f, 0.5f, 0.44f), rough: 0.95f),
            P(PartShape.Sphere, -0.06f, 0.04f, 0.09f, 0.09f, 0.07f, 0.08f, new Vector3(0.38f, 0.36f, 0.33f), rough: 0.95f),
            P(PartShape.Disc, 0, 0.01f, 0, 0.7f, 1, 0.7f, new Vector3(1f, 0.85f, 0.4f), emissive: 0.6f));
        Add("bendera_rombongan", "Bendera Rombongan", "Group Flag", PrefabCategory.Prop, default,
            P(PartShape.Cylinder, 0, 1.6f, 0, 0.06f, 3.2f, 0.06f, Metal),
            P(PartShape.RoundBox, 0.48f, 2.8f, 0, 0.9f, 0.6f, 0.03f, new Vector3(0.12f, 0.55f, 0.32f)),
            P(PartShape.Disc, 0.48f, 2.8f, 0.02f, 0.3f, 1, 0.3f, Yellow, rx: 90));
        Add("papan_info", "Papan Informasi", "Information Board", PrefabCategory.Prop, new(0.9f, 1, 0.1f),
            P(PartShape.Cylinder, -0.8f, 0.8f, 0, 0.08f, 1.6f, 0.08f, Metal),
            P(PartShape.Cylinder, 0.8f, 0.8f, 0, 0.08f, 1.6f, 0.08f, Metal),
            P(PartShape.RoundBox, 0, 1.75f, 0, 1.9f, 1.1f, 0.08f, new Vector3(0.1f, 0.42f, 0.36f)),
            P(PartShape.RoundBox, 0, 1.75f, 0.05f, 1.6f, 0.8f, 0.02f, new Vector3(0.94f, 0.92f, 0.85f), emissive: 0.15f));
        Add("tugu_miqat", "Tugu Miqat", "Miqat Marker", PrefabCategory.Prop, new(1.2f, 1.6f, 0.4f),
            P(PartShape.RoundBox, 0, 0.3f, 0, 3, 0.6f, 1.2f, Stone),
            P(PartShape.RoundBox, 0, 2, 0, 2.2f, 2.8f, 0.5f, marble),
            P(PartShape.RoundBox, 0, 2.2f, 0.26f, 1.7f, 1.2f, 0.04f, new Vector3(0.12f, 0.45f, 0.3f)));
        Add("tempat_wudhu", "Tempat Wudhu", "Ablution Taps", PrefabCategory.Prop, new(2.1f, 0.5f, 0.35f),
            P(PartShape.RoundBox, 0, 0.45f, 0, 4.2f, 0.9f, 0.7f, marble),
            P(PartShape.RoundBox, 0, 1.0f, -0.3f, 4.2f, 0.25f, 0.12f, Metal),
            P(PartShape.Cylinder, -1.4f, 0.98f, -0.15f, 0.06f, 0.2f, 0.06f, Metal),
            P(PartShape.Cylinder, 0, 0.98f, -0.15f, 0.06f, 0.2f, 0.06f, Metal),
            P(PartShape.Cylinder, 1.4f, 0.98f, -0.15f, 0.06f, 0.2f, 0.06f, Metal));
        Add("tikar", "Tikar/Sajadah", "Prayer Mat", PrefabCategory.Prop, default,
            P(PartShape.RoundBox, 0, 0.02f, 0, 1.2f, 0.04f, 2.2f, new Vector3(0.55f, 0.16f, 0.18f), rough: 0.95f),
            P(PartShape.RoundBox, 0, 0.045f, -0.7f, 0.9f, 0.01f, 0.5f, new Vector3(0.85f, 0.7f, 0.35f), rough: 0.95f));
        Add("bus_jamaah", "Bus Jamaah", "Pilgrim Bus", PrefabCategory.Vehicle, new(1.35f, 1.6f, 5.6f),
            P(PartShape.RoundBox, 0, 1.9f, 0, 2.6f, 2.9f, 11.4f, new Vector3(0.95f, 0.95f, 0.93f), rough: 0.4f),
            P(PartShape.RoundBox, 0, 2.3f, 0, 2.66f, 0.9f, 10.2f, Glass, rough: 0.15f),
            P(PartShape.RoundBox, 0, 1.2f, 0, 2.66f, 0.35f, 11.2f, new Vector3(0.1f, 0.5f, 0.35f)),
            P(PartShape.RoundBox, 0, 2.2f, 5.71f, 2.3f, 1.4f, 0.05f, Glass, rough: 0.15f),
            P(PartShape.Cylinder, 1.25f, 0.5f, 3.8f, 1, 0.35f, 1, Dark, rz: 90),
            P(PartShape.Cylinder, -1.25f, 0.5f, 3.8f, 1, 0.35f, 1, Dark, rz: 90),
            P(PartShape.Cylinder, 1.25f, 0.5f, -3.6f, 1, 0.35f, 1, Dark, rz: 90),
            P(PartShape.Cylinder, -1.25f, 0.5f, -3.6f, 1, 0.35f, 1, Dark, rz: 90));
        Add("kios_cukur", "Kios Cukur", "Barber Booth", PrefabCategory.Building, new(1.6f, 1.3f, 1.3f),
            P(PartShape.RoundBox, 0, 1.25f, 0, 3.2f, 2.5f, 2.6f, new Vector3(0.9f, 0.88f, 0.82f)),
            P(PartShape.RoundBox, 0, 2.65f, 0.2f, 3.6f, 0.2f, 3.2f, new Vector3(0.12f, 0.5f, 0.42f)),
            P(PartShape.RoundBox, 0, 1.2f, 1.31f, 1.4f, 2.1f, 0.05f, Glass, rough: 0.15f),
            P(PartShape.Cylinder, 1.5f, 1.4f, 1.35f, 0.16f, 1.2f, 0.16f, Red, emissive: 0.3f));
        Add("penanda_ritual", "Penanda Tujuan", "Rite Marker", PrefabCategory.Marker, default,
            P(PartShape.Disc, 0, 0.04f, 0, 3.2f, 1, 3.2f, new Vector3(1f, 0.82f, 0.35f), emissive: 1.2f),
            P(PartShape.Cylinder, 0, 1.6f, 0, 0.12f, 3.2f, 0.12f, new Vector3(1f, 0.85f, 0.4f), emissive: 1.5f));
        Add("riwaq_haram", "Riwaq Utsmani", "Ottoman Colonnade", PrefabCategory.Building, default,
            P(PartShape.RoundBox, 0, 4.5f, 0, 8f, 9f, 4.8f, marble));
        Add("menara_jam", "Menara Jam Makkah", "Makkah Clock Tower", PrefabCategory.Building, default,
            P(PartShape.RoundBox, 0, 110, 0, 46, 220, 44, marble));
        Add("masjid_miqat", "Masjid Miqat Bir Ali", "Bir Ali Miqat Mosque", PrefabCategory.Building, new(18f, 9f, 7f),
            P(PartShape.RoundBox, 0, 4.5f, 0, 38f, 9f, 14f, marble));
        Add("tugu_jabal_rahmah", "Tugu Jabal Rahmah", "Jabal Rahmah Pillar", PrefabCategory.Building, new(2.5f, 6f, 2.5f),
            P(PartShape.RoundBox, 0, 3f, 0, 1.3f, 6f, 1.3f, White));
        Add("pohon_kurma", "Pohon Kurma", "Date Palm", PrefabCategory.Nature, new(0.35f, 4, 0.35f),
            P(PartShape.Cylinder, 0, 3f, 0, 0.6f, 6f, 0.6f, Wood));
        Add("pohon_nimba", "Pohon Mimba", "Neem Tree", PrefabCategory.Nature, new(0.35f, 3.5f, 0.35f),
            P(PartShape.Cylinder, 0, 1.5f, 0, 0.5f, 3f, 0.5f, Wood),
            P(PartShape.Sphere, 0, 3.8f, 0, 3.6f, 2.5f, 3.6f, Leaf));
        Add("batu_gurun", "Batu Gurun", "Desert Granite Rock", PrefabCategory.Prop, new(1.2f, 0.9f, 1.0f),
            P(PartShape.Sphere, 0, 0.5f, 0, 2.6f, 1.4f, 2.0f, Stone, rough: 0.95f));
        Add("lampu_menara", "Menara Lampu Sorot", "Floodlight Mast", PrefabCategory.Light, new(0.55f, 6f, 0.55f),
            P(PartShape.Cylinder, 0, 6f, 0, 0.3f, 12f, 0.3f, Metal));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = Warm, Radius = 30, Intensity = 1.65f, Offset = new(0, 11.4f, 0) });

        // ---------------- M13 Six Built-in Games (Landmarks, Props, Flora, Racing Vehicle) ----------------
        var celestial = new Vector3(0.55f, 0.94f, 0.98f);
        Add("candi_tua", "Candi Tua Nusantara", "Ancient Nusantara Temple", PrefabCategory.Building, default,
            P(PartShape.RoundBox, -3.6f, 3.6f, 0, 3.2f, 7.2f, 3.4f, Stone),
            P(PartShape.RoundBox, 3.6f, 3.6f, 0, 3.2f, 7.2f, 3.4f, Stone));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = new(1.0f, 0.62f, 0.24f), Radius = 14, Intensity = 1.35f, Offset = new(0, 2.8f, 3.2f), Flicker = 0.25f });
        Add("istana_langit", "Istana Langit", "Sky Palace", PrefabCategory.Building, new(5.4f, 6f, 5.4f),
            P(PartShape.RoundBox, 0, 1.2f, 0, 11.6f, 2.4f, 11.6f, marble),
            P(PartShape.Prism, 0, 6.2f, 0, 11f, 5.6f, 11f, Teal));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = new(0.85f, 0.94f, 1.0f), Radius = 18, Intensity = 1.25f, Offset = new(0, 10.6f, 0) });
        Add("gerbang_angin", "Gerbang Angin", "Wind Gate", PrefabCategory.Building, default,
            P(PartShape.RoundBox, -4.0f, 3.4f, 0, 1.6f, 6.8f, 1.8f, marble),
            P(PartShape.RoundBox, 4.0f, 3.4f, 0, 1.6f, 6.8f, 1.8f, marble),
            P(PartShape.RoundBox, 0, 7.2f, 0, 10.6f, 1.2f, 1.6f, Teal));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = celestial, Radius = 16, Intensity = 1.45f, Offset = new(0, 6.8f, 0) });
        Add("menara_angin", "Menara Angin", "Wind Tower", PrefabCategory.Building, new(1.6f, 4.8f, 1.6f),
            P(PartShape.Cylinder, 0, 4.2f, 0, 2.4f, 8.4f, 2.4f, Stone),
            P(PartShape.Sphere, 0, 8.6f, 0, 1.4f, 1.4f, 1.4f, celestial, emissive: 1.5f));
        s_list[^1] = WithLight(new PrefabDef { Id = s_list[^1].Id, NameId = s_list[^1].NameId, NameEn = s_list[^1].NameEn, Category = s_list[^1].Category, Parts = s_list[^1].Parts, Collider = s_list[^1].Collider, CircleCollider = true },
            new PointLight { Color = celestial, Radius = 15, Intensity = 1.3f, Offset = new(0, 8.2f, 0) });
        Add("pondok_rimba", "Pondok Rimba", "Rainforest Shelter", PrefabCategory.Building, new(2.6f, 2.6f, 2.2f),
            P(PartShape.RoundBox, 0, 1.8f, 0, 4.8f, 2.4f, 4.0f, Wood),
            P(PartShape.Prism, 0, 3.8f, 0, 5.6f, 2.2f, 4.8f, WoodDark));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = Warm, Radius = 10, Intensity = 1.1f, Offset = new(0, 2.5f, 2.2f), Flicker = 0.15f });
        Add("gua_kapur", "Gua Kapur", "Limestone Cave", PrefabCategory.Building, new(4.8f, 4.2f, 3.6f),
            P(PartShape.Sphere, 0, 3.4f, 0, 11.4f, 7.6f, 8.4f, Stone, rough: 0.92f));
        Add("halte_angkot", "Halte Angkot", "Angkot Shelter", PrefabCategory.Building, new(2.4f, 1.7f, 1.1f),
            P(PartShape.RoundBox, 0, 1.4f, -0.8f, 4.8f, 2.6f, 0.2f, Blue),
            P(PartShape.RoundBox, 0, 2.85f, 0, 5.2f, 0.25f, 2.2f, Yellow));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = Warm, Radius = 10, Intensity = 1.1f, Offset = new(0, 2.6f, 0.4f) });
        Add("gerbang_balap", "Gerbang Balap", "Racing Start Gantry", PrefabCategory.Building, default,
            P(PartShape.RoundBox, -5.8f, 3.2f, 0, 0.8f, 6.4f, 0.8f, Red),
            P(PartShape.RoundBox, 5.8f, 3.2f, 0, 0.8f, 6.4f, 0.8f, Red),
            P(PartShape.RoundBox, 0, 5.8f, 0, 12.6f, 1.1f, 0.8f, White));
        Add("tambang_batu", "Tambang Batu", "Stone Quarry", PrefabCategory.Building, new(2.6f, 2.5f, 2.3f),
            P(PartShape.RoundBox, 0, 1.1f, 0, 5.4f, 2.2f, 4.6f, Stone),
            P(PartShape.Cylinder, 0, 3.4f, 0, 0.25f, 4.6f, 0.25f, WoodDark));
        Add("pondok_penebang", "Pondok Penebang", "Woodcutter Lodge", PrefabCategory.Building, new(2.7f, 2.2f, 2.1f),
            P(PartShape.RoundBox, 0, 1.4f, 0, 5.2f, 2.6f, 4.0f, Wood),
            P(PartShape.Prism, 0, 3.3f, 0, 6.0f, 1.5f, 4.8f, Terracotta));
        Add("api_unggun", "Api Unggun", "Survival Campfire", PrefabCategory.Light, new(0.75f, 0.8f, 0.75f),
            P(PartShape.Cylinder, 0, 0.1f, 0, 1.4f, 0.2f, 1.4f, Stone),
            P(PartShape.Cone, 0, 0.55f, 0, 0.55f, 0.9f, 0.55f, new Vector3(1f, 0.55f, 0.14f), emissive: 2.2f));
        s_list[^1] = WithLight(new PrefabDef { Id = s_list[^1].Id, NameId = s_list[^1].NameId, NameEn = s_list[^1].NameEn, Category = s_list[^1].Category, Parts = s_list[^1].Parts, Collider = s_list[^1].Collider, CircleCollider = true },
            new PointLight { Color = new(1.0f, 0.58f, 0.20f), Radius = 11, Intensity = 1.5f, Offset = new(0, 0.95f, 0), Flicker = 0.45f });
        Add("kayu_tumbang", "Kayu Tumbang", "Fallen Log", PrefabCategory.Prop, new(1.4f, 0.5f, 0.45f),
            P(PartShape.Cylinder, 0, 0.25f, 0, 0.45f, 3.0f, 0.45f, WoodDark, rz: 90));
        Add("wajan_gorengan", "Wajan Gorengan", "Fritter Stall", PrefabCategory.Building, new(1.0f, 1.3f, 0.65f),
            P(PartShape.RoundBox, 0, 0.5f, 0, 1.9f, 1.0f, 0.9f, Wood),
            P(PartShape.Cylinder, 0.4f, 1.2f, 0, 0.8f, 0.3f, 0.8f, Dark),
            P(PartShape.Cone, 0, 2.4f, 0, 2.8f, 0.5f, 2.8f, Red));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = new(1.0f, 0.68f, 0.25f), Radius = 7, Intensity = 1.0f, Offset = new(0.35f, 1.25f, 0), Flicker = 0.25f });
        Add("pecahan_pusaka", "Pecahan Pusaka", "Heirloom Keris Shard", PrefabCategory.Gameplay, default,
            P(PartShape.Cylinder, 0, 0.45f, 0, 0.8f, 0.9f, 0.8f, Stone),
            P(PartShape.Cone, 0, 1.35f, 0, 0.2f, 0.8f, 0.2f, Yellow, emissive: 1.4f));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = new(1.0f, 0.85f, 0.35f), Radius = 9, Intensity = 1.35f, Offset = new(0, 1.3f, 0), Flicker = 0.2f });
        Add("lampu_pasar_malam", "Lampu Pasar Malam", "Night Market Lights", PrefabCategory.Light, default,
            P(PartShape.Cylinder, -4.5f, 2.2f, 0, 0.12f, 4.4f, 0.12f, Bamboo),
            P(PartShape.Cylinder, 4.5f, 2.2f, 0, 0.12f, 4.4f, 0.12f, Bamboo),
            P(PartShape.Sphere, 0, 3.6f, 0, 0.3f, 0.3f, 0.3f, Warm, emissive: 2.2f));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = new(1.0f, 0.82f, 0.52f), Radius = 16, Intensity = 1.55f, Offset = new(0, 3.8f, 0) });
        Add("lapak_pasar_malam", "Lapak Pasar Malam", "Night Market Stall", PrefabCategory.Building, new(1.7f, 1.5f, 1.1f),
            P(PartShape.RoundBox, 0, 0.5f, 0.35f, 3.2f, 1.0f, 1.0f, Blue),
            P(PartShape.RoundBox, 0, 2.7f, 0, 3.8f, 0.2f, 2.6f, Yellow));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = Warm, Radius = 10, Intensity = 1.25f, Offset = new(0, 2.35f, 0.2f) });
        Add("patung_silat", "Patung Latihan Silat", "Silat Training Dummy", PrefabCategory.Prop, new(0.45f, 1.0f, 0.45f),
            P(PartShape.Cylinder, 0, 1.0f, 0, 0.3f, 1.9f, 0.3f, Wood));
        s_list[^1] = new PrefabDef { Id = s_list[^1].Id, NameId = s_list[^1].NameId, NameEn = s_list[^1].NameEn, Category = s_list[^1].Category, Parts = s_list[^1].Parts, Collider = s_list[^1].Collider, CircleCollider = true };
        Add("pembatas_balap", "Pembatas Ban Balap", "Racing Tire Barrier", PrefabCategory.Prop, new(1.1f, 0.45f, 0.4f),
            P(PartShape.RoundBox, 0, 0.3f, 0, 2.2f, 0.6f, 0.7f, Red));
        Add("lahan_bangun", "Lahan Bangun", "Construction Plot", PrefabCategory.Prop, default,
            P(PartShape.RoundBox, 0, 0.6f, 0, 0.9f, 1.2f, 0.7f, Wood));
        Add("pakis_hutan", "Pakis Hutan", "Rainforest Fern", PrefabCategory.Nature, default,
            P(PartShape.Sphere, 0, 0.4f, 0, 1.7f, 0.8f, 1.7f, Leaf));
        Add("angkot_balap", "Angkot Balap", "Racing Angkot", PrefabCategory.Vehicle, new(1.0f, 1.2f, 2.3f),
            P(PartShape.RoundBox, 0, 1.05f, 0, 1.9f, 1.4f, 4.4f, White),
            P(PartShape.RoundBox, 0, 1.45f, 0.3f, 1.94f, 0.5f, 3.4f, Dark));
        Add("rumput_liar", "Rumput & Bunga Liar", "Wild Grass & Flowers", PrefabCategory.Nature, default,
            P(PartShape.Sphere, 0, 0.25f, 0, 1.1f, 0.5f, 1.1f, Leaf));
        Add("bunga_kampung", "Pot Bunga Kertas", "Bougainvillea Planter", PrefabCategory.Nature, new(0.42f, 0.7f, 0.42f),
            P(PartShape.Cylinder, 0, 0.24f, 0, 0.7f, 0.48f, 0.7f, Terracotta),
            P(PartShape.Sphere, 0, 0.95f, 0, 1.2f, 1.0f, 1.2f, Red));
        Add("pulau_awan", "Pulau Awan Melayang", "Floating Cloud Islet", PrefabCategory.Nature, default,
            P(PartShape.Cone, 0, -1.6f, 0, 4.4f, 3.8f, 4.4f, Stone, rx: 180),
            P(PartShape.Sphere, 0, 0.3f, 0, 5.2f, 1.2f, 5.2f, Leaf));
        Add("lentera_candi", "Lentera Batu Candi", "Temple Stone Lantern", PrefabCategory.Light, new(0.4f, 1.3f, 0.4f),
            P(PartShape.RoundBox, 0, 0.9f, 0, 0.65f, 1.8f, 0.65f, Stone),
            P(PartShape.Sphere, 0, 1.7f, 0, 0.28f, 0.35f, 0.28f, Warm, emissive: 2.2f));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = new(1.0f, 0.66f, 0.24f), Radius = 12, Intensity = 1.45f, Offset = new(0, 1.8f, 0), Flicker = 0.28f });
        Add("lentera_langit", "Pilar Kristal Langit", "Celestial Crystal Pillar", PrefabCategory.Light, new(0.35f, 1.4f, 0.35f),
            P(PartShape.Cylinder, 0, 1.1f, 0, 0.42f, 2.2f, 0.42f, marble),
            P(PartShape.Sphere, 0, 2.55f, 0, 0.36f, 0.56f, 0.36f, celestial, emissive: 2.0f));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = celestial, Radius = 13, Intensity = 1.3f, Offset = new(0, 2.6f, 0) });
        Add("dermaga_kayu", "Dermaga & Perahu", "Wooden Pier & Boat", PrefabCategory.Building, default,
            P(PartShape.RoundBox, 0, 0.6f, 0, 2.6f, 0.16f, 7.2f, Wood),
            P(PartShape.RoundBox, 2.65f, 0.25f, 1.2f, 1.4f, 0.55f, 4.2f, Blue));
        s_list[^1] = WithLight(s_list[^1], new PointLight { Color = Warm, Radius = 11, Intensity = 1.25f, Offset = new(-0.72f, 2.7f, 3.55f), Flicker = 0.15f });

        // ---------------- Markers / characters ----------------
        s_list.Add(new PrefabDef
        {
            Id = "spawn_player", NameId = "Titik Muncul Pemain", NameEn = "Player Spawn", Category = PrefabCategory.Marker, EditorOnly = true,
            Parts = [P(PartShape.Disc, 0, 0.03f, 0, 1.4f, 1, 1.4f, new Vector3(0.2f, 0.9f, 0.5f), emissive: 1), P(PartShape.Cone, 0, 1.2f, 0, 0.4f, 0.6f, 0.4f, new Vector3(0.2f, 0.9f, 0.5f), rx: 180, emissive: 1)],
        });
        s_list.Add(new PrefabDef
        {
            Id = "npc", NameId = "Karakter NPC", NameEn = "NPC Character", Category = PrefabCategory.Character, IsCharacterSpawn = true,
            Parts = [P(PartShape.Capsule, 0, 0.9f, 0, 0.7f, 1.8f, 0.7f, new Vector3(0.9f, 0.6f, 0.3f))],
        });
        s_list.Add(new PrefabDef
        {
            Id = "ai_bot", NameId = "Pemain AI", NameEn = "AI Player", Category = PrefabCategory.Character, IsCharacterSpawn = true,
            Parts = [P(PartShape.Capsule, 0, 0.9f, 0, 0.7f, 1.8f, 0.7f, new Vector3(0.3f, 0.6f, 0.9f))],
        });

        var idx = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < s_list.Count; i++) idx[s_list[i].Id] = i;
        s_index = idx.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static PrefabDef WithLight(PrefabDef d, PointLight light) => new()
    {
        Id = d.Id, NameId = d.NameId, NameEn = d.NameEn, Category = d.Category, Parts = d.Parts, Collider = d.Collider,
        CircleCollider = d.CircleCollider, Light = light, IsCharacterSpawn = d.IsCharacterSpawn, EditorOnly = d.EditorOnly,
    };
}
