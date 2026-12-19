using System.Globalization;

namespace Akamsi.Geo;

/// <summary>A single overview image with enough math to place markers on it (Web Mercator).</summary>
public sealed record MapImage(byte[] Png, double CenterLat, double CenterLon, int Zoom, int Width, int Height, int Scale, string Attribution)
{
    /// <summary>Pixel position (in image pixels) of a lat/lon.</summary>
    public (float X, float Y) ToPixel(double lat, double lon)
    {
        double world = 256 * Math.Pow(2, Zoom) * Scale;
        static double MercY(double latDeg) { double s = Math.Sin(latDeg * Math.PI / 180); return 0.5 - Math.Log((1 + s) / (1 - s)) / (4 * Math.PI); }
        double cx = (CenterLon + 180) / 360 * world, cy = MercY(CenterLat) * world;
        double px = (lon + 180) / 360 * world, py = MercY(lat) * world;
        return ((float)(px - cx + Width * Scale / 2.0), (float)(py - cy + Height * Scale / 2.0));
    }
}

/// <summary>
/// Overview map imagery, fetched at runtime only (never cached to disk): Google Static Maps when a Google key is
/// available, otherwise MapTiler's static satellite map when <c>MAPTILER_API_KEY</c> is set. Without either, the
/// game draws its own minimap from the baked OpenStreetMap geometry. (OpenFreeMap serves vector tiles only, so it
/// is not used for imagery here; its data is the same OpenStreetMap data already baked.)
/// </summary>
public static class MapImagery
{
    public static async Task<MapImage?> FetchAsync(double lat, double lon, int zoom, int width = 640, int height = 640, bool satellite = true, CancellationToken ct = default)
    {
        string ll = string.Create(CultureInfo.InvariantCulture, $"{lat:0.000000},{lon:0.000000}");
        try
        {
            if (GoogleMapsKey.Value is { } g)
            {
                string url = $"https://maps.googleapis.com/maps/api/staticmap?center={ll}&zoom={zoom}&size={width}x{height}&scale=2&maptype={(satellite ? "hybrid" : "roadmap")}&key={Uri.EscapeDataString(g)}";
                using var resp = await GeoHttp.Client.GetAsync(url, ct);
                if (resp.IsSuccessStatusCode && resp.Content.Headers.ContentType?.MediaType?.StartsWith("image/") == true)
                    return new MapImage(await resp.Content.ReadAsByteArrayAsync(ct), lat, lon, zoom, width, height, 2, "Google Maps");
            }
            if (Environment.GetEnvironmentVariable("MAPTILER_API_KEY") is { Length: > 0 } mt)
            {
                // MapTiler zoom levels use 512 px tiles: one less than Google's 256 px zoom for the same scale.
                string lonlat = string.Create(CultureInfo.InvariantCulture, $"{lon:0.000000},{lat:0.000000},{zoom - 1}");
                string url = $"https://api.maptiler.com/maps/{(satellite ? "hybrid" : "streets-v2")}/static/{lonlat}/{width}x{height}@2x.png?key={Uri.EscapeDataString(mt)}";
                using var resp = await GeoHttp.Client.GetAsync(url, ct);
                if (resp.IsSuccessStatusCode)
                    return new MapImage(await resp.Content.ReadAsByteArrayAsync(ct), lat, lon, zoom, width, height, 2, "© MapTiler © OpenStreetMap contributors");
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { }
        return null;
    }
}
