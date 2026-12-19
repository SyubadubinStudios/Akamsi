using System.Numerics;
using Akamsi.Engine.Scene;
using Raylib_cs;

namespace Akamsi.Rendering;

/// <summary>
/// CPU-side geometry builder for smooth stylized primitives. Parts of a prefab are merged into one mesh
/// (vertex colors + material data in texcoords: x = emissive, y = roughness), so a whole house is one draw/instance.
/// </summary>
public sealed class MeshBuilder
{
    public readonly List<Vector3> Positions = [];
    public readonly List<Vector3> Normals = [];
    public readonly List<Color> Colors = [];
    public readonly List<Vector2> Material = [];
    public readonly List<int> Indices = [];

    public int VertexCount => Positions.Count;

    private Matrix4x4 _xf = Matrix4x4.Identity;
    private Matrix4x4 _nxf = Matrix4x4.Identity;
    private Color _color = Color.White;
    private Vector2 _mat = new(0, 0.7f);

    public void SetPart(Matrix4x4 transform, Vector3 color, float emissive, float roughness)
    {
        _xf = transform;
        Matrix4x4.Invert(transform, out var inv);
        _nxf = Matrix4x4.Transpose(inv);
        _color = new Color((byte)Math.Clamp(color.X * 255, 0, 255), (byte)Math.Clamp(color.Y * 255, 0, 255), (byte)Math.Clamp(color.Z * 255, 0, 255), (byte)255);
        _mat = new Vector2(emissive, roughness);
    }

    private int V(Vector3 p, Vector3 n)
    {
        Positions.Add(Vector3.Transform(p, _xf));
        Normals.Add(Vector3.Normalize(Vector3.TransformNormal(n, _nxf)));
        Colors.Add(_color);
        Material.Add(_mat);
        return Positions.Count - 1;
    }

    private void Tri(int a, int b, int c) { Indices.Add(a); Indices.Add(b); Indices.Add(c); }

    /// <summary>UV sphere of radius 0.5 (scaled by the part transform into ellipsoids).</summary>
    public void Sphere(int rings = 10, int segments = 14)
    {
        int start = VertexCount;
        for (int r = 0; r <= rings; r++)
        {
            float v = r / (float)rings, phi = v * MathF.PI;
            for (int s = 0; s <= segments; s++)
            {
                float u = s / (float)segments, th = u * MathF.Tau;
                var n = new Vector3(MathF.Sin(phi) * MathF.Cos(th), MathF.Cos(phi), MathF.Sin(phi) * MathF.Sin(th));
                V(n * 0.5f, n);
            }
        }
        for (int r = 0; r < rings; r++)
        for (int s = 0; s < segments; s++)
        {
            int a = start + r * (segments + 1) + s, b = a + segments + 1;
            Tri(a, a + 1, b); Tri(a + 1, b + 1, b);
        }
    }

    /// <summary>Capsule along Y with total height 1 and radius 0.5 in unit space; <paramref name="aspect"/> = height / diameter.</summary>
    public void Capsule(float aspect, int rings = 6, int segments = 14)
    {
        // Build in a space where radius = 0.5/aspectXZ... simpler: radius r = 0.5, half cylinder length h.
        float r = 0.5f;
        float h = MathF.Max(0, aspect - 1f) * 0.5f; // cylinder half-length in "diameter units"
        float total = 2 * (h + r);
        int start = VertexCount;
        int rowCount = 0;
        void Ring(float y, float radius, float ny)
        {
            for (int s = 0; s <= segments; s++)
            {
                float th = s / (float)segments * MathF.Tau;
                var dir = new Vector3(MathF.Cos(th), 0, MathF.Sin(th));
                var n = Vector3.Normalize(dir * MathF.Sqrt(MathF.Max(0, 1 - ny * ny)) + new Vector3(0, ny, 0));
                V(new Vector3(dir.X * radius, y, dir.Z * radius) / total, n);
            }
            rowCount++;
        }
        for (int i = 0; i <= rings; i++) // top hemisphere
        {
            float a = MathF.PI * 0.5f * (1 - i / (float)rings);
            Ring(h + MathF.Sin(a) * r, MathF.Cos(a) * r, MathF.Sin(a));
        }
        for (int i = 0; i <= rings; i++) // bottom hemisphere
        {
            float a = -MathF.PI * 0.5f * (i / (float)rings);
            Ring(-h + MathF.Sin(a) * r, MathF.Cos(a) * r, MathF.Sin(a));
        }
        for (int row = 0; row < rowCount - 1; row++)
        for (int s = 0; s < segments; s++)
        {
            int a = start + row * (segments + 1) + s, b = a + segments + 1;
            Tri(a, b, a + 1); Tri(a + 1, b, b + 1);
        }
    }

