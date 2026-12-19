using System.Globalization;
using System.Text;
using System.Text.Json;
using Akamsi.Engine.Geo;

namespace Akamsi.Geo;

/// <summary>
/// Elevation sources. <see cref="SrtmGridAsync"/> bakes a grid from SRTM 30 m (public domain) via OpenTopoData;
/// <see cref="GoogleElevationAsync"/> is a runtime-only lookup (Google Maps Platform content is never stored).
/// </summary>
public static class Elevation
{
    public static async Task SrtmGridAsync(GeoData g, int gridSize, Action<string>? log = null, CancellationToken ct = default)
    {
        int n = Math.Clamp(gridSize, 4, 64);
        var points = new List<(double Lat, double Lon)>(n * n);
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            float wx = -g.HalfExtent + 2 * g.HalfExtent * x / (n - 1);
            float wz = -g.HalfExtent + 2 * g.HalfExtent * z / (n - 1);
            points.Add(g.Unproject(wx, wz));
        }
        var heights = new float[points.Count];
        for (int start = 0; start < points.Count; start += 100)
        {
            var batch = points.Skip(start).Take(100).ToList();
            string locs = string.Join('|', batch.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Lat:0.000000},{p.Lon:0.000000}")));
            using var resp = await GeoHttp.SendAsync(() => new HttpRequestMessage(HttpMethod.Post, "https://api.opentopodata.org/v1/srtm30m")
            {
                Content = new StringContent(JsonSerializer.Serialize(new Dictionary<string, string> { ["locations"] = locs }), Encoding.UTF8, "application/json"),
            }, ct: ct);
            resp.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            int i = start;
            foreach (var r in doc.RootElement.GetProperty("results").EnumerateArray())
                heights[i++] = r.GetProperty("elevation").ValueKind == JsonValueKind.Number ? (float)r.GetProperty("elevation").GetDouble() : float.NaN;
            log?.Invoke($"srtm {Math.Min(start + 100, points.Count)}/{points.Count}");
            await Task.Delay(1100, ct); // OpenTopoData public API: 1 request / second
        }
        // fill gaps, then one light blur (SRTM is a surface model: buildings add noise)
        float mean = heights.Where(h => !float.IsNaN(h)).DefaultIfEmpty(0).Average();
        for (int i = 0; i < heights.Length; i++) if (float.IsNaN(heights[i])) heights[i] = mean;
        var blurred = new float[heights.Length];
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            float sum = 0, w = 0;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int xx = Math.Clamp(x + dx, 0, n - 1), zz = Math.Clamp(z + dz, 0, n - 1);
                float k = dx == 0 && dz == 0 ? 2 : 1;
                sum += heights[zz * n + xx] * k; w += k;
            }
            blurred[z * n + x] = sum / w;
        }
        g.GridSize = n;
        g.BaseElevation = MathF.Round(Sample(blurred, n, 0.5f, 0.5f), 1);
        g.Heights = blurred.Select(h => MathF.Round(h - g.BaseElevation, 2)).ToArray();
    }

    private static float Sample(float[] h, int n, float u, float v)
    {
        float fx = u * (n - 1), fz = v * (n - 1);
        int ix = Math.Min((int)fx, n - 2), iz = Math.Min((int)fz, n - 2);
        float tx = fx - ix, tz = fz - iz;
        float a = h[iz * n + ix] + (h[iz * n + ix + 1] - h[iz * n + ix]) * tx;
        float b = h[(iz + 1) * n + ix] + (h[(iz + 1) * n + ix + 1] - h[(iz + 1) * n + ix]) * tx;
        return a + (b - a) * tz;
    }

    /// <summary>Runtime altitude for the info panel (meters above sea level), or null without a key/network.</summary>
    public static async Task<float?> GoogleElevationAsync(double lat, double lon, CancellationToken ct = default)
    {
        if (GoogleMapsKey.Value is not { } key) return null;
        try
        {
            string url = string.Create(CultureInfo.InvariantCulture, $"https://maps.googleapis.com/maps/api/elevation/json?locations={lat:0.000000},{lon:0.000000}&key={Uri.EscapeDataString(key)}");
            using var resp = await GeoHttp.Client.GetAsync(url, ct);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if (doc.RootElement.GetProperty("status").GetString() != "OK") return null;
            return (float)doc.RootElement.GetProperty("results")[0].GetProperty("elevation").GetDouble();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException) { return null; }
    }
}
