using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Akamsi.Core;
using Akamsi.Engine.Geo;

namespace Akamsi.Geo;

/// <summary>What to bake for one site.</summary>
public sealed record GeoSite(string Id, string Name, double Lat, double Lon, float HalfExtent)
{
    /// <summary>Buildings whose name matches are not extruded; their outline is kept as an area (the game models them by hand).</summary>
    public string? HandModeledPattern { get; init; }
    /// <summary>Area kind for hand-modeled outlines (e.g. "haram_floor"); inner rings become "{kind}_courtyard".</summary>
    public string HandModeledKind { get; init; } = "landmark_floor";
}

/// <summary>
/// Fetches OpenStreetMap features with the Overpass API and converts them into <see cref="GeoData"/> (local meters).
/// Real brands and shops are never imported as content: POIs are limited to gates, religious, civic and health
/// facilities, and pharmacies/hotels are kept without their commercial names.
/// </summary>
public static class OsmImport
{
    public static readonly string[] OverpassMirrors =
    [
        "https://overpass-api.de/api/interpreter",
        "https://overpass.private.coffee/api/interpreter",
        "https://overpass.kumi.systems/api/interpreter",
    ];

    public static string BuildQuery(GeoData g)
    {
        var (n, w) = g.Unproject(-g.HalfExtent, -g.HalfExtent);
        var (s, e) = g.Unproject(g.HalfExtent, g.HalfExtent);
        string bbox = string.Create(CultureInfo.InvariantCulture, $"{s:0.000000},{w:0.000000},{n:0.000000},{e:0.000000}");
        return $"""
            [out:json][timeout:180];
            (
              way["building"]({bbox}); relation["building"]({bbox});
              way["highway"]({bbox});
              way["natural"~"^(water|wood|scrub|sand|bare_rock|scree|heath|grassland)$"]({bbox}); relation["natural"="water"]({bbox});
              way["waterway"]({bbox});
              way["landuse"~"^(grass|forest|meadow|religious|recreation_ground)$"]({bbox});
              way["leisure"~"^(park|garden|pitch)$"]({bbox});
              way["amenity"~"^(parking|place_of_worship)$"]({bbox}); relation["amenity"="place_of_worship"]({bbox});
              way["place"="square"]({bbox}); way["area:highway"]({bbox});
              node["name"]({bbox});
              node["natural"="tree"]({bbox});
              node["man_made"~"^(minaret|tower)$"]({bbox}); way["man_made"="minaret"]({bbox});
            );
            out body geom qt;
            """;
    }