    /// <summary>Unit cube with rounded edges (bevel as fraction of the smallest dimension), so nothing reads blocky.</summary>
    public void RoundBox(Vector3 size, float bevel = 0.12f, int steps = 3)
    {
        // Superellipsoid-like: generate a sphere-topology grid per face pushed out to a rounded box surface.
        float b = MathF.Min(MathF.Min(size.X, size.Y), size.Z) * bevel;
        Vector3 half = size * 0.5f;
        Vector3 inner = Vector3.Max(half - new Vector3(b), Vector3.Zero);
        int res = steps * 2 + 2;
        Span<Vector3> faces = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];
        foreach (var f in faces)
        {
            Vector3 u = MathF.Abs(f.Y) > 0.5f ? Vector3.UnitX : Vector3.UnitY;
            Vector3 v = Vector3.Cross(f, u);
            u = Vector3.Cross(v, f);
            int start = VertexCount;
            for (int j = 0; j <= res; j++)
            for (int i = 0; i <= res; i++)
            {
                float s = i / (float)res * 2 - 1, t = j / (float)res * 2 - 1;
                Vector3 cubeP = f + u * s + v * t; // on unit cube [-1,1]
                Vector3 p = cubeP * half;
                Vector3 clamped = Vector3.Clamp(p, -inner, inner);
                Vector3 d = p - clamped;
                Vector3 n = d.LengthSquared() > 1e-8f ? Vector3.Normalize(d) : f;
                Vector3 pos = clamped + n * b;
                // Raw vertices are in object meters; caller's part transform supplies only rotation/translation (scale 1).
                V(pos, n);
            }
            for (int j = 0; j < res; j++)
            for (int i = 0; i < res; i++)
            {
                int a = start + j * (res + 1) + i, c = a + res + 1;
                Tri(a, c, a + 1); Tri(a + 1, c, c + 1);
            }
        }
    }

    public void Cylinder(int segments = 16, bool caps = true, float topScale = 1f)
    {
        int start = VertexCount;
        float slope = (1 - topScale) * 0.5f;
        for (int s = 0; s <= segments; s++)
        {
            float th = s / (float)segments * MathF.Tau;
            var d = new Vector3(MathF.Cos(th), 0, MathF.Sin(th));
            var n = Vector3.Normalize(d + new Vector3(0, slope, 0));
            V(d * 0.5f + new Vector3(0, -0.5f, 0), n);
            V(d * 0.5f * topScale + new Vector3(0, 0.5f, 0), n);
        }
        for (int s = 0; s < segments; s++)
        {
            int a = start + s * 2;
            Tri(a, a + 1, a + 2); Tri(a + 1, a + 3, a + 2);
        }
        if (!caps) return;
        foreach (float y in new[] { 0.5f, -0.5f })
        {
            float sc = y > 0 ? topScale : 1f;
            if (sc <= 0.001f) continue;
            var n = new Vector3(0, MathF.Sign(y), 0);
            int c = V(new Vector3(0, y, 0), n);
            int ring = VertexCount;
            for (int s = 0; s <= segments; s++)
            {
                float th = s / (float)segments * MathF.Tau;
                V(new Vector3(MathF.Cos(th) * 0.5f * sc, y, MathF.Sin(th) * 0.5f * sc), n);
            }
            for (int s = 0; s < segments; s++)
                if (y > 0) Tri(c, ring + s + 1, ring + s); else Tri(c, ring + s, ring + s + 1);
        }
    }

    /// <summary>Triangular roof prism: ridge along X, width X, height Y, depth Z (unit, scaled by transform). Slight eave overhang look via normals.</summary>
    public void Prism()
    {
        Vector3 a = new(-0.5f, -0.5f, -0.5f), b = new(0.5f, -0.5f, -0.5f), c = new(0.5f, -0.5f, 0.5f), d = new(-0.5f, -0.5f, 0.5f);
        Vector3 r0 = new(-0.5f, 0.5f, 0), r1 = new(0.5f, 0.5f, 0);
        void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n)
        {
            int i0 = V(p0, n), i1 = V(p1, n), i2 = V(p2, n), i3 = V(p3, n);
            Tri(i0, i1, i2); Tri(i0, i2, i3);
        }
        Quad(d, c, r1, r0, Vector3.Normalize(new Vector3(0, 0.5f, 1)));   // front slope
        Quad(b, a, r0, r1, Vector3.Normalize(new Vector3(0, 0.5f, -1)));  // back slope
        int t0 = V(a, -Vector3.UnitX), t1 = V(d, -Vector3.UnitX), t2 = V(r0, -Vector3.UnitX); Tri(t0, t1, t2);
        int u0 = V(c, Vector3.UnitX), u1 = V(b, Vector3.UnitX), u2 = V(r1, Vector3.UnitX); Tri(u0, u1, u2);
        Quad(a, b, c, d, -Vector3.UnitY);
    }

    public void Disc(int segments = 24)
    {
        int c = V(Vector3.Zero, Vector3.UnitY);
        int ring = VertexCount;
        for (int s = 0; s <= segments; s++)
        {
            float th = s / (float)segments * MathF.Tau;
            V(new Vector3(MathF.Cos(th) * 0.5f, 0, MathF.Sin(th) * 0.5f), Vector3.UnitY);
        }
        for (int s = 0; s < segments; s++) Tri(c, ring + s + 1, ring + s);
    }

    /// <summary>Appends one prefab part, applying its offset, rotation and size.</summary>
    public void AddPart(in PrefabPart p, int detail = 1)
    {
        var rot = Matrix4x4.CreateFromYawPitchRoll(p.RotationDeg.Y * MathF.PI / 180f, p.RotationDeg.X * MathF.PI / 180f, p.RotationDeg.Z * MathF.PI / 180f);
        var trans = Matrix4x4.CreateTranslation(p.Offset);
        int seg = detail >= 1 ? 16 : 8;
        switch (p.Shape)
        {
            case PartShape.RoundBox:
                SetPart(rot * trans, p.Color, p.Emissive, p.Roughness);
                RoundBox(p.Size, 0.14f, detail >= 1 ? 2 : 1);
                return;
            case PartShape.Box:
                SetPart(rot * trans, p.Color, p.Emissive, p.Roughness);
                RoundBox(p.Size, 0.02f, 1);
                return;
        }
        var scale = Matrix4x4.CreateScale(p.Size);
        SetPart(scale * rot * trans, p.Color, p.Emissive, p.Roughness);
        switch (p.Shape)
        {
            case PartShape.Sphere: Sphere(detail >= 1 ? 10 : 6, seg); break;
            case PartShape.Capsule:
            {
                // Capsule oriented along its largest axis
                float max = MathF.Max(p.Size.X, MathF.Max(p.Size.Y, p.Size.Z));
                float minor = MathF.Min(p.Size.X, MathF.Min(p.Size.Y, p.Size.Z));
                Matrix4x4 orient = p.Size.X == max ? Matrix4x4.CreateRotationZ(MathF.PI / 2) : p.Size.Z == max ? Matrix4x4.CreateRotationX(MathF.PI / 2) : Matrix4x4.Identity;
                Vector3 local = p.Size.X == max ? new Vector3(p.Size.Y, max, p.Size.Z) : p.Size.Z == max ? new Vector3(p.Size.X, max, p.Size.Y) : p.Size;
                SetPart(Matrix4x4.CreateScale(local.X, local.Y, local.Z) * orient * rot * trans, p.Color, p.Emissive, p.Roughness);
                // In unit space the capsule spans total height 1; aspect sets the hemisphere/cylinder ratio.
                CapsuleUnit(max / MathF.Max(minor, 0.01f), seg);
                break;
            }
            case PartShape.Cylinder: Cylinder(seg); break;
            case PartShape.Cone: Cylinder(seg, true, 0f); break;
            case PartShape.Prism: Prism(); break;
            case PartShape.Disc: Disc(seg + 8); break;
        }
    }

    /// <summary>Capsule fitting the unit box [-0.5,0.5]^3 with hemispherical ends proportional to 1/aspect.</summary>
    public void CapsuleUnit(float aspect, int segments = 14, int rings = 5)
    {
        aspect = MathF.Max(aspect, 1f);
        float r = 0.5f / aspect;               // end-cap radius in unit-height space
        float h = 0.5f - r;                     // cylinder half length
        int start = VertexCount;
        int rows = 0;
        void Ring(float y, float ringR, float ny)
        {
            for (int s = 0; s <= segments; s++)
            {
                float th = s / (float)segments * MathF.Tau;
                var dir = new Vector3(MathF.Cos(th), 0, MathF.Sin(th));
                float nr = MathF.Sqrt(MathF.Max(0, 1 - ny * ny));
                // scale XZ back to unit radius (0.5): ringR / r * 0.5
                V(new Vector3(dir.X * ringR / r * 0.5f, y, dir.Z * ringR / r * 0.5f), Vector3.Normalize(new Vector3(dir.X * nr, ny * aspect, dir.Z * nr)));
            }
            rows++;
        }
        for (int i = 0; i <= rings; i++)
        {
            float a = MathF.PI * 0.5f * (1 - i / (float)rings);
            Ring(h + MathF.Sin(a) * r, MathF.Cos(a) * r, MathF.Sin(a));
        }
        for (int i = 0; i <= rings; i++)
        {
            float a = -MathF.PI * 0.5f * (i / (float)rings);
            Ring(-h + MathF.Sin(a) * r, MathF.Cos(a) * r, MathF.Sin(a));
        }
        for (int row = 0; row < rows - 1; row++)
        for (int s = 0; s < segments; s++)
        {
            int a = start + row * (segments + 1) + s, b = a + segments + 1;
            Tri(a, b, a + 1); Tri(a + 1, b, b + 1);
        }
    }

    /// <summary>Uploads to the GPU. Splits nothing: callers keep meshes under 65k vertices (raylib uses 16-bit indices).</summary>
    public unsafe Mesh Upload()
    {
        if (VertexCount > 65535) throw new InvalidOperationException($"Mesh too large ({VertexCount} vertices).");
        FixWinding();
        var mesh = new Mesh(VertexCount, Indices.Count / 3);
        mesh.AllocVertices();
        mesh.AllocNormals();
        mesh.AllocColors();
        mesh.AllocTexCoords();
        mesh.AllocIndices();
        var v = mesh.VerticesAs<Vector3>();
        var n = mesh.NormalsAs<Vector3>();
        var c = mesh.ColorsAs<Color>();
        var t = mesh.TexCoordsAs<Vector2>();
        var idx = mesh.IndicesAs<ushort>();
        for (int i = 0; i < VertexCount; i++) { v[i] = Positions[i]; n[i] = Normals[i]; c[i] = Colors[i]; t[i] = Material[i]; }
        for (int i = 0; i < Indices.Count; i++) idx[i] = (ushort)Indices[i];
        Raylib.UploadMesh(ref mesh, false);
        return mesh;
    }

    /// <summary>
    /// Makes every triangle counter-clockwise (raylib's front face) as seen from the side its vertex normals point to,
    /// so all primitive generators agree regardless of how they emitted indices.
    /// </summary>
    public void FixWinding()
    {
        for (int i = 0; i + 2 < Indices.Count; i += 3)
        {
            int a = Indices[i], b = Indices[i + 1], c = Indices[i + 2];
            var face = Vector3.Cross(Positions[b] - Positions[a], Positions[c] - Positions[a]);
            var avg = Normals[a] + Normals[b] + Normals[c];
            if (Vector3.Dot(face, avg) < 0) { Indices[i + 1] = c; Indices[i + 2] = b; }
        }
    }

    public void Clear()
    {
        Positions.Clear(); Normals.Clear(); Colors.Clear(); Material.Clear(); Indices.Clear();
    }
}
