using System.Numerics;
using System.Text;
using Akamsi.Core;
using Raylib_cs;

namespace Akamsi.Rendering;

/// <summary>
/// Loads compact binary meshes exported from Blender (<c>.akmesh</c>, format AKM1).
/// Each vertex stores position (Y-up meters), smooth/sharp normal, RGBA color (albedo * baked AO),
/// and material attributes (texcoord.x = emissive, texcoord.y = roughness).
/// Single-mesh upload makes every building/prop directly compatible with GPU instancing.
/// </summary>
public static unsafe class AkMeshLoader
{
    private const uint Magic = 0x314D4B41; // "AKM1" little-endian

    public static bool TryLoad(string path, out Mesh mesh, out float boundingRadius)
    {
        mesh = default;
        boundingRadius = 0.5f;
        if (!File.Exists(path)) return false;

        try
        {
            using var fs = File.OpenRead(path);
            using var br = new BinaryReader(fs, Encoding.ASCII, leaveOpen: false);

            uint magic = br.ReadUInt32();
            if (magic != Magic)
            {
                Log.Warn("Mesh", $"Invalid magic in {path}");
                return false;
            }

            int vertCount = br.ReadInt32();
            int indexCount = br.ReadInt32();
            if (vertCount <= 0 || vertCount > 65535 || indexCount <= 0 || indexCount % 3 != 0)
            {
                Log.Warn("Mesh", $"Invalid counts ({vertCount}v, {indexCount}i) in {path}");
                return false;
            }

            mesh = new Mesh(vertCount, indexCount / 3);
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

            float maxR = 0.5f;
            for (int i = 0; i < vertCount; i++)
            {
                float x = br.ReadSingle(), y = br.ReadSingle(), z = br.ReadSingle();
                var p = new Vector3(x, y, z);
                v[i] = p;
                float len = p.Length();
                if (len > maxR) maxR = len;
            }
            for (int i = 0; i < vertCount; i++)
                n[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < vertCount; i++)
                c[i] = new Color(br.ReadByte(), br.ReadByte(), br.ReadByte(), br.ReadByte());
            for (int i = 0; i < vertCount; i++)
                t[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
            for (int i = 0; i < indexCount; i++)
                idx[i] = br.ReadUInt16();

            Raylib.UploadMesh(ref mesh, false);
            boundingRadius = maxR;
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Mesh", $"Failed to load {path}: {ex.Message}");
            return false;
        }
    }
}
