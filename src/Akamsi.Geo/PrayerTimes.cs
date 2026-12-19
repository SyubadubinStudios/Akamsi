namespace Akamsi.Geo;

public enum Prayer : byte { Fajr, Sunrise, Dhuhr, Asr, Maghrib, Isha }

/// <summary>
/// Prayer times with the Umm al-Qura convention used in Makkah: Fajr at 18.5° depression, Isha 90 minutes after
/// Maghrib, Asr by the Shafi'i shadow ratio (1). Times are local hours (decimal) for the given UTC offset.
/// </summary>
public static class PrayerTimes
{
    public static double[] Compute(DateOnly date, double lat, double lon, double utcOffset = 3)
    {
        double jd = JulianDay(date.Year, date.Month, date.Day) - lon / (15 * 24.0);
        double noon = MidDay(jd, 12 / 24.0);
        double Time(double angle, double guess, bool ccw)
        {
            var (decl, _) = Sun(jd + guess / 24);
            double z = MidDay(jd, guess / 24);
            double cosT = (-Math.Sin(Deg(angle)) - Math.Sin(Deg(decl)) * Math.Sin(Deg(lat))) / (Math.Cos(Deg(decl)) * Math.Cos(Deg(lat)));
            double t = Rad(Math.Acos(Math.Clamp(cosT, -1, 1))) / 15.0;
            return z + (ccw ? -t : t);
        }
        double fajr = Time(18.5, 5, true);
        double sunrise = Time(0.833, 6, true);
        double maghrib = Time(0.833, 18, false);
        var (declAsr, _) = Sun(jd + 13 / 24.0);
        double asrAngle = -Rad(Math.Atan(1 / (1 + Math.Tan(Deg(Math.Abs(lat - declAsr))))));
        double asr = Time(asrAngle, 13, false);
        double isha = maghrib + 1.5;
        double shift = utcOffset - lon / 15.0;
        return [fajr + shift, sunrise + shift, noon + shift + 2 / 60.0, asr + shift, maghrib + shift, isha + shift];
    }

    public static (Prayer Next, double At) Next(double[] times, double hour)
    {
        Prayer[] order = [Prayer.Fajr, Prayer.Dhuhr, Prayer.Asr, Prayer.Maghrib, Prayer.Isha];
        foreach (var p in order) if (times[(int)p] > hour) return (p, times[(int)p]);
        return (Prayer.Fajr, times[(int)Prayer.Fajr] + 24);
    }

    public static string Format(double hour)
    {
        hour = ((hour % 24) + 24) % 24;
        int h = (int)hour, m = (int)Math.Round((hour - h) * 60);
        if (m == 60) { h = (h + 1) % 24; m = 0; }
        return $"{h:00}:{m:00}";
    }

    private static double MidDay(double jd, double t)
    {
        var (_, eqt) = Sun(jd + t);
        return Fix(12 - eqt, 24);
    }

    private static (double Decl, double EqT) Sun(double jd)
    {
        double d = jd - 2451545.0;
        double g = Fix(357.529 + 0.98560028 * d, 360);
        double q = Fix(280.459 + 0.98564736 * d, 360);
        double l = Fix(q + 1.915 * Math.Sin(Deg(g)) + 0.020 * Math.Sin(Deg(2 * g)), 360);
        double e = 23.439 - 0.00000036 * d;
        double ra = Rad(Math.Atan2(Math.Cos(Deg(e)) * Math.Sin(Deg(l)), Math.Cos(Deg(l)))) / 15;
        double eqt = q / 15 - Fix(ra, 24);
        double decl = Rad(Math.Asin(Math.Sin(Deg(e)) * Math.Sin(Deg(l))));
        return (decl, eqt);
    }

    private static double JulianDay(int y, int m, int d)
    {
        if (m <= 2) { y--; m += 12; }
        double a = Math.Floor(y / 100.0), b = 2 - a + Math.Floor(a / 4);
        return Math.Floor(365.25 * (y + 4716)) + Math.Floor(30.6001 * (m + 1)) + d + b - 1524.5;
    }

    private static double Deg(double d) => d * Math.PI / 180;
    private static double Rad(double r) => r * 180 / Math.PI;
    private static double Fix(double a, double b) { a -= b * Math.Floor(a / b); return a < 0 ? a + b : a; }
}
