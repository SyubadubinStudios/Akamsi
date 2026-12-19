using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Akamsi.Geo;

public sealed record NearbyPlace(string Name, string Type, string TypeLabel, double Lat, double Lon, float DistanceM);

/// <summary>
/// Google Places API (New) "Nearby Search", runtime only: results live in memory for the session and are shown with
/// "Google Maps" attribution. Only useful, non-commercial categories are requested (mosques, health, toilets,
/// transit, landmarks), so stores, restaurants and hotel brands never appear in the game.
/// </summary>
public static class Places
{
    public static readonly string[] UsefulTypes =
        ["mosque", "hospital", "public_bathroom", "tourist_attraction", "historical_landmark", "transit_station", "bus_station", "train_station", "police", "medical_clinic"];

    public static async Task<IReadOnlyList<NearbyPlace>> NearbyAsync(double lat, double lon, float radiusM, string language = "id", CancellationToken ct = default)
    {
        if (GoogleMapsKey.Value is not { } key) return [];
        var body = new JsonObject
        {
            ["maxResultCount"] = 12,
            ["languageCode"] = language,
            ["includedTypes"] = new JsonArray(UsefulTypes.Select(t => (JsonNode)t).ToArray()),
            ["rankPreference"] = "DISTANCE",
            ["locationRestriction"] = new JsonObject { ["circle"] = new JsonObject { ["center"] = new JsonObject { ["latitude"] = lat, ["longitude"] = lon }, ["radius"] = Math.Clamp(radiusM, 50, 5000) } },
        };
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "https://places.googleapis.com/v1/places:searchNearby")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            req.Headers.Add("X-Goog-Api-Key", key);
            req.Headers.Add("X-Goog-FieldMask", "places.displayName,places.location,places.primaryType,places.primaryTypeDisplayName");
            using var resp = await GeoHttp.Client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode) return [];
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var list = new List<NearbyPlace>();
            if (!doc.RootElement.TryGetProperty("places", out var places)) return list;
            foreach (var p in places.EnumerateArray())
            {
                string name = p.GetProperty("displayName").GetProperty("text").GetString() ?? "";
                string type = p.TryGetProperty("primaryType", out var t) ? t.GetString() ?? "" : "";
                string label = p.TryGetProperty("primaryTypeDisplayName", out var tl) ? tl.GetProperty("text").GetString() ?? type : type;
                double plat = p.GetProperty("location").GetProperty("latitude").GetDouble();
                double plon = p.GetProperty("location").GetProperty("longitude").GetDouble();
                var d = Akamsi.Engine.Geo.GeoData.ProjectAround(lat, lon, plat, plon);
                list.Add(new NearbyPlace(name, type, label, plat, plon, d.Length()));
            }
            return list;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException) { return []; }
    }
}
