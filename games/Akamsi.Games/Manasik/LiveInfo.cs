using System.Numerics;
using Akamsi.Core;
using Akamsi.Engine.Geo;
using Akamsi.Geo;

namespace Akamsi.Games.Manasik;

/// <summary>
/// Live context for a station, fetched in the background when the scene starts: weather, nearby facilities, an
/// overview image and the altitude. Everything is held in memory for the session only (Google Maps Platform content
/// is never written to disk) and shown with its attribution. Offline, the game falls back to climate normals, the
/// baked OpenStreetMap facilities and SRTM altitude, so nothing here is required to play.
/// </summary>
public sealed class LiveInfo
{
    private readonly GeoData? _geo;
    public WeatherNow? Weather { get; private set; }
    public IReadOnlyList<NearbyPlace> Places { get; private set; } = [];
    public MapImage? Map { get; private set; }
    public float? AltitudeM { get; private set; }
    public bool Done { get; private set; }

    public LiveInfo(GeoData? geo) => _geo = geo;

    /// <summary>Starts the background fetch. <paramref name="online"/> false = offline fallbacks only.</summary>
    public void Start(bool online, int mapZoom, float placesRadius)
    {
        if (_geo is null || !online) { Done = true; return; }
        double lat = _geo.OriginLat, lon = _geo.OriginLon;
        string lang = Loc.Current == Language.Indonesian ? "id" : "en";
        _ = Task.Run(async () =>
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            try
            {
                var w = Akamsi.Geo.Weather.CurrentAsync(lat, lon, cts.Token);
                var p = Akamsi.Geo.Places.NearbyAsync(lat, lon, placesRadius, lang, cts.Token);
                var m = MapImagery.FetchAsync(lat, lon, mapZoom, ct: cts.Token);
                var e = Elevation.GoogleElevationAsync(lat, lon, cts.Token);
                Weather = await w;
                Places = await p;
                Map = await m;
                AltitudeM = await e;
            }
            catch (Exception ex) { Log.Warn("Manasik", $"Live info unavailable: {ex.GetType().Name}"); }
            finally { Done = true; }
        });
    }

    /// <summary>Normalized image coordinates (0..1) of a world point on <see cref="Map"/>.</summary>
    public Vector2 WorldToUv(Vector3 world)
    {
        if (Map is not { } m || _geo is null) return default;
        var (lat, lon) = _geo.Unproject(world.X, world.Z);
        var (px, py) = m.ToPixel(lat, lon);
        return new Vector2(px / (m.Width * m.Scale), py / (m.Height * m.Scale));
    }
}
