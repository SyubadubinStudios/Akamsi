using System.Numerics;
using Akamsi.Core;
using Raylib_cs;

namespace Akamsi.UI;

/// <summary>
/// Akamsi visual identity — "Papan Trayek & Blirik":
///   Malam   #13203A  kampung night sky (base background)
///   Terpal  #1D3B63  blue tarpaulin (panels)
///   Enamel  #EFE8D6  enamel-mug white (text, light surfaces)
///   Blirik  #2F7D5C  enamel-mug green rim (selection, focus, AI chips)
///   Trayek  #F5C542  angkot route-board yellow (primary actions, route boards)
///   Cabe    #D8473A  chili red (danger, recording, ghosts)
/// Type: Anton (display, route codes, sparingly) · Plus Jakarta Sans by Tokotype, Jakarta (UI/body) · IBM Plex Mono (code, data).
/// </summary>
public static class Theme
{
    public static readonly Color Malam = new(0x13, 0x20, 0x3A, 0xFF);
    public static readonly Color MalamDeep = new(0x0C, 0x15, 0x28, 0xFF);
    public static readonly Color Terpal = new(0x1D, 0x3B, 0x63, 0xFF);
    public static readonly Color TerpalLight = new(0x2A, 0x4E, 0x7E, 0xFF);
    public static readonly Color Enamel = new(0xEF, 0xE8, 0xD6, 0xFF);
    public static readonly Color EnamelDim = new(0xB9, 0xB4, 0xA6, 0xFF);
    public static readonly Color Blirik = new(0x2F, 0x7D, 0x5C, 0xFF);
    public static readonly Color BlirikBright = new(0x46, 0xA5, 0x7C, 0xFF);
    public static readonly Color Trayek = new(0xF5, 0xC5, 0x42, 0xFF);
    public static readonly Color TrayekDeep = new(0xC9, 0x9A, 0x1E, 0xFF);
    public static readonly Color Cabe = new(0xD8, 0x47, 0x3A, 0xFF);
    public static readonly Color Ink = new(0x1A, 0x16, 0x12, 0xFF);

    public static Font Display, Body, Bold, Mono;
    public static bool Loaded { get; private set; }
    public static float Scale { get; set; } = 1f;

    public static Color Alpha(Color c, float a) => new(c.R, c.G, c.B, (byte)Math.Clamp(a * 255, 0, 255));
    public static Color Mix(Color a, Color b, float t) => new(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t), (byte)(a.A + (b.A - a.A) * t));

    private static int[] Codepoints()
    {
        var cps = new List<int>();
        for (int c = 32; c < 127; c++) cps.Add(c);
        for (int c = 160; c < 256; c++) cps.Add(c);
        cps.AddRange([0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2026, 0x00B7, 0x2190, 0x2192, 0x2191, 0x2193, 0x20AC, 0x2039, 0x203A, 0x00D7]);
        return cps.ToArray();
    }

    public static void Load()
    {
        if (Loaded) return;
        int[] cps = Codepoints();
        Font LoadOne(string file, int size)
        {
            string path = AkamsiPaths.Asset("fonts", file);
            if (!File.Exists(path)) { Log.Warn("UI", $"Font missing: {path}; using raylib default."); return Raylib.GetFontDefault(); }
            Font f = Raylib.LoadFontEx(path, size, cps, cps.Length);
            Raylib.GenTextureMipmaps(ref f.Texture);
            Raylib.SetTextureFilter(f.Texture, TextureFilter.Trilinear);
            return f;
        }
        Display = LoadOne("Anton-Regular.ttf", 96);
        Body = LoadOne("PlusJakartaSans-Regular.ttf", 48);
        Bold = LoadOne("PlusJakartaSans-Bold.ttf", 48);
        Mono = LoadOne("IBMPlexMono-Regular.ttf", 40);
        Loaded = true;
    }

    public static void Unload()
    {
        if (!Loaded) return;
        foreach (var f in new[] { Display, Body, Bold, Mono }) Raylib.UnloadFont(f);
        Loaded = false;
    }

    // ---- text helpers ----
    public static Vector2 Measure(Font f, string text, float size) => Raylib.MeasureTextEx(f, text, size * Scale, Spacing(f, size));
    private static float Spacing(Font f, float size) => f.Texture.Id == Display.Texture.Id ? size * 0.02f * Scale : 0f;

    public static void Text(Font f, string text, float x, float y, float size, Color color) =>
        Raylib.DrawTextEx(f, text, new Vector2(MathF.Round(x), MathF.Round(y)), size * Scale, Spacing(f, size), color);

    public static void TextCentered(Font f, string text, Rectangle r, float size, Color color)
    {
        var m = Measure(f, text, size);
        Text(f, text, r.X + (r.Width - m.X) / 2, r.Y + (r.Height - m.Y) / 2, size, color);
    }

    /// <summary>Wraps text into lines that fit <paramref name="width"/>.</summary>
    public static List<string> Wrap(Font f, string text, float size, float width)
    {
        var lines = new List<string>();
        foreach (string para in text.Replace("\r", "").Split('\n'))
        {
            var words = para.Split(' ');
            string line = "";
            foreach (string w in words)
            {
                string tryLine = line.Length == 0 ? w : line + " " + w;
                if (Measure(f, tryLine, size).X > width && line.Length > 0) { lines.Add(line); line = w; }
                else line = tryLine;
            }
            lines.Add(line);
        }
        return lines;
    }

    /// <summary>The blirik rim: a green enamel border with tiny dark speckles, used on focused/selected surfaces.</summary>
    public static void BlirikRim(Rectangle r, float roundness = 0.12f, float thickness = 3f)
    {
        Raylib.DrawRectangleRoundedLinesEx(r, roundness, 8, thickness, Blirik);
        uint seed = (uint)(r.X * 13 + r.Y * 7);
        float per = 2 * (r.Width + r.Height);
        for (float d = 9; d < per; )
        {
            seed = seed * 1103515245u + 12345u;
            d += 16 + ((seed >> 16) & 15);
            if (d >= per) break;
            Vector2 p = d < r.Width ? new(r.X + d, r.Y) : d < r.Width + r.Height ? new(r.X + r.Width, r.Y + d - r.Width)
                : d < 2 * r.Width + r.Height ? new(r.X + r.Width - (d - r.Width - r.Height), r.Y + r.Height) : new(r.X, r.Y + r.Height - (d - 2 * r.Width - r.Height));
            Raylib.DrawCircleV(p, 1.1f, new Color(18, 50, 36, 220));
        }
    }
}