    public static async Task<string> FetchOverpassAsync(string query, Action<string>? log = null, CancellationToken ct = default)
    {
        for (int round = 0; round < 3; round++)
            foreach (string url in OverpassMirrors)
            {
                try
                {
                    using var resp = await GeoHttp.SendAsync(() => new HttpRequestMessage(HttpMethod.Post, url)
                    {
                        Content = new FormUrlEncodedContent([KeyValuePair.Create("data", query)]),
                    }, attempts: 2, ct: ct);
                    string body = await resp.Content.ReadAsStringAsync(ct);
                    if (resp.IsSuccessStatusCode && body.TrimStart().StartsWith('{')) return body;
                    log?.Invoke($"overpass {new Uri(url).Host}: {(int)resp.StatusCode}");
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
                {
                    log?.Invoke($"overpass {new Uri(url).Host}: {ex.GetType().Name}");
                }
                await Task.Delay(TimeSpan.FromSeconds(5 * (round + 1)), ct);
            }
        throw new InvalidOperationException("All Overpass mirrors failed. Try again later.");
    }

    // ------------------------------------------------------------------ conversion
    public static void Apply(GeoData g, GeoSite site, string overpassJson)
    {
        using var doc = JsonDocument.Parse(overpassJson);
        var handRx = site.HandModeledPattern is { } pat ? new Regex(pat, RegexOptions.IgnoreCase) : null;
        float keep = g.HalfExtent + 40;
        foreach (var el in doc.RootElement.GetProperty("elements").EnumerateArray())
        {
            string type = el.GetProperty("type").GetString()!;
            var tags = Tags(el);
            if (type == "node") { AddNode(g, el, tags, keep); continue; }

            List<float[]> outers, inners;
            if (type == "way")
            {
                var ring = Points(g, el.TryGetProperty("geometry", out var geom) ? geom : default);
                if (ring.Length < 4) continue;
                bool closed = ring.Length >= 8 && MathF.Abs(ring[0] - ring[^2]) < 0.01f && MathF.Abs(ring[1] - ring[^1]) < 0.01f;
                if (tags.ContainsKey("highway") && !(tags.GetValueOrDefault("area") == "yes" && closed)) { AddLine(g, tags, ring, keep); continue; }
                if (tags.ContainsKey("waterway")) { AddLine(g, tags, ring, keep, water: true); continue; }
                if (!closed) continue;
                outers = [Simplify(Open(ring), 0.4f)];
                inners = [];
            }
            else
            {
                (outers, inners) = AssembleMultipolygon(g, el);
                if (outers.Count == 0) continue;
            }

            string? name = tags.GetValueOrDefault("name:en") ?? tags.GetValueOrDefault("name");
            bool hand = handRx is not null && name is not null && handRx.IsMatch(name);
            foreach (var outer in outers)
            {
                if (outer.Length < 6) continue;
                var c = GeoGeometry.Centroid(outer);
                if (MathF.Abs(c.X) > keep || MathF.Abs(c.Y) > keep) continue;
                var holes = inners.Where(h => h.Length >= 6 && Terrain(h, outer)).ToList();
                if (hand)
                {
                    g.Areas.Add(new GeoArea { Kind = site.HandModeledKind, Name = name, Ring = outer });
                    foreach (var h in holes) g.Areas.Add(new GeoArea { Kind = site.HandModeledKind + "_courtyard", Name = name, Ring = h });
                    continue;
                }
                if (tags.ContainsKey("building")) { AddBuilding(g, tags, outer, holes); continue; }
                string? area = AreaKind(tags);
                if (area is not null) g.Areas.Add(new GeoArea { Kind = area, Name = Safe(tags) ? name : null, Ring = outer });
            }
        }
        // Keep big areas first so small ones paint on top.
        g.Areas.Sort((a, b) => MathF.Abs(GeoGeometry.SignedArea(b.Ring)).CompareTo(MathF.Abs(GeoGeometry.SignedArea(a.Ring))));
    }

    private static bool Terrain(float[] hole, float[] outer) =>
        Akamsi.Engine.World.Terrain.PointInRing(outer, hole[0], hole[1]);

    private static Dictionary<string, string> Tags(JsonElement el)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        if (el.TryGetProperty("tags", out var t))
            foreach (var p in t.EnumerateObject()) d[p.Name] = p.Value.GetString() ?? "";
        return d;
    }

    private static float[] Points(GeoData g, JsonElement geom)
    {
        if (geom.ValueKind != JsonValueKind.Array) return [];
        var list = new List<float>(geom.GetArrayLength() * 2);
        foreach (var p in geom.EnumerateArray())
        {
            if (p.ValueKind != JsonValueKind.Object) continue;
            var v = g.Project(p.GetProperty("lat").GetDouble(), p.GetProperty("lon").GetDouble());
            list.Add(MathF.Round(v.X, 2)); list.Add(MathF.Round(v.Y, 2));
        }
        return [.. list];
    }

    private static float[] Open(float[] ring) => ring.Length >= 4 && ring[0] == ring[^2] && ring[1] == ring[^1] ? ring[..^2] : ring;

    /// <summary>Joins member ways into closed rings (OSM multipolygons often split rings across ways).</summary>
    private static (List<float[]> Outers, List<float[]> Inners) AssembleMultipolygon(GeoData g, JsonElement rel)
    {
        var outerParts = new List<List<Vector2>>();
        var innerParts = new List<List<Vector2>>();
        if (!rel.TryGetProperty("members", out var members)) return ([], []);
        foreach (var m in members.EnumerateArray())
        {
            if (m.GetProperty("type").GetString() != "way" || !m.TryGetProperty("geometry", out var geom)) continue;
            var pts = Points(g, geom);
            var v = new List<Vector2>();
            for (int i = 0; i + 1 < pts.Length; i += 2) v.Add(new Vector2(pts[i], pts[i + 1]));
            if (v.Count < 2) continue;
            (m.TryGetProperty("role", out var r) && r.GetString() == "inner" ? innerParts : outerParts).Add(v);
        }
        return (Stitch(outerParts), Stitch(innerParts));
    }

