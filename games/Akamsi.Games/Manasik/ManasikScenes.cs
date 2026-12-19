using System.Numerics;
using Akamsi.Core;
using Akamsi.Gameplay;
using Akamsi.Engine.Geo;
using Akamsi.Engine.Scene;

namespace Akamsi.Games.Manasik;

public enum Station : byte { Miqat, Haram, Arafah, Muzdalifah, Mina }

/// <summary>
/// Builds one scene per station on top of the baked real-world data (terrain, roads and buildings from
/// OpenStreetMap + SRTM). Landmarks the rites depend on are placed on their surveyed coordinates,
/// enriched with Blender-sculpted Hejaz architecture, date palms, neem shade trees, and desert rock formations.
/// Runs 100% offline without requiring any external API key.
/// </summary>
public static class ManasikScenes
{
    // ---- Masjidil Haram geometry (local meters, origin = Kaaba center, x = east, z = south) ----
    /// <summary>Kaaba yaw: its door wall (local +Z) faces north-east, as measured from the four corner nodes.</summary>
    public const float KaabaYaw = 2.133f;
    public static readonly Vector2 Safa = new(129.5f, 79.7f);
    public static readonly Vector2 Marwah = new(98.5f, -294.6f);
    public static readonly Vector2 HajarAswad = new(7.3f, 2.2f);
    public static readonly Vector2 MaqamIbrahim = new(13.0f, -10.5f);
    public static readonly Vector2 TawafLine = new(64f, 22f);   // "green light" mark on the courtyard edge
    public const float MilAkhdarFrom = 0.30f, MilAkhdarTo = 0.43f; // fraction of the way Safa→Marwah

    // ---- Mina: the three jamarat walls (from their monument nodes) ----
    public static readonly Vector2 JumrahUla = new(105.7f, 96.4f);
    public static readonly Vector2 JumrahWustha = new(-16.6f, 4.4f);
    public static readonly Vector2 JumrahAqabah = new(-230f, -96.4f);
    public const float JamaratYaw = -0.521f;

    public static string SiteId(Station s) => s switch
    {
        Station.Miqat => ManasikSites.Miqat, Station.Haram => ManasikSites.Haram, Station.Arafah => ManasikSites.Arafah,
        Station.Muzdalifah => ManasikSites.Muzdalifah, _ => ManasikSites.Mina,
    };

    public static Line Title(Station s) => s switch
    {
        Station.Miqat => new("Miqat Dzulhulaifah (Bir Ali)", "Miqat Dhul Hulayfah (Bir Ali)"),
        Station.Haram => new("Masjidil Haram, Makkah", "Masjid al-Haram, Makkah"),
        Station.Arafah => new("Padang Arafah", "Plain of Arafah"),
        Station.Muzdalifah => new("Muzdalifah", "Muzdalifah"),
        _ => new("Mina & Jamarat", "Mina & Jamarat"),
    };

    public static SceneDocument Build(Station station, float timeOfDay)
    {
        var geo = GeoData.Load(SiteId(station));
        float half = geo?.HalfExtent ?? 200;
        float cell = half > 500 ? 3f : half > 400 ? 2.5f : 2f;
        var d = new SceneDocument
        {
            Name = "Manasik · " + Title(station).Id, Author = "Syubadubin Studios", Genre = "Simulation",
            Description = ManasikContent.Disclaimer.Id,
            Environment = { TimeOfDay = timeOfDay, TimeFlows = true, DayLengthMinutes = 40, Sky = SkyPreset.Pagi, FogDensity = 0.0018f },
            Terrain =
            {
                Size = (int)MathF.Ceiling(half * 2 / cell), CellSize = cell, Seed = 1447, HillHeight = 0, FlatRadius = 9999,
                Theme = station == Station.Haram ? "haram" : "gurun", WaterLevel = -400, GeoSource = SiteId(station),
            },
        };
        d.StoryNotes.Add(ManasikContent.Disclaimer.Id);
        d.StoryNotes.Add("Data: © OpenStreetMap contributors (ODbL), SRTM (NASA/USGS). Runs 100% offline.");
        switch (station)
        {
            case Station.Miqat: BuildMiqat(d, geo); break;
            case Station.Haram: BuildHaram(d, geo); break;
            case Station.Arafah: BuildArafah(d, geo); break;
            case Station.Muzdalifah: BuildMuzdalifah(d, geo); break;
            default: BuildMina(d, geo); break;
        }
        if (geo is not null) PlantTrees(d, geo, station == Station.Haram ? 0 : 140);
        return d;
    }

    private static SceneObject Put(SceneDocument d, string prefab, Vector2 p, float yaw = 0, float scale = 1, string? name = null) => d.Put(prefab, p.X, p.Y, yaw, scale, name);

