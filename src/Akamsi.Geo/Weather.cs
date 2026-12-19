using System.Globalization;
using System.Text.Json;

namespace Akamsi.Geo;

public enum WeatherSource : byte { Google, OpenMeteo, Climatology }

public sealed record WeatherNow(
    float TempC, float FeelsLikeC, float HumidityPct, float UvIndex, float WindKmh, float RainMm,
    bool IsDay, string Condition, WeatherSource Source, DateTime FetchedUtc)
{
    public string SourceLabel => Source switch
    {
        WeatherSource.Google => "Google Weather",
        WeatherSource.OpenMeteo => "Open-Meteo",
        _ => "Iklim rata-rata / climate normals",
    };

    /// <summary>Heat stress band used by gameplay and tips (based on apparent temperature).</summary>
    public int HeatLevel => FeelsLikeC switch { >= 46 => 4, >= 41 => 3, >= 36 => 2, >= 31 => 1, _ => 0 };
}

/// <summary>
/// Weather for a site. Live: Google Weather API (with a key), else Open-Meteo (no key). Offline: Makkah climate
/// normals for the scenario's month and hour, so the heat is realistic even without internet.
/// </summary>
public static class Weather
{
    public static async Task<WeatherNow> CurrentAsync(double lat, double lon, CancellationToken ct = default)
    {
        string ll = string.Create(CultureInfo.InvariantCulture, $"location.latitude={lat:0.0000}&location.longitude={lon:0.0000}");
        try
        {
            if (GoogleMapsKey.Value is { } key)
            {
                using var resp = await GeoHttp.Client.GetAsync($"https://weather.googleapis.com/v1/currentConditions:lookup?{ll}&key={Uri.EscapeDataString(key)}", ct);
                if (resp.IsSuccessStatusCode)
                {
                    using var d = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
                    var r = d.RootElement;
                    float F(string a, string b) => r.TryGetProperty(a, out var x) && x.TryGetProperty(b, out var y) && y.ValueKind == JsonValueKind.Number ? (float)y.GetDouble() : 0;
                    float temp = F("temperature", "degrees");
                    float feels = r.TryGetProperty("feelsLikeTemperature", out _) ? F("feelsLikeTemperature", "degrees") : temp;
                    float hum = r.TryGetProperty("relativeHumidity", out var h) ? (float)h.GetDouble() : 0;
                    float uv = r.TryGetProperty("uvIndex", out var u) ? (float)u.GetDouble() : 0;
                    float wind = r.TryGetProperty("wind", out var w) && w.TryGetProperty("speed", out var ws) && ws.TryGetProperty("value", out var wv) ? (float)wv.GetDouble() : 0;
                    float rain = r.TryGetProperty("precipitation", out var p) && p.TryGetProperty("qpf", out var q) && q.TryGetProperty("quantity", out var qq) ? (float)qq.GetDouble() : 0;
                    bool day = !r.TryGetProperty("isDaytime", out var dd) || dd.GetBoolean();
                    string cond = r.TryGetProperty("weatherCondition", out var wc) && wc.TryGetProperty("description", out var de) ? de.GetProperty("text").GetString() ?? "" : "";
                    return new WeatherNow(temp, feels, hum, uv, wind, rain, day, cond, WeatherSource.Google, DateTime.UtcNow);
                }
            }
            string om = string.Create(CultureInfo.InvariantCulture,
                $"https://api.open-meteo.com/v1/forecast?latitude={lat:0.0000}&longitude={lon:0.0000}&current=temperature_2m,apparent_temperature,relative_humidity_2m,precipitation,weather_code,is_day,uv_index,wind_speed_10m");
            using (var resp = await GeoHttp.Client.GetAsync(om, ct))
            {
                if (resp.IsSuccessStatusCode)
                {
                    using var d = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
                    var c = d.RootElement.GetProperty("current");
                    float G(string k) => c.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? (float)v.GetDouble() : 0;
                    int code = (int)G("weather_code");
                    return new WeatherNow(G("temperature_2m"), G("apparent_temperature"), G("relative_humidity_2m"), G("uv_index"), G("wind_speed_10m"), G("precipitation"),
                        G("is_day") > 0, WmoText(code), WeatherSource.OpenMeteo, DateTime.UtcNow);
                }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException) { }
        return Climatology(DateTime.UtcNow.AddHours(3));
    }

    // Makkah normals (°C): mean daily max/min per month.
    private static readonly float[] MaxC = [30.5f, 31.7f, 34.9f, 38.4f, 41.8f, 43.8f, 43.0f, 42.8f, 42.8f, 39.6f, 34.6f, 31.8f];
    private static readonly float[] MinC = [18.8f, 19.1f, 21.1f, 24.3f, 27.8f, 28.9f, 29.1f, 29.5f, 28.7f, 25.1f, 22.7f, 20.2f];
    private static readonly float[] Humidity = [58, 54, 48, 43, 36, 33, 34, 39, 45, 50, 58, 59];

    /// <summary>Offline estimate for a local (UTC+3) time: daily cycle with the low near 05:00 and the peak near 15:00.</summary>
    public static WeatherNow Climatology(DateTime localTime, float inlandBonusC = 0)
    {
        int m = localTime.Month - 1;
        float hour = localTime.Hour + localTime.Minute / 60f;
        float k = hour switch { < 5 => 0.15f * (5 - hour) / 5, <= 15 => 0.5f - 0.5f * MathF.Cos((hour - 5) / 10f * MathF.PI), _ => 1 - (hour - 15) / 14f };
        float temp = MinC[m] + (MaxC[m] - MinC[m]) * Math.Clamp(k, 0, 1) + inlandBonusC;
        float hum = Humidity[m] * (1.25f - 0.5f * k);
        float sun = hour is > 6 and < 18 ? MathF.Sin((hour - 6) / 12 * MathF.PI) : 0;
        float feels = temp + (sun * 3.5f) + MathF.Max(0, (hum - 40) * 0.05f);
        return new WeatherNow(MathF.Round(temp, 1), MathF.Round(feels, 1), MathF.Round(hum), MathF.Round(sun * 12), 10, 0, sun > 0,
            sun > 0 ? "Cerah, terik" : "Cerah", WeatherSource.Climatology, DateTime.UtcNow);
    }

    private static string WmoText(int code) => code switch
    {
        0 => "Clear", 1 or 2 => "Partly cloudy", 3 => "Overcast", 45 or 48 => "Fog", >= 51 and <= 57 => "Drizzle",
        >= 61 and <= 67 => "Rain", >= 80 and <= 82 => "Showers", >= 95 => "Thunderstorm", _ => "—",
    };
}