    private static List<float[]> Stitch(List<List<Vector2>> parts)
    {
        var rings = new List<float[]>();
        var pool = parts.ToList();
        while (pool.Count > 0)
        {
            var ring = pool[0];
            pool.RemoveAt(0);
            bool grew = true;
            while (grew && Vector2.Distance(ring[0], ring[^1]) > 0.05f)
            {
                grew = false;
                for (int i = 0; i < pool.Count; i++)
                {
                    var p = pool[i];
                    if (Vector2.Distance(ring[^1], p[0]) < 0.05f) { ring.AddRange(p.Skip(1)); }
                    else if (Vector2.Distance(ring[^1], p[^1]) < 0.05f) { p.Reverse(); ring.AddRange(p.Skip(1)); }
                    else if (Vector2.Distance(ring[0], p[^1]) < 0.05f) { ring.InsertRange(0, p.Take(p.Count - 1)); }
                    else if (Vector2.Distance(ring[0], p[0]) < 0.05f) { p.Reverse(); ring.InsertRange(0, p.Take(p.Count - 1)); }
                    else continue;
                    pool.RemoveAt(i);
                    grew = true;
                    break;
                }
            }
            if (ring.Count >= 4 && Vector2.Distance(ring[0], ring[^1]) <= 0.05f)
                rings.Add(Simplify(Open([.. ring.SelectMany(p => new[] { p.X, p.Y })]), 0.4f));
        }
        return rings;
    }

    // ------------------------------------------------------------------ buildings
    private static void AddBuilding(GeoData g, Dictionary<string, string> tags, float[] outer, List<float[]> holes)
    {
        string kind = tags["building"];
        if (kind is "no" or "construction" or "ruins") return;
        if (MathF.Abs(GeoGeometry.SignedArea(outer)) < 6) return;
        if (tags.GetValueOrDefault("amenity") == "place_of_worship") kind = "mosque";
        float height = ParseMeters(tags.GetValueOrDefault("height"))
            ?? (ParseFloat(tags.GetValueOrDefault("building:levels")) is { } lv ? lv * 3.3f + 1.5f : DefaultHeight(kind));
        float min = ParseMeters(tags.GetValueOrDefault("min_height"))
            ?? (ParseFloat(tags.GetValueOrDefault("building:min_level")) is { } ml ? ml * 3.3f : 0);
        // Sanity: complex outlines sometimes carry the height of their tallest tower (e.g. a 35 000 m² podium tagged 601 m).
        // Only true landmarks exceed 300 m, and those are modeled by hand; keep podiums low and towers plausible.
        float footprint = MathF.Abs(GeoGeometry.SignedArea(outer));
        if (height > 300) height = footprint > 8000 ? 50 : 240;
        bool roof = kind is "roof" or "canopy" || tags.GetValueOrDefault("layer") is "1" or "2" && kind == "bridge";
        if (roof && min < 0.5f) min = MathF.Max(3.5f, height - 1);
        // Names only for civic/religious buildings: never hotel, mall or brand names.
        string? name = Safe(tags) && kind is "mosque" or "religious" or "public" or "government" or "hospital" or "train_station" or "transportation"
            ? tags.GetValueOrDefault("name:en") ?? tags.GetValueOrDefault("name") : null;
        g.Buildings.Add(new GeoBuilding
        {
            Name = name, Kind = kind, Ring = outer, Holes = holes.Count > 0 ? holes : null,
            Height = Math.Clamp(height, 2.5f, 650), MinHeight = Math.Clamp(min, 0, 600), Solid = !roof && min < 2.5f,
        });
    }

