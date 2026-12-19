using System.Text.RegularExpressions;

namespace Akamsi.Core;

/// <summary>
/// Child-safe text filter used server side (game server chat, platform hub, published titles). Trims, caps length,
/// masks a blocklist and strips links and phone numbers so children can't be contacted off-platform.
/// Never trust a client to run this.
/// </summary>
public static partial class ChatFilter
{
    private static readonly string[] Blocked = ["anjing", "bangsat", "goblok", "tolol", "kontol", "memek", "bajingan", "fuck", "shit", "bitch"];

    [GeneratedRegex(@"(https?://|www\.)\S+", RegexOptions.IgnoreCase)] private static partial Regex Links();
    [GeneratedRegex(@"(\+?\d[\d\s\-]{7,}\d)")] private static partial Regex Phones();

    public static string Clean(string? text, int maxLength = 140)
    {
        text = (text ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
        if (text.Length > maxLength) text = text[..maxLength];
        text = Links().Replace(text, "[tautan]");
        text = Phones().Replace(text, "[nomor]");
        foreach (var w in Blocked)
            text = Regex.Replace(text, Regex.Escape(w), new string('*', w.Length), RegexOptions.IgnoreCase);
        return text;
    }

    public static bool IsClean(string? text) => Clean(text, int.MaxValue) == (text ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
}