    private static void PlantTrees(SceneDocument d, GeoData g, int max)
    {
        int n = 0;
        foreach (var p in g.Pois)
            if (p.Kind == "tree" && n++ < max)
                d.Put("pohon_kurma", p.X, p.Z, (p.X * 13 + p.Z * 7) % 6.28f, 0.9f + (MathF.Abs(p.X * 3.1f) % 0.4f), "Pohon Kurma");
    }

    // ------------------------------------------------------------------ Miqat Dzulhulaifah (Bir Ali, Madinah)
    private static void BuildMiqat(SceneDocument d, GeoData? g)
    {
        var mosque = g?.Buildings.FirstOrDefault(b => b.Kind == "mosque") is { } mb ? GeoGeometry.Centroid(mb.Ring) : new Vector2(18, 15);
        var parking = g?.Areas.Where(a => a.Kind == "parking").OrderByDescending(a => MathF.Abs(GeoGeometry.SignedArea(a.Ring))).FirstOrDefault() is { } pa
            ? GeoGeometry.Centroid(pa.Ring) : new Vector2(-150, 20);
        var dir = Vector2.Normalize(mosque - parking + new Vector2(1e-3f, 0));
        var side = new Vector2(-dir.Y, dir.X);
        float toMosqueYaw = MathF.Atan2(dir.X, dir.Y);
        float fromMosqueYaw = MathF.Atan2(-dir.X, -dir.Y);

        // Place pilgrim arrival zone closer to the arched Masjid Bir Ali courtyard & palm boulevard so the mosque,
        // ablution pavilions, Miqat monument, date palms, and coaches frame an authentic Madinah arrival vista!
        var plaza = mosque - dir * 58;
        var spawn = plaza - dir * 16;
        d.Terrain.Areas.Add(new TerrainArea { Kind = "marble", Ring = Strip(spawn - dir * 14, mosque + dir * 24, 34), FlattenTo = float.NaN });
        d.Terrain.Areas.Add(new TerrainArea { Kind = "plaza", Ring = Circle(mosque, 68, 20), FlattenTo = float.NaN });

        d.Put("spawn_player", spawn.X, spawn.Y, toMosqueYaw);

        // Sleek Hajj coach buses parked along the arrival apron
        Put(d, "bus_jamaah", spawn - dir * 6 - side * 12, toMosqueYaw, 1, "Bus Rombongan").Prop("place", "bus");
        Put(d, "bus_jamaah", spawn - dir * 9 - side * 18, toMosqueYaw, 1, "Bus Jamaah");
        Put(d, "bus_jamaah", spawn - dir * 2 + side * 16, toMosqueYaw, 1, "Bus Jamaah");

        // Sculpted Masjid Miqat Dzulhulaifah (Bir Ali) arched facade & minaret directly facing the arrival plaza!
        var facadePos = mosque - dir * 32;
        Put(d, "masjid_miqat", facadePos, fromMosqueYaw, 1, "Masjid Dzulhulaifah (Bir Ali)");
        // Secondary courtyard twin minaret on the far side of the mosque
        Put(d, "menara", mosque + dir * 28 - side * 26, 0, 0.42f, "Menara Masjid Bir Ali");

        // Miqat marble monument, ablution & changing pavilions, info board, prayer mats, group flag
        Put(d, "tugu_miqat", spawn + dir * 12 + side * 6.5f, fromMosqueYaw, 1, "Tugu Miqat Dzulhulaifah").Prop("place", "tugu");
        var entrance = mosque - dir * 48;
        Put(d, "tempat_wudhu", entrance + side * 13, fromMosqueYaw, 1, "Kamar Mandi & Ruang Ganti").Prop("place", "ganti");
        Put(d, "tempat_wudhu", entrance + side * 20, fromMosqueYaw, 1, "Tempat Wudhu");
        Put(d, "papan_info", entrance + side * 8.5f - dir * 3, fromMosqueYaw, 1, "Info Miqat").Prop("place", "info");
        Put(d, "dispenser_zamzam", entrance - side * 8, toMosqueYaw, 1, "Air Minum");
        Put(d, "tikar", entrance - side * 4.5f, toMosqueYaw, 1, "Sajadah").Prop("place", "shalat");
        Put(d, "tikar", entrance - side * 6.5f, toMosqueYaw, 1, "Sajadah");
        Put(d, "bendera_rombongan", spawn + side * 4.5f, 0, 1, "Bendera Rombongan").Prop("place", "rombongan");

        // Lush Arabian Date Palm avenue & flanking Bir Ali palm gardens (as seen in satellite imagery!)
        for (int i = 0; i < 6; i++)
        {
            float along = -4 + i * 11.5f;
            Put(d, "pohon_kurma", spawn + dir * along + side * 22, i * 1.1f, 0.95f + (i % 3) * 0.1f, "Pohon Kurma");
            Put(d, "pohon_kurma", spawn + dir * along - side * 22, i * 1.7f + 0.5f, 0.92f + ((i + 1) % 3) * 0.1f, "Pohon Kurma");
        }
        // Extra date palm grove clusters flanking the mosque courtyard
        for (int s = -1; s <= 1; s += 2)
        for (int k = 0; k < 5; k++)
            Put(d, "pohon_kurma", mosque + side * (s * (42 + (k % 2) * 8)) + dir * (-20 + k * 11), k * 1.3f, 1.0f + (k % 2) * 0.12f, "Pohon Kurma");
        Put(d, "pohon_nimba", spawn + dir * 24 - side * 14, 0.4f, 1.05f, "Pohon Mimba");
        Put(d, "pohon_nimba", spawn + dir * 36 - side * 15, 1.9f, 0.95f, "Pohon Mimba");

        // Tall Madinah plaza floodlight poles
        Put(d, "lampu_menara", spawn + dir * 16 + side * 14);
        Put(d, "lampu_menara", spawn + dir * 38 - side * 14);
        Put(d, "lampu_jalan", spawn + dir * 26 + side * 10);
        d.Places("mosque", mosque, "entrance", entrance);
    }