    private static float DefaultHeight(string kind) => kind switch
    {
        "house" or "residential" or "detached" or "hut" => 7,
        "apartments" => 21, "hotel" => 36, "commercial" or "retail" => 12, "mosque" or "religious" => 14,
        "tent" => 3.2f, "roof" or "canopy" => 6, "garage" or "shed" => 3.5f, "hospital" => 18, "train_station" or "transportation" => 14,
        "industrial" or "warehouse" => 9, _ => 10,
    };

    private static float? ParseMeters(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var m = Regex.Match(s, @"[-+]?\d+(\.\d+)?");
        return m.Success && float.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : null;
    }

    private static float? ParseFloat(string? s) => ParseMeters(s);

    // ------------------------------------------------------------------ lines and areas
    private static void AddLine(GeoData g, Dictionary<string, string> tags, float[] pts, float keep, bool water = false)
    {
        if (tags.GetValueOrDefault("tunnel") is "yes" or "building_passage" || tags.GetValueOrDefault("bridge") == "yes") return;
        if (tags.GetValueOrDefault("layer") is { } layer && layer.StartsWith('-')) return;
        string hw = tags.GetValueOrDefault("highway") ?? "";
        (string kind, float width) = water ? ("water", 4f) : hw switch
        {
            "motorway" or "trunk" => ("asphalt", 22f),
            "primary" or "primary_link" or "trunk_link" or "motorway_link" => ("asphalt", 16f),
            "secondary" or "secondary_link" => ("asphalt", 12f),
            "tertiary" or "tertiary_link" => ("asphalt", 10f),
            "residential" or "unclassified" or "living_street" or "service" or "road" => ("asphalt", 7f),
            "pedestrian" => ("plaza", 10f),
            "footway" or "path" or "steps" or "corridor" => ("plaza", 3.5f),
            "track" => ("dirt", 4f),
            _ => ("", 0f),
        };
        if (kind.Length == 0) return;
        bool any = false;
        for (int i = 0; i + 1 < pts.Length; i += 2) if (MathF.Abs(pts[i]) < keep && MathF.Abs(pts[i + 1]) < keep) { any = true; break; }
        if (!any) return;
        g.Lines.Add(new GeoLine { Kind = kind, Width = width, Points = Simplify(pts, 0.6f, closed: false), Name = Safe(tags) ? tags.GetValueOrDefault("name:en") : null });
    }

    private static string? AreaKind(Dictionary<string, string> t)
    {
        if (t.GetValueOrDefault("natural") == "water" || t.ContainsKey("water")) return "water";
        if (t.GetValueOrDefault("natural") is "sand") return "sand";
        if (t.GetValueOrDefault("natural") is "bare_rock" or "scree") return "rock";
        if (t.GetValueOrDefault("natural") is "wood" or "scrub" or "heath" or "grassland" || t.GetValueOrDefault("landuse") is "grass" or "forest" or "meadow" or "recreation_ground"
            || t.GetValueOrDefault("leisure") is "park" or "garden" or "pitch") return "grass";
        if (t.GetValueOrDefault("amenity") == "parking") return "parking";
        if (t.GetValueOrDefault("place") == "square" || t.ContainsKey("area:highway") || (t.GetValueOrDefault("highway") == "pedestrian" && t.GetValueOrDefault("area") == "yes")) return "plaza";
        if (t.GetValueOrDefault("amenity") == "place_of_worship") return "plaza";
        return null;
    }

    // ------------------------------------------------------------------ points of interest
    private static readonly HashSet<string> CommercialAmenities = ["fast_food", "restaurant", "cafe", "bank", "atm", "ice_cream", "bureau_de_change", "marketplace", "fuel", "car_rental"];

    /// <summary>No brands, shops or commercial venues are imported as named content.</summary>
    private static bool Safe(Dictionary<string, string> t) =>
        !t.ContainsKey("brand") && !t.ContainsKey("brand:wikidata") && !t.ContainsKey("shop") && !t.ContainsKey("cuisine") && !t.ContainsKey("operator:wikidata")
        && !CommercialAmenities.Contains(t.GetValueOrDefault("amenity") ?? "") && t.GetValueOrDefault("tourism") is not ("hotel" or "hostel" or "guest_house" or "apartment");

