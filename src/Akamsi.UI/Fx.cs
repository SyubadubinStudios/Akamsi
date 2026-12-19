using System.Numerics;
using Raylib_cs;

namespace Akamsi.UI;

/// <summary>
/// Motion and VFX primitives for the launcher and menus: easing, springs, slanted quads, cover-fit art with
/// Ken Burns drift, vignette, shine sweeps and a small ambient particle field. Everything honours
/// <see cref="Ui.ReduceMotion"/>.
/// </summary>
public static class Fx
{
    public static float Clamp01(float t) => Math.Clamp(t, 0f, 1f);
    public static float EaseOutCubic(float t) { t = Clamp01(t); return 1 - MathF.Pow(1 - t, 3); }
    public static float EaseInOutCubic(float t) { t = Clamp01(t); return t < 0.5f ? 4 * t * t * t : 1 - MathF.Pow(-2 * t + 2, 3) / 2; }
    public static float EaseOutBack(float t, float s = 1.4f) { t = Clamp01(t) - 1; return 1 + (s + 1) * t * t * t + s * t * t; }

    /// <summary>Frame-rate independent exponential approach.</summary>
    public static float Approach(float v, float target, float speed, float dt) => target + (v - target) * MathF.Exp(-speed * dt);

    /// <summary>A filled convex quad (any winding).</summary>
    public static void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
    {
        // raylib culls clockwise triangles; draw both windings, one of them is culled
        Raylib.DrawTriangle(a, b, c, col); Raylib.DrawTriangle(a, c, b, col);
        Raylib.DrawTriangle(a, c, d, col); Raylib.DrawTriangle(a, d, c, col);
    }

    /// <summary>A horizontal band between x0 and x1 whose edges lean by <paramref name="skew"/> pixels.</summary>
    public static void SlantBand(float x0, float x1, float y0, float y1, float skew, Color col)
    {
        if (x1 <= x0) return;
        Quad(new(x0 + skew, y0), new(x1 + skew, y0), new(x1, y1), new(x0, y1), col);
    }

    /// <summary>Draws a texture cover-fitted into <paramref name="dst"/>, zoomed and panned (Ken Burns), with optional tint.</summary>
    public static void Cover(Texture2D tex, Rectangle dst, float zoom, Vector2 pan, Color tint)
    {
        if (tex.Id == 0) return;
        float sa = (float)tex.Width / tex.Height, da = dst.Width / dst.Height;
        float sw = tex.Width, sh = tex.Height;
        if (sa > da) sw = sh * da; else sh = sw / da;
        sw /= zoom; sh /= zoom;
        float cx = tex.Width / 2f + pan.X * (tex.Width - sw) / 2f, cy = tex.Height / 2f + pan.Y * (tex.Height - sh) / 2f;
        var src = new Rectangle(cx - sw / 2, cy - sh / 2, sw, sh);
        Raylib.DrawTexturePro(tex, src, dst, Vector2.Zero, 0, tint);
    }

    /// <summary>Soft edge darkening drawn with gradients (no shader needed).</summary>
    public static void Vignette(Rectangle r, float strength, Color c)
    {
        int w = (int)r.Width, h = (int)r.Height;
        var edge = Theme.Alpha(c, strength);
        var none = Theme.Alpha(c, 0);
        int bw = (int)(w * 0.18f), bh = (int)(h * 0.22f);
        Raylib.DrawRectangleGradientH((int)r.X, (int)r.Y, bw, h, edge, none);
        Raylib.DrawRectangleGradientH((int)(r.X + w - bw), (int)r.Y, bw, h, none, edge);
        Raylib.DrawRectangleGradientV((int)r.X, (int)r.Y, w, bh, edge, none);
        Raylib.DrawRectangleGradientV((int)r.X, (int)(r.Y + h - bh), w, bh, none, edge);
    }

    /// <summary>A diagonal light streak travelling across <paramref name="r"/> while t goes 0→1.</summary>
    public static void Shine(Rectangle r, float t, float alpha = 0.45f)
    {
        if (t <= 0 || t >= 1) return;
        Raylib.BeginScissorMode((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height);
        float x = r.X - r.Height + (r.Width + r.Height * 2) * EaseInOutCubic(t);
        SlantBand(x, x + 18, r.Y, r.Y + r.Height, -r.Height * 0.6f, Theme.Alpha(Color.White, alpha));
        SlantBand(x + 26, x + 32, r.Y, r.Y + r.Height, -r.Height * 0.6f, Theme.Alpha(Color.White, alpha * 0.6f));
        Raylib.EndScissorMode();
    }

    /// <summary>A soft glow: stacked translucent rounded rectangles.</summary>
    public static void Glow(Rectangle r, Color c, float radius = 14, float alpha = 0.35f, float roundness = 0.2f)
    {
        for (int i = 4; i >= 1; i--)
        {
            float g = radius * i / 4f;
            Raylib.DrawRectangleRounded(new Rectangle(r.X - g, r.Y - g, r.Width + 2 * g, r.Height + 2 * g), roundness, 8, Theme.Alpha(c, alpha / (i + 1)));
        }
    }
}

/// <summary>Ambient particle styles for launcher key art.</summary>
public enum ParticleStyle { Dust, Fireflies, Motes, Confetti, Embers }

/// <summary>A small fixed-size particle field (no allocations per frame).</summary>
public sealed class ParticleField
{
    private struct P { public Vector2 Pos, Vel; public float Life, Max, Size, Phase; public Color Col; }
    private readonly P[] _p;
    private readonly Random _rng = new(7);
    public ParticleStyle Style = ParticleStyle.Dust;
    public Color Tint = Theme.Trayek;