    // ------------------------------------------------------------------ Masjidil Haram, Makkah
    private static void BuildHaram(SceneDocument d, GeoData? g)
    {
        // Exclude solid OSM block of Kaaba/Hijr and generic southern Clock Tower block (replaced by our sculpted menara_jam!)
        d.Terrain.ExcludeRings.Add(Circle(Vector2.Zero, 16, 12));
        d.Terrain.ExcludeRings.Add(Circle(new Vector2(16.5f, 340.4f), 46, 10));

        var mosque = g?.Buildings.FirstOrDefault(b => b.Holes is { Count: > 0 } && b.Kind == "mosque" && b.Ring.Length > 100);
        float[] open = HaramOpenArea(mosque?.Holes?[0]);
        if (mosque is not null)
        {
            var c = GeoGeometry.Centroid(mosque.Ring);
            d.Terrain.ExcludeRings.Add(Circle(c, 3, 6));
            // Flatten the ENTIRE Masjidil Haram footprint first (+ smooth feathered skirt in Terrain.cs!)
            // so SRTM roof radar height NEVER creates spiky terrain wedges inside the courtyard or Sa'i corridor!
            d.Terrain.Areas.Add(new TerrainArea { Kind = "plaza", Ring = mosque.Ring, FlattenTo = 0 });
            d.Terrain.Buildings.Add(new GeoBuilding { Name = mosque.Name, Kind = "mosque", Ring = mosque.Ring, Holes = [open], Height = 24, Color = 0xEFEAE0 });
        }
        else
        {
            var outerBox = OffsetBox(open, 45);
            d.Terrain.Areas.Add(new TerrainArea { Kind = "plaza", Ring = outerBox, FlattenTo = 0 });
            d.Terrain.Buildings.Add(new GeoBuilding { Kind = "mosque", Ring = outerBox, Holes = [open], Height = 24, Color = 0xEFEAE0 });
        }
        // Polished white heat-reflective Makkah marble floor across Mataf, Mas'a & passage
        d.Terrain.Areas.Add(new TerrainArea { Kind = "marble", Ring = open, FlattenTo = 0 });
        d.Terrain.Areas.Add(new TerrainArea { Kind = "marble", Ring = Circle(Vector2.Zero, 34, 32), FlattenTo = 0 });

        // Mas'a: covered marble gallery with central columns, craggy granite Safa & Marwah hills in glass rails
        var masaDir = Vector2.Normalize(Marwah - Safa);
        var masaSide = new Vector2(-masaDir.Y, masaDir.X);
        d.Terrain.Areas.Add(new TerrainArea { Kind = "marble", Ring = Strip(Safa - masaDir * 20, Marwah + masaDir * 20, 22), FlattenTo = 0 });
        d.Terrain.Buildings.Add(new GeoBuilding { Kind = "roof", Ring = Strip(Safa - masaDir * 14, Marwah + masaDir * 12, 13.5f), Height = 12.8f, MinHeight = 11.4f, Solid = false, Color = 0xF0ECE2 });
        d.Terrain.Buildings.Add(new GeoBuilding { Kind = "roof", Ring = [68, -14, 114, -14, 114, 26, 68, 26], Height = 12.8f, MinHeight = 11.4f, Solid = false, Color = 0xF0ECE2 });
        float masaYaw = MathF.Atan2(masaDir.X, masaDir.Y);
        Put(d, "bukit_safa", Safa - masaDir * 4, masaYaw, 1, "Bukit Shafa").Prop("place", "safa");
        Put(d, "bukit_safa", Marwah + masaDir * 4, masaYaw + MathF.PI, 1, "Bukit Marwah").Prop("place", "marwah");
        Put(d, "lampu_hijau", Vector2.Lerp(Safa, Marwah, MilAkhdarFrom), masaYaw, 1, "Lampu Hijau (awal)");
        Put(d, "lampu_hijau", Vector2.Lerp(Safa, Marwah, MilAkhdarTo), masaYaw, 1, "Lampu Hijau (akhir)");
        for (float t = 0.06f; t < 0.95f; t += 0.045f)
        {
            var p = Vector2.Lerp(Safa, Marwah, t);
            Put(d, "tiang_masjid", p + masaSide * 1.2f, 0, 1.28f);
            Put(d, "tiang_masjid", p - masaSide * 1.2f, 0, 1.28f);
            if ((int)(t * 100) % 18 < 5) Put(d, "dispenser_zamzam", p + masaSide * 11.2f, masaYaw - MathF.PI / 2, 1, "Air Zamzam");
        }
        Put(d, "kios_cukur", Marwah + masaDir * 2 + masaSide * 9.5f, masaYaw - MathF.PI / 2, 1, "Kios Cukur (dekat Bab Marwah)").Prop("place", "cukur");
        Put(d, "papan_info", Safa + masaDir * 8 + masaSide * 8, masaYaw - MathF.PI / 2, 1, "Mulai Sa'i di Shafa");
        Put(d, "papan_info", Marwah - masaDir * 6 - masaSide * 9.5f, masaYaw + MathF.PI / 2, 1, "Gerbang Marwah → Terminal Bus").Prop("place", "bus");

        // Ka'bah, Maqam Ibrahim, polished Hijr Ismail marble wall
        d.Put("kabah", 0, 0, KaabaYaw, 1, "Ka'bah").Prop("place", "kabah");
        Put(d, "maqam_ibrahim", MaqamIbrahim, KaabaYaw, 1, "Maqam Ibrahim").Prop("place", "maqam");
        d.Terrain.Buildings.Add(new GeoBuilding { Name = "Hijr Ismail", Kind = "wall", Ring = HijrArc(), Height = 1.32f, Color = 0xF4F1EA });

        // Authentic Ottoman Arched Colonnade (Riwaq Utsmani) with miniature domes encircling the Mataf courtyard!
        if (mosque?.Holes?[0] is { } court)
        {
            var cc = GeoGeometry.Centroid(court);
            int n = court.Length / 2;
            for (int i = 0; i < n; i++)
            {
                var a = new Vector2(court[i * 2], court[i * 2 + 1]);
                var b = new Vector2(court[(i + 1) % n * 2], court[(i + 1) % n * 2 + 1]);
                float edgeLen = Vector2.Distance(a, b);
                int steps = Math.Max(1, (int)MathF.Round(edgeLen / 8.0f));
                var edgeDir = Vector2.Normalize(b - a);
                // Normal pointing inward toward Kaaba/courtyard center
                var n1 = new Vector2(-edgeDir.Y, edgeDir.X);
                var mid = (a + b) * 0.5f;
                var inward = Vector2.Dot(n1, cc - mid) >= 0 ? n1 : -n1;
                float riwaqYaw = MathF.Atan2(inward.X, inward.Y);
                for (int k = 0; k < steps; k++)
                {
                    var p = Vector2.Lerp(a, b, (k + 0.5f) / steps);
                    if (p.X > 58 && p.Y > -16 && p.Y < 28) continue; // keep eastern passage to Mas'a open
                    Put(d, "riwaq_haram", p + inward * 2.8f, riwaqYaw, 1.0f);
                }
            }
        }

        // Zamzam cooler stations around the Mataf edge
        foreach (var z in new[] { new Vector2(52, 8), new Vector2(-40, 52), new Vector2(-55, -30), new Vector2(20, -62), new Vector2(-52, 18) })
            Put(d, "dispenser_zamzam", z, MathF.Atan2(-z.X, -z.Y), 1, "Air Zamzam").Prop("place", "zamzam");

        // 9 Iconic 90m Makkah Grand Mosque Gate Minarets
        foreach (var m in new[] { new Vector2(-28, 152), new Vector2(-48, 150), new Vector2(-205, 40), new Vector2(-200, 62), new Vector2(-168, -88), new Vector2(-150, -104), new Vector2(150, 108), new Vector2(122, -330), new Vector2(160, -40) })
            Put(d, "menara", m, 0, 1, "Menara");

        // Monumental Makkah Clock Tower architectural silhouette on the southern horizon (real footprint ~340m S of Kaaba!)
        Put(d, "menara_jam", new Vector2(16.5f, 340.4f), MathF.PI, 1.0f, "Menara Jam Makkah");

        Put(d, "papan_info", TawafLine + new Vector2(-3, -4), MathF.Atan2(-TawafLine.X, -TawafLine.Y), 1, "Garis Mulai Tawaf (sejajar Hajar Aswad)").Prop("place", "tawaf_start");
        Put(d, "bendera_rombongan", new Vector2(38, 58), 0, 1, "Titik Kumpul Rombongan").Prop("place", "rombongan");
        d.Put("spawn_player", 58, 34, MathF.Atan2(-58, -34));
        d.Places("tawaf_line", TawafLine, "kaaba", Vector2.Zero);
    }