    private static void AddNode(GeoData g, JsonElement el, Dictionary<string, string> t, float keep)
    {
        var p = g.Project(el.GetProperty("lat").GetDouble(), el.GetProperty("lon").GetDouble());
        if (MathF.Abs(p.X) > keep || MathF.Abs(p.Y) > keep) return;
        if (t.GetValueOrDefault("natural") == "tree") { g.Pois.Add(new GeoPoi { Name = "", Kind = "tree", X = p.X, Z = p.Y }); return; }
        if (t.GetValueOrDefault("man_made") is "minaret" || t.GetValueOrDefault("tower:type") == "minaret") { g.Pois.Add(new GeoPoi { Name = "Minaret", Kind = "minaret", X = p.X, Z = p.Y }); return; }
        if (!Safe(t)) return;
        string? en = t.GetValueOrDefault("name:en"), local = t.GetValueOrDefault("name");
        string? kind =
            t.ContainsKey("entrance") || t.ContainsKey("door") ? "gate" :
            t.GetValueOrDefault("amenity") switch
            {
                "toilets" => "toilets", "hospital" or "clinic" or "doctors" => "clinic", "pharmacy" => "pharmacy", "police" => "police",
                "water_point" or "drinking_water" or "shower" => "water", "place_of_worship" => "mosque", "luggage_locker" => "locker",
                "library" or "college" => "civic", _ => null,
            } ??
            (t.GetValueOrDefault("tourism") == "information" ? "info" :
             t.ContainsKey("historic") ? "historic" :
             t.GetValueOrDefault("natural") == "peak" ? "peak" :
             t.GetValueOrDefault("railway") is "station" or "stop" || t.GetValueOrDefault("public_transport") == "station" ? "station" :
             t.GetValueOrDefault("highway") == "bus_stop" ? "bus" :
             (en ?? local ?? "").Contains("Lost", StringComparison.OrdinalIgnoreCase) || (en ?? "").Contains("Wheelchair", StringComparison.OrdinalIgnoreCase) || (en ?? "").Contains("Guidance", StringComparison.OrdinalIgnoreCase) ? "service" :
             (en ?? "").Contains("Green Light", StringComparison.OrdinalIgnoreCase) ? "marker" : null);
        if (kind is null) return;
        string name = kind == "pharmacy" ? "Pharmacy" : (en ?? local ?? "");
        if (name.Length == 0) return;
        g.Pois.Add(new GeoPoi { Name = name.Trim(), NameLocal = local != name ? local : null, Kind = kind, X = MathF.Round(p.X, 2), Z = MathF.Round(p.Y, 2) });
    }

    // ------------------------------------------------------------------ simplification
    public static float[] Simplify(float[] pts, float tolerance, bool closed = true)
    {
        int n = pts.Length / 2;
        if (n <= 4) return pts;
        var keep = new bool[n];
        keep[0] = keep[n - 1] = true;
        var stack = new Stack<(int, int)>();
        stack.Push((0, n - 1));
        while (stack.Count > 0)
        {
            var (a, b) = stack.Pop();
            var pa = new Vector2(pts[a * 2], pts[a * 2 + 1]);
            var pb = new Vector2(pts[b * 2], pts[b * 2 + 1]);
            float maxD = 0;
            int idx = -1;
            for (int i = a + 1; i < b; i++)
            {
                var p = new Vector2(pts[i * 2], pts[i * 2 + 1]);
                float d = SegDist(p, pa, pb);
                if (d > maxD) { maxD = d; idx = i; }
            }
            if (idx >= 0 && maxD > tolerance) { keep[idx] = true; stack.Push((a, idx)); stack.Push((idx, b)); }
        }
        var outp = new List<float>();
        for (int i = 0; i < n; i++) if (keep[i]) { outp.Add(pts[i * 2]); outp.Add(pts[i * 2 + 1]); }
        return closed && outp.Count < 6 ? pts : [.. outp];
    }

    private static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t = Math.Clamp(Vector2.Dot(p - a, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0, 1);
        return Vector2.Distance(p, a + ab * t);
    }
}
