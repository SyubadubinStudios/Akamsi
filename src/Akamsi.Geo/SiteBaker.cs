using Akamsi.Engine.Geo;

namespace Akamsi.Geo;

/// <summary>Bakes a <see cref="GeoSite"/> into assets/geo/{id}.geo.json from OpenStreetMap + SRTM.</summary>
public static class SiteBaker
{
    public static async Task<GeoData> BakeAsync(GeoSite site, Action<string>? log = null, CancellationToken ct = default)
    {
        var g = new GeoData { Site = site.Id, Name = site.Name, OriginLat = site.Lat, OriginLon = site.Lon, HalfExtent = site.HalfExtent, FetchedUtc = DateTime.UtcNow.ToString("u") };
        log?.Invoke($"[{site.Id}] overpass…");
        string json = await OsmImport.FetchOverpassAsync(OsmImport.BuildQuery(g), log, ct);
        OsmImport.Apply(g, site, json);
        log?.Invoke($"[{site.Id}] {g.Buildings.Count} buildings, {g.Lines.Count} lines, {g.Areas.Count} areas, {g.Pois.Count} POIs");
        int grid = Math.Clamp((int)MathF.Ceiling(site.HalfExtent * 2 / 30f) + 1, 8, 48);
        log?.Invoke($"[{site.Id}] srtm {grid}x{grid}…");
        await Elevation.SrtmGridAsync(g, grid, log, ct);
        return g;
    }
}