    public ParticleField(int count = 90) { _p = new P[count]; }

    private void Spawn(ref P p, Rectangle r, bool anywhere)
    {
        p.Pos = new Vector2(r.X + (float)_rng.NextDouble() * r.Width, anywhere ? r.Y + (float)_rng.NextDouble() * r.Height : r.Y + r.Height + 10);
        float s = (float)_rng.NextDouble();
        switch (Style)
        {
            case ParticleStyle.Fireflies:
                p.Vel = new Vector2((s - 0.5f) * 14, -4 - s * 6); p.Size = 2.2f + s * 2; p.Col = Theme.Mix(new Color(214, 255, 120, 255), Theme.Trayek, s);
                if (!anywhere) p.Pos.Y = r.Y + r.Height * (0.45f + 0.55f * (float)_rng.NextDouble());
                break;
            case ParticleStyle.Confetti:
                p.Vel = new Vector2(20 + s * 30, 18 + s * 24); p.Size = 3 + s * 3;
                Color[] cs = [Theme.Trayek, Theme.Cabe, Theme.Enamel, Theme.BlirikBright];
                p.Col = cs[_rng.Next(cs.Length)];
                p.Pos.X = r.X + r.Width * (0.5f + 0.5f * (float)_rng.NextDouble());
                if (!anywhere) p.Pos = new Vector2(r.X + r.Width * (0.45f + 0.4f * (float)_rng.NextDouble()), r.Y + 60);
                break;
            case ParticleStyle.Embers:
                p.Vel = new Vector2((s - 0.5f) * 10, -24 - s * 30); p.Size = 1.5f + s * 2; p.Col = Theme.Mix(Theme.Cabe, Theme.Trayek, s);
                break;
            case ParticleStyle.Motes:
                p.Vel = new Vector2((s - 0.3f) * 6, -6 - s * 8); p.Size = 1.5f + s * 3; p.Col = Theme.Mix(Theme.Enamel, Tint, 0.5f);
                break;
            default:
                p.Vel = new Vector2(8 + s * 10, -3 - s * 5); p.Size = 1.2f + s * 2.4f; p.Col = Theme.Mix(Theme.Enamel, Tint, 0.6f);
                break;
        }
        p.Max = 4 + (float)_rng.NextDouble() * 6;
        p.Life = anywhere ? (float)_rng.NextDouble() * p.Max : 0;
        p.Phase = (float)_rng.NextDouble() * 6.28f;
    }

    public void Reset(Rectangle r) { for (int i = 0; i < _p.Length; i++) Spawn(ref _p[i], r, true); }

    public void Update(Rectangle r, float dt, Vector2 wind)
    {
        if (Ui.ReduceMotion) return;
        for (int i = 0; i < _p.Length; i++)
        {
            ref var p = ref _p[i];
            p.Life += dt;
            float wob = MathF.Sin(p.Life * 1.7f + p.Phase);
            p.Pos += (p.Vel + wind + new Vector2(wob * 6, Style == ParticleStyle.Confetti ? 0 : wob * 2)) * dt;
            if (p.Life > p.Max || p.Pos.X > r.X + r.Width + 20 || p.Pos.Y < r.Y - 20 || p.Pos.Y > r.Y + r.Height + 20) Spawn(ref p, r, false);
        }
    }

    public void Draw(float alpha = 1f)
    {
        if (Ui.ReduceMotion) alpha *= 0.5f;
        for (int i = 0; i < _p.Length; i++)
        {
            ref var p = ref _p[i];
            float fade = MathF.Min(1, MathF.Min(p.Life / 0.8f, (p.Max - p.Life) / 1.2f));
            if (fade <= 0) continue;
            float a = fade * alpha;
            switch (Style)
            {
                case ParticleStyle.Fireflies:
                    float blink = 0.35f + 0.65f * MathF.Max(0, MathF.Sin(p.Life * 2.3f + p.Phase));
                    Raylib.DrawCircleV(p.Pos, p.Size * 3.2f, Theme.Alpha(p.Col, 0.12f * a * blink));
                    Raylib.DrawCircleV(p.Pos, p.Size, Theme.Alpha(p.Col, 0.9f * a * blink));
                    break;
                case ParticleStyle.Confetti:
                    float ang = p.Life * 4 + p.Phase;
                    Raylib.DrawRectanglePro(new Rectangle(p.Pos.X, p.Pos.Y, p.Size * 1.6f, p.Size * MathF.Abs(MathF.Cos(ang))), new Vector2(p.Size * 0.8f, p.Size * 0.4f), ang * 40, Theme.Alpha(p.Col, 0.85f * a));
                    break;
                default:
                    Raylib.DrawCircleV(p.Pos, p.Size * 2.4f, Theme.Alpha(p.Col, 0.08f * a));
                    Raylib.DrawCircleV(p.Pos, p.Size, Theme.Alpha(p.Col, 0.55f * a));
                    break;
            }
        }
    }
}
