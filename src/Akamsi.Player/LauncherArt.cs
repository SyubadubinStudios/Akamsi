using System.Numerics;
using Akamsi.Core;
using Akamsi.UI;
using Raylib_cs;

namespace Akamsi.Player;

/// <summary>
/// Key art per game (<c>assets/art/keyart/{id}.jpg</c>), loaded lazily on the GPU, with an accent colour sampled
/// from the image and an ambient particle style that suits the game's mood.
/// </summary>
public sealed class LauncherArt : IDisposable
{
    private readonly Dictionary<string, (Texture2D Tex, Color Accent)> _cache = new(StringComparer.OrdinalIgnoreCase);

    public bool TryGet(string id, out Texture2D tex, out Color accent)
    {
        if (!_cache.TryGetValue(id, out var e))
        {
            e = (default, Theme.Trayek);
            string path = AkamsiPaths.Asset("art", "keyart", id + ".jpg");
            if (File.Exists(path))
            {
                var img = Raylib.LoadImage(path);
                e.Accent = SampleAccent(img);
                e.Tex = Raylib.LoadTextureFromImage(img);
                Raylib.GenTextureMipmaps(ref e.Tex);
                Raylib.SetTextureFilter(e.Tex, TextureFilter.Trilinear);
                Raylib.UnloadImage(img);
            }
            _cache[id] = e;
        }
        tex = e.Tex;
        accent = e.Accent;
        return tex.Id != 0;
    }

    /// <summary>Picks the most saturated bright colour on a coarse grid over the right half (where the subject is).</summary>
    private static unsafe Color SampleAccent(Image img)
    {
        Color best = Theme.Trayek;
        float bestScore = 0;
        for (int gy = 1; gy < 12; gy++)
            for (int gx = 6; gx < 16; gx++)
            {
                var c = Raylib.GetImageColor(img, img.Width * gx / 16, img.Height * gy / 12);
                float max = MathF.Max(c.R, MathF.Max(c.G, c.B)) / 255f, min = MathF.Min(c.R, MathF.Min(c.G, c.B)) / 255f;
                float sat = max <= 0 ? 0 : (max - min) / max;
                float score = sat * MathF.Min(1, max * 1.4f);
                if (score > bestScore) { bestScore = score; best = c; }
            }
        // lift toward a UI-friendly brightness
        return Theme.Mix(best, Theme.Enamel, 0.18f) with { A = 255 };
    }

    public static ParticleStyle StyleFor(string id) => id switch
    {
        "kampung-chaos" => ParticleStyle.Confetti,
        "malam-jumat" or "penjaga-rimba" => ParticleStyle.Fireflies,
        "pendekar-jalanan" or "warung-tycoon" => ParticleStyle.Embers,
        "manasik" or "kerajaan-langit" or "legenda-nusantara" => ParticleStyle.Motes,
        _ => ParticleStyle.Dust,
    };

    public void Dispose()
    {
        foreach (var (tex, _) in _cache.Values) if (tex.Id != 0) Raylib.UnloadTexture(tex);
        _cache.Clear();
    }
}
