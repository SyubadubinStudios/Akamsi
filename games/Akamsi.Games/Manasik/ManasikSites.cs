using Akamsi.Geo;

namespace Akamsi.Games.Manasik;

/// <summary>
/// The real places of the manasik journey. Coordinates come from OpenStreetMap (Kaaba corners and Black Stone node,
/// Safa/Marwah peaks, the three jamarat monuments, Jabal Rahmah peak, Masjid al-Masy'aril Haram, Miqat Dzulhulaifah).
/// Geometry is baked by tools/Akamsi.GeoImport into assets/geo/{id}.geo.json.
/// </summary>
public static class ManasikSites
{
    public const string Miqat = "miqat-dzulhulaifah";
    public const string Haram = "masjidil-haram";
    public const string Arafah = "arafah";
    public const string Muzdalifah = "muzdalifah";
    public const string Mina = "mina-jamarat";

    // Kaaba center: mean of the Hajar Aswad (east), Yamani (south), Syami (west) and Iraqi (north) corner nodes.
    public const double KaabaLat = 21.422520, KaabaLon = 39.826180;
    public const double HajarAswadLat = 21.42250, HajarAswadLon = 39.82625;
    public const double YamaniLat = 21.42245, YamaniLon = 39.82617;
    public const double SyamiLat = 21.42254, SyamiLon = 39.82611;
    public const double IraqiLat = 21.42259, IraqiLon = 39.82619;
    public const double SafaLat = 21.42180, SafaLon = 39.82743;
    public const double MarwahLat = 21.42518, MarwahLon = 39.82713;
    public const double JumrahUlaLat = 21.41991, JumrahUlaLon = 39.87418;
    public const double JumrahWusthaLat = 21.42074, JumrahWusthaLon = 39.87300;
    public const double JumrahAqabahLat = 21.42165, JumrahAqabahLon = 39.87094;

    public static readonly GeoSite[] All =
    [
        new(Miqat, "Miqat Dzulhulaifah (Bir Ali)", 24.41377, 39.54281, 300),
        new(Haram, "Masjidil Haram", KaabaLat, KaabaLon, 430)
        {
            // The mosque itself is modeled by hand around the exact Kaaba, Safa and Marwah coordinates.
            HandModeledPattern = @"^(Masjid al-Haram|Al-Masjid al-Haram|The Holy Mosque|Grand Mosque|Kaaba|Al Kaaba|Ka'bah|Masjid al Haram|المسجد الحرام|الكعبة)",
            HandModeledKind = "haram",
        },
        new(Arafah, "Padang Arafah (Jabal Rahmah)", 21.35480, 39.98410, 560),
        new(Muzdalifah, "Muzdalifah (Masjid al-Masy'aril Haram)", 21.38623, 39.91249, 460),
        new(Mina, "Mina (Jamarat)", 21.42078, 39.87316, 520)
        {
            HandModeledPattern = @"(Jamarat|الجمرات|Jamrat)", HandModeledKind = "jamarat",
        },
    ];

    public static GeoSite Get(string id) => All.First(s => s.Id == id);
}
