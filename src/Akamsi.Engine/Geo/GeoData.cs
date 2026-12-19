using System.Collections.Concurrent;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Akamsi.Core;

namespace Akamsi.Engine.Geo;

/// <summary>
/// Real-world geometry baked for one site: OpenStreetMap features (ODbL) and SRTM elevation (public domain),
/// projected to local meters around <see cref="OriginLat"/>/<see cref="OriginLon"/>.
/// Axes: x = east, z = south (so (east, up, south) stays right-handed and maps are never mirrored).
/// Google Maps Platform content is never stored here; it is fetched at runtime only.
/// </summary>
public sealed class GeoData
{
    public string Site { get; set; } = "";
    public string Name { get; set; } = "";
    public double OriginLat { get; set; }
    public double OriginLon { get; set; }
    /// <summary>Half the side of the square covered, in meters.</summary>
    public float HalfExtent { get; set; }
    /// <summary>Ground elevation (m above sea level) that maps to world Y = 0.</summary>
    public float BaseElevation { get; set; }
    /// <summary>Row-major heights (meters relative to <see cref="BaseElevation"/>), GridSize × GridSize, row 0 = north edge.</summary>
    public int GridSize { get; set; }
    public float[] Heights { get; set; } = [];
    public List<GeoBuilding> Buildings { get; set; } = [];
    public List<GeoArea> Areas { get; set; } = [];
    public List<GeoLine> Lines { get; set; } = [];
    public List<GeoPoi> Pois { get; set; } = [];
    public string Attribution { get; set; } = "© OpenStreetMap contributors (ODbL) · SRTM (NASA/USGS, public domain)";
    public string FetchedUtc { get; set; } = "";

    // ------------------------------------------------------------------ projection
    private const double MetersPerDegLat = 111_132.954;
    private double MetersPerDegLon => 111_412.84 * Math.Cos(OriginLat * Math.PI / 180);

    public Vector2 Project(double lat, double lon) =>
        new((float)((lon - OriginLon) * MetersPerDegLon), (float)(-(lat - OriginLat) * MetersPerDegLat));

    public (double Lat, double Lon) Unproject(float x, float z) =>
        (OriginLat - z / MetersPerDegLat, OriginLon + x / MetersPerDegLon);

    public static Vector2 ProjectAround(double originLat, double originLon, double lat, double lon) =>
        new((float)((lon - originLon) * 111_412.84 * Math.Cos(originLat * Math.PI / 180)), (float)(-(lat - originLat) * MetersPerDegLat));

    /// <summary>Bilinear sample of the baked heights at local XZ (meters).</summary>
    public float HeightAt(float x, float z)
    {
        if (GridSize < 2 || Heights.Length < GridSize * GridSize) return 0;
        float span = HalfExtent * 2;
        float fx = Math.Clamp((x + HalfExtent) / span * (GridSize - 1), 0, GridSize - 1.001f);
        float fz = Math.Clamp((z + HalfExtent) / span * (GridSize - 1), 0, GridSize - 1.001f);
        int ix = (int)fx, iz = (int)fz;
        float tx = fx - ix, tz = fz - iz;
        float h00 = Heights[iz * GridSize + ix], h10 = Heights[iz * GridSize + ix + 1];
        float h01 = Heights[(iz + 1) * GridSize + ix], h11 = Heights[(iz + 1) * GridSize + ix + 1];
        return MathX.Lerp(MathX.Lerp(h00, h10, tx), MathX.Lerp(h01, h11, tx), tz);
    }

    public GeoPoi? FindPoi(string nameContains) =>
        Pois.Find(p => p.Name.Contains(nameContains, StringComparison.OrdinalIgnoreCase));

    // ------------------------------------------------------------------ loading (cached; files are read-only assets)
    private static readonly ConcurrentDictionary<string, GeoData?> s_cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Loads <c>assets/geo/{source}</c> (or an absolute path). Returns null when missing.</summary>
    public static GeoData? Load(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return null;
        return s_cache.GetOrAdd(source, src =>
        {
            string file = src.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? src : src + ".geo.json";
            string path = Path.IsPathRooted(file) ? file : AkamsiPaths.Asset("geo", file);
            if (!File.Exists(path)) { Log.Warn("Geo", $"Geo data not found: {path}"); return null; }
            try
            {
                using var fs = File.OpenRead(path);
                return JsonSerializer.Deserialize(fs, GeoJsonContext.Default.GeoData);
            }
            catch (Exception ex) { Log.Warn("Geo", $"Bad geo data {path}: {ex.Message}"); return null; }
        });
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var fs = File.Create(path);
        JsonSerializer.Serialize(fs, this, GeoJsonContext.Default.GeoData);
    }
}

/// <summary>An extruded footprint. Rings are flat x,z pairs (outer ring counter-clockwise seen from above).</summary>
public sealed class GeoBuilding
{
    public string? Name { get; set; }
    public string Kind { get; set; } = "yes";
    public float[] Ring { get; set; } = [];
    public List<float[]>? Holes { get; set; }
    public float Height { get; set; } = 9;
    public float MinHeight { get; set; }
    /// <summary>Packed 0xRRGGBB facade color (0 = palette by kind).</summary>
    public uint Color { get; set; }
    /// <summary>Solid for collision (false for roofs, canopies, bridges).</summary>
    public bool Solid { get; set; } = true;
}

/// <summary>A painted ground polygon: water, grass, plaza, marble, sand, rock, parking...</summary>
public sealed class GeoArea
{
    public string Kind { get; set; } = "plaza";
    public string? Name { get; set; }
    public float[] Ring { get; set; } = [];
}

/// <summary>A painted line: roads, footways, streams.</summary>
public sealed class GeoLine
{
    public string Kind { get; set; } = "road";
    public string? Name { get; set; }
    public float Width { get; set; } = 6;
    public float[] Points { get; set; } = [];
}

public sealed class GeoPoi
{
    public string Name { get; set; } = "";
    public string? NameLocal { get; set; }
    public string Kind { get; set; } = "";
    public float X { get; set; }
    public float Z { get; set; }
    public Vector3 Position => new(X, 0, Z);
}

[JsonSourceGenerationOptions(WriteIndented = false, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GeoData))]
public partial class GeoJsonContext : JsonSerializerContext;