    /// <summary>The courtyard hole merged with a passage and the Mas'a strip (one polygon).</summary>
    private static float[] HaramOpenArea(float[]? court)
    {
        court ??= [58, -65, 42, -90, 38, -71, -8, -80, -70, -39, -79, 5, -58, 38, -38, 69, 6, 78, 45, 52, 56, 70, 68, 26, 64, -20];
        float MasaX(float z) => 130 + (z - 80) * 0.0853f;
        var pts = new List<float>();
        int n = court.Length / 2, east = -1;
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            float dd = Vector2.DistanceSquared(new(court[i * 2], court[i * 2 + 1]), new(68, 26));
            if (dd < best) { best = dd; east = i; }
        }
        for (int i = 0; i < n; i++)
        {
            pts.Add(court[i * 2]); pts.Add(court[i * 2 + 1]);
            if (i != east) continue;
            float[] detour =
            [
                MasaX(26) - 13, 26, MasaX(92) - 13, 92, MasaX(92) + 13, 92,
                MasaX(-305) + 13, -305, MasaX(-305) - 13, -305, MasaX(-14) - 13, -14,
            ];
            pts.AddRange(detour);
        }
        return [.. pts];
    }

    private static float[] HijrArc()
    {
        var ptsOuter = new List<Vector2>();
        var ptsInner = new List<Vector2>();
        for (int i = 0; i <= 16; i++)
        {
            float t = -MathF.PI / 2 + MathF.PI * i / 16;
            ptsOuter.Add(KaabaLocal(5.85f + 8.4f * MathF.Cos(t), 7.3f * MathF.Sin(t)));
            ptsInner.Add(KaabaLocal(5.85f + 7.0f * MathF.Cos(t), 5.9f * MathF.Sin(t)));
        }
        ptsInner.Reverse();
        return [.. ptsOuter.Concat(ptsInner).SelectMany(p => new[] { p.X, p.Y })];
    }

    /// <summary>Kaaba-local (x along the door wall, z out of the door) to world XZ.</summary>
    public static Vector2 KaabaLocal(float lx, float lz)
    {
        float s = MathF.Sin(KaabaYaw), c = MathF.Cos(KaabaYaw);
        return new Vector2(lx * c + lz * s, -lx * s + lz * c);
    }

    // ------------------------------------------------------------------ Padang Arafah & Jabal Rahmah
    private static void BuildArafah(SceneDocument d, GeoData? g)
    {
        var camp = FindFlat(g, new Vector2(-260, 220), 140, 70);
        // Level sandy plaza beneath the Maktab Indonesia tent camp
        d.Terrain.Areas.Add(new TerrainArea { Kind = "sand", Ring = Circle(camp, 58, 16), FlattenTo = float.NaN });
        BuildCamp(d, camp, "tenda_arafah", 6, 5, 11, 9, "Maktab Indonesia");

        var spawn = camp + new Vector2(0, -48);
        d.Put("spawn_player", spawn.X, spawn.Y, 0);
        Put(d, "bus_jamaah", spawn + new Vector2(16, -6), MathF.PI / 2, 1, "Bus Rombongan").Prop("place", "bus");
        Put(d, "bus_jamaah", spawn + new Vector2(22, -13), MathF.PI / 2, 1, "Bus Jamaah");

        // Iconic Jabal Rahmah summit white pillar & rugged Hejaz granite boulders around the rocky hill!
        Vector2 jabalPeak = FindPeak(g, Vector2.Zero, 48);
        Put(d, "tugu_jabal_rahmah", jabalPeak, 0, 1.15f, "Tugu Jabal Rahmah");
        for (int i = 0; i < 16; i++)
        {
            float a = i * 0.42f;
            float r = 12 + (i % 4) * 14f;
            Put(d, "batu_gurun", jabalPeak + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r), a, 1.2f + (i % 3) * 0.55f);
        }

        // Arafah's iconic lush green Neem shade tree avenues (Pohon Mimba, as seen across arafah_sat.jpg!)
        for (int i = 0; i < 12; i++)
        {
            float x = -52 + i * 10f;
            Put(d, "pohon_nimba", camp + new Vector2(x, -36), i * 1.1f, 0.95f + (i % 3) * 0.14f, "Pohon Mimba");
            Put(d, "pohon_nimba", camp + new Vector2(x,  36), i * 1.6f, 0.90f + ((i + 1) % 3) * 0.14f, "Pohon Mimba");
        }
        // Shade trees & palms lining the road from Maktab toward Jabal Rahmah
        for (int i = 1; i <= 7; i++)
        {
            var pt = Vector2.Lerp(spawn, jabalPeak, i / 8f);
            var perp = Vector2.Normalize(new Vector2(-(jabalPeak.Y - spawn.Y), jabalPeak.X - spawn.X));
            Put(d, i % 3 == 0 ? "pohon_kurma" : "pohon_nimba", pt + perp * 14, i * 0.9f, 1.05f);
            Put(d, i % 2 == 0 ? "pohon_nimba" : "pohon_kurma", pt - perp * 14, i * 1.4f, 0.95f);
        }
        // Tall camp floodlight masts
        foreach (var off in new[] { new Vector2(-42, -32), new Vector2(42, -32), new Vector2(-42, 32), new Vector2(42, 32) })
            Put(d, "lampu_menara", camp + off);

        Put(d, "papan_info", new Vector2(0, 46), 0, 1, "Jabal Rahmah").Prop("place", "jabal_info");
        Put(d, "papan_info", camp + new Vector2(-34, -40), MathF.PI, 1, "Batas Arafah");
        d.Places("camp", camp, "jabal", jabalPeak);
    }

    // ------------------------------------------------------------------ Muzdalifah
    private static void BuildMuzdalifah(SceneDocument d, GeoData? g)
    {
        var field = FindFlat(g, new Vector2(120, 90), 160, 60);
        d.Terrain.Areas.Add(new TerrainArea { Kind = "sand", Ring = Circle(field, 52, 16), FlattenTo = float.NaN });
        d.Put("spawn_player", field.X, field.Y - 20, 0);
        Put(d, "bus_jamaah", field + new Vector2(-24, -30), 0, 1, "Bus Rombongan").Prop("place", "bus");
        Put(d, "bus_jamaah", field + new Vector2(-31, -34), 0, 1, "Bus Jamaah");

        // Woven Sajadah prayer mats spread under the open Muzdalifah night sky
        for (int i = 0; i < 20; i++)
        {
            float a = i * 0.83f, r = 5.5f + (i * 7 % 14);
            Put(d, "tikar", field + new Vector2(MathF.Cos(a) * r, MathF.Sin(a) * r), a, 1, i == 0 ? "Tikar Rombongan" : "Tikar").Prop(i == 0 ? "place" : "x", i == 0 ? "tikar" : "-");
        }
        // Authentic tall Muzdalifah Floodlight & PA Masts (from muzdalifah_sv.jpg!)
        for (int x = -2; x <= 2; x++)
        for (int z = -2; z <= 2; z++)
            if ((x + z) % 2 == 0) Put(d, "lampu_menara", field + new Vector2(x * 34, z * 34));

        // Twin tall white minarets on Masjid al-Masy'aril Haram (real center ~(-0.4, 1.2)!)
        Put(d, "menara", new Vector2(-42, -32), 0, 0.55f, "Menara Masjid al-Masy'aril Haram");
        Put(d, "menara", new Vector2( 42, -32), 0, 0.55f, "Menara Masjid al-Masy'aril Haram");

        // Desert Neem shade trees & Hejaz granite boulders framing the Muzdalifah valley
        for (int i = 0; i < 10; i++)
        {
            float a = i * 0.63f;
            Put(d, "pohon_nimba", field + new Vector2(MathF.Cos(a) * 44, MathF.Sin(a) * 44), a, 0.9f + (i % 3) * 0.12f, "Pohon Mimba");
            Put(d, "batu_gurun",  field + new Vector2(MathF.Cos(a + 0.3f) * 58, MathF.Sin(a + 0.3f) * 58), a * 2, 1.0f + (i % 3) * 0.45f);
        }

        Put(d, "dispenser_zamzam", field + new Vector2(12, -16), MathF.PI, 1, "Air Minum");
        Put(d, "bendera_rombongan", field + new Vector2(3, 3), 0, 1, "Bendera Rombongan").Prop("place", "rombongan");
        Put(d, "papan_info", field + new Vector2(-6, -14), 0, 1, "Muzdalifah · Mabit");
        d.Places("field", field);
    }

    // ------------------------------------------------------------------ Mina & Jamarat
    private static void BuildMina(SceneDocument d, GeoData? g)
    {
        Put(d, "jamrah", JumrahUla, JamaratYaw, 1, "Jumrah Ula (Sughra)").Prop("place", "ula");
        Put(d, "jamrah", JumrahWustha, JamaratYaw, 1, "Jumrah Wustha").Prop("place", "wustha");
        Put(d, "jamrah", JumrahAqabah, JamaratYaw, 1, "Jumrah Aqabah (Kubra)").Prop("place", "aqabah");

        foreach (var b in g?.Buildings ?? [])
        {
            if (b.MinHeight > 2 || b.Ring.Length < 6) continue;
            float minX = float.MaxValue, maxX = float.MinValue;
            for (int k = 0; k < b.Ring.Length; k += 2) { minX = MathF.Min(minX, b.Ring[k]); maxX = MathF.Max(maxX, b.Ring[k]); }
            if (maxX - minX > 250) d.Terrain.ExcludeRings.Add(Circle(GeoGeometry.Centroid(b.Ring), 2, 6));
        }

        // Smooth level Jamarat pedestrian concourse
        d.Terrain.Areas.Add(new TerrainArea { Kind = "plaza", Ring = Strip(JumrahAqabah - new Vector2(56, 28), JumrahUla + new Vector2(56, 28), 52), FlattenTo = float.NaN });

        var camp = FindFlat(g, new Vector2(300, 260), 170, 70);
        d.Terrain.Areas.Add(new TerrainArea { Kind = "plaza", Ring = Circle(camp, 54, 16), FlattenTo = float.NaN });
        BuildCamp(d, camp, "tenda_mina", 7, 6, 8.5f, 8.5f, "Tenda Maktab");

        // Second tent-city cluster visible from the Jamarat concourse (iconic Mina sea of white pointed tents!)
        var vistaCamp = new Vector2(-120, -210);
        for (int r = 0; r < 3; r++)
        for (int c = 0; c < 6; c++)
            Put(d, "tenda_mina", vistaCamp + new Vector2(c * 8.8f, r * 8.8f), JamaratYaw, 1f);

        var bridgeDir = Vector2.Normalize(JumrahUla - JumrahAqabah);
        var bridgeSide = new Vector2(-bridgeDir.Y, bridgeDir.X);
        var spawn = JumrahAqabah - bridgeDir * 50 + bridgeSide * 6;
        d.Put("spawn_player", spawn.X, spawn.Y, MathF.Atan2(bridgeDir.X, bridgeDir.Y));
        Put(d, "kios_cukur", JumrahAqabah - bridgeDir * 34 - bridgeSide * 14, MathF.Atan2(bridgeSide.X, bridgeSide.Y), 1, "Kios Cukur").Prop("place", "cukur");
        Put(d, "bus_jamaah", spawn - bridgeDir * 14 + bridgeSide * 10, MathF.Atan2(bridgeDir.X, bridgeDir.Y), 1, "Bus Rombongan").Prop("place", "bus");
        Put(d, "papan_info", JumrahAqabah - bridgeDir * 22, MathF.Atan2(-bridgeDir.X, -bridgeDir.Y), 1, "Arah Jamarat");

        for (int i = 0; i < 8; i++)
        {
            var mp = Vector2.Lerp(JumrahAqabah, JumrahUla, i / 7f);
            Put(d, "kipas_misting", mp + bridgeSide * 18, MathF.Atan2(-bridgeSide.X, -bridgeSide.Y));
            if (i % 2 == 0) Put(d, "lampu_menara", mp - bridgeSide * 22);
        }

        // Rugged Hejaz desert granite outcrops along Mina valley slopes & palm trees near camp
        for (int i = 0; i < 12; i++)
        {
            var rp = Vector2.Lerp(JumrahAqabah, JumrahUla, i / 11f) + bridgeSide * (i % 2 == 0 ? 64 : -64);
            Put(d, "batu_gurun", rp, i * 0.9f, 1.5f + (i % 3) * 0.6f);
        }
        for (int i = 0; i < 6; i++)
            Put(d, "pohon_nimba", camp + new Vector2(-36 + i * 14, -34), i * 1.1f, 0.95f, "Pohon Mimba");
        d.Places("camp", camp);
    }

    private static void BuildCamp(SceneDocument d, Vector2 center, string tent, int cols, int rows, float dx, float dz, string name)
    {
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < cols; c++)
        {
            var p = center + new Vector2((c - (cols - 1) / 2f) * dx, (r - (rows - 1) / 2f) * dz);
            Put(d, tent, p, 0, 1, r == 0 && c == cols / 2 ? name : null).Prop(r == 0 && c == cols / 2 ? "place" : "-", "tenda");
        }
        for (int r = 0; r < rows - 1; r++)
            Put(d, "kipas_misting", center + new Vector2(-cols * dx / 2 - 3, (r - (rows - 2) / 2f) * dz));
        Put(d, "dispenser_zamzam", center + new Vector2(cols * dx / 2 + 3, -dz), -MathF.PI / 2, 1, "Air Minum").Prop("place", "air");
        Put(d, "dispenser_zamzam", center + new Vector2(cols * dx / 2 + 3, dz), -MathF.PI / 2, 1, "Air Minum");
        Put(d, "bendera_rombongan", center + new Vector2(0, -rows * dz / 2 - 4), 0, 1, "Bendera Rombongan").Prop("place", "rombongan");
        Put(d, "tikar", center + new Vector2(0, -rows * dz / 2 - 9), 0, 1, "Tikar Doa").Prop("place", "tikar");
    }

    private static Vector2 FindPeak(GeoData? g, Vector2 around, float radius)
    {
        if (g is null) return around;
        Vector2 best = around;
        float bestH = g.HeightAt(around.X, around.Y);
        for (float r = 6; r <= radius; r += 6)
        for (int a = 0; a < 16; a++)
        {
            var p = around + new Vector2(MathF.Cos(a * MathF.Tau / 16), MathF.Sin(a * MathF.Tau / 16)) * r;
            float h = g.HeightAt(p.X, p.Y);
            if (h > bestH) { bestH = h; best = p; }
        }
        return best;
    }

    /// <summary>Searches outward from <paramref name="preferred"/> for a spot whose SRTM slope stays gentle over <paramref name="radius"/>.</summary>
    private static Vector2 FindFlat(GeoData? g, Vector2 preferred, float searchRadius, float radius)
    {
        if (g is null) return preferred;
        Vector2 best = preferred;
        float bestScore = float.MaxValue;
        for (float r = 0; r <= searchRadius; r += 20)
        for (int a = 0; a < (r == 0 ? 1 : 12); a++)
        {
            var p = preferred + new Vector2(MathF.Cos(a * MathF.Tau / 12), MathF.Sin(a * MathF.Tau / 12)) * r;
            if (MathF.Abs(p.X) > g.HalfExtent - radius - 10 || MathF.Abs(p.Y) > g.HalfExtent - radius - 10) continue;
            float h0 = g.HeightAt(p.X, p.Y), dev = 0;
            for (int k = 0; k < 8; k++)
            {
                var q = p + new Vector2(MathF.Cos(k * 0.785f), MathF.Sin(k * 0.785f)) * radius;
                dev += MathF.Abs(g.HeightAt(q.X, q.Y) - h0);
            }
            foreach (var b in g.Buildings)
                if (b.Ring.Length >= 2 && Vector2.Distance(new(b.Ring[0], b.Ring[1]), p) < radius) dev += 3;
            float score = dev + r * 0.01f;
            if (score < bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    // ------------------------------------------------------------------ polygon helpers
    public static float[] Circle(Vector2 c, float r, int n)
    {
        var f = new float[n * 2];
        for (int i = 0; i < n; i++) { f[i * 2] = c.X + MathF.Cos(i * MathF.Tau / n) * r; f[i * 2 + 1] = c.Y + MathF.Sin(i * MathF.Tau / n) * r; }
        return f;
    }

    public static float[] Strip(Vector2 a, Vector2 b, float halfWidth)
    {
        var dir = Vector2.Normalize(b - a);
        var s = new Vector2(-dir.Y, dir.X) * halfWidth;
        var p0 = a + s; var p1 = b + s; var p2 = b - s; var p3 = a - s;
        return [p0.X, p0.Y, p1.X, p1.Y, p2.X, p2.Y, p3.X, p3.Y];
    }

    private static float[] OffsetBox(float[] ring, float margin)
    {
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        for (int k = 0; k + 1 < ring.Length; k += 2)
        {
            minX = MathF.Min(minX, ring[k]); maxX = MathF.Max(maxX, ring[k]);
            minZ = MathF.Min(minZ, ring[k + 1]); maxZ = MathF.Max(maxZ, ring[k + 1]);
        }
        return [minX - margin, minZ - margin, maxX + margin, minZ - margin, maxX + margin, maxZ + margin, minX - margin, maxZ + margin];
    }

    private static void Places(this SceneDocument d, params object[] pairs)
    {
        for (int i = 0; i + 1 < pairs.Length; i += 2)
        {
            var p = (Vector2)pairs[i + 1];
            var o = d.Add("penanda_ritual", new Vector3(p.X, 0, p.Y), 0, 0.01f, "place:" + pairs[i]);
            o.Properties["place"] = (string)pairs[i];
            o.Properties["editorOnly"] = "1";
        }
    }
}
