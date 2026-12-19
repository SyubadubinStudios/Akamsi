namespace Akamsi.Geo;

/// <summary>
/// Resolves the Google Maps Platform key at runtime: <c>GOOGLE_MAPS_API_KEY</c>, or a file named by
/// <c>AKAMSI_GOOGLE_KEYFILE</c>. The key is kept in memory only, never logged, saved or shipped.
/// Everything works without it (OSM/SRTM data is baked; weather falls back to Open-Meteo or climatology).
/// </summary>
public static class GoogleMapsKey
{
    private static string? s_key;
    private static bool s_resolved;

    public static string? Value
    {
        get
        {
            if (s_resolved) return s_key;
            s_resolved = true;
            string? env = Environment.GetEnvironmentVariable("GOOGLE_MAPS_API_KEY");
            if (!string.IsNullOrWhiteSpace(env)) return s_key = env.Trim();
            string? file = Environment.GetEnvironmentVariable("AKAMSI_GOOGLE_KEYFILE");
            if (!string.IsNullOrWhiteSpace(file) && File.Exists(file))
            {
                string text = File.ReadAllText(file).Trim();
                // Accept a bare key or "label: key" lines; Google keys start with "AIza".
                int i = text.IndexOf("AIza", StringComparison.Ordinal);
                if (i >= 0) s_key = new string(text[i..].TakeWhile(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
            }
            return s_key;
        }
    }

    public static bool Available => !string.IsNullOrEmpty(Value);

    /// <summary>For tests and the import tool.</summary>
    public static void Set(string? key) { s_key = key; s_resolved = true; }
}
