using System.Numerics;
using Akamsi.Core;
using Akamsi.Engine.Scene;

namespace Akamsi.Engine.World;

/// <summary>Day/night cycle, weather and the lighting values derived from them (sun direction, sky colors, fog).</summary>
public sealed class EnvironmentState
{
    public float TimeOfDay;      // hours 0..24
    public float DayLengthMinutes = 24;
    public bool TimeFlows = true;
    public float Rain;
    public float BaseFog = 0.008f;
    public bool ForceNight;

    public Vector3 SunDirection { get; private set; }   // direction light travels (towards ground)
    public Vector3 SunVector { get; private set; }      // true unit vector FROM viewer TO the Sun (can dip below horizon)
    public Vector3 MoonVector { get; private set; }     // true unit vector FROM viewer TO the Moon
    public Vector3 SunColor { get; private set; }
    public Vector3 SkyTop { get; private set; }
    public Vector3 SkyHorizon { get; private set; }
    public Vector3 Ambient { get; private set; }
    public Vector3 GroundAmbient { get; private set; }
    public Vector3 FogColor { get; private set; }
    public float FogDensity { get; private set; }
    public float Daylight { get; private set; }  // 0 night .. 1 noon

    public int Day { get; private set; } = 1;

    public static EnvironmentState From(EnvironmentSettings s)
    {
        var e = new EnvironmentState
        {
            TimeOfDay = s.TimeOfDay, DayLengthMinutes = s.DayLengthMinutes, TimeFlows = s.TimeFlows, Rain = s.Rain, BaseFog = s.FogDensity,
            ForceNight = s.Sky == SkyPreset.Malam,
        };
        if (s.Sky == SkyPreset.Hujan) e.Rain = MathF.Max(e.Rain, 0.7f);
        e.Recompute();
        return e;
    }

    public string Clock => $"{(int)TimeOfDay:00}:{(int)(TimeOfDay % 1 * 60):00}";

    public bool IsNight => TimeOfDay < 5.5f || TimeOfDay > 18.5f || ForceNight;

    public void Update(float dt)
    {
        if (TimeFlows && DayLengthMinutes > 0)
        {
            TimeOfDay += dt * 24f / (DayLengthMinutes * 60f);
            if (TimeOfDay >= 24) { TimeOfDay -= 24; Day++; }
        }
        Recompute();
    }

    private static Vector3 C(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

    public void Recompute()
    {
        float t = ForceNight ? 23f : TimeOfDay;
        float sunAngle = (t - 6f) / 12f * MathF.PI;        // 0 at 6:00, PI at 18:00
        float elevation = MathF.Sin(sunAngle);
        Daylight = MathX.Clamp01(elevation * 1.6f + 0.1f);
        // True celestial sun & moon unit vectors for physically anchored sky rendering
        SunVector = Vector3.Normalize(new Vector3(MathF.Cos(sunAngle) * 0.82f, elevation, 0.44f));
        float moonAngle = sunAngle + MathF.PI + 0.25f;
        float moonY = MathF.Sin(moonAngle) * 0.46f;
        MoonVector = Vector3.Normalize(new Vector3(MathF.Cos(moonAngle) * 0.80f, Math.Clamp(moonY, -0.4f, 0.44f), 0.56f));
        if (ForceNight) MoonVector = Vector3.Normalize(new Vector3(-0.22f, 0.165f, 0.962f));

        Vector3 toSun = Vector3.Normalize(new Vector3(MathF.Cos(sunAngle) * 0.82f, MathF.Max(elevation, 0.15f), 0.44f));
        if (elevation < 0) toSun = Vector3.Normalize(new Vector3(MoonVector.X, MathF.Max(MoonVector.Y, 0.35f), MoonVector.Z)); // moon light
        SunDirection = -toSun;

        // Key frames: night, dawn/dusk, day
        Vector3 nightTop = C(16, 22, 48), nightHor = C(40, 46, 80);
        Vector3 duskTop = C(70, 90, 160), duskHor = C(250, 150, 90);
        Vector3 dayTop = C(70, 140, 225), dayHor = C(190, 220, 240);
        float golden = MathX.Clamp01(1f - MathF.Abs(elevation) * 3.2f) * (elevation > -0.25f ? 1 : 0);
        Vector3 top = Vector3.Lerp(nightTop, dayTop, Daylight);
        Vector3 hor = Vector3.Lerp(nightHor, dayHor, Daylight);
        top = Vector3.Lerp(top, duskTop, golden * 0.55f);
        hor = Vector3.Lerp(hor, duskHor, golden * 0.75f);

        Vector3 sun = elevation > 0 ? Vector3.Lerp(C(255, 170, 110), C(255, 246, 228), MathX.Clamp01(elevation * 2.5f)) * 2.4f : C(120, 140, 200) * 0.55f;
        Vector3 amb = Vector3.Lerp(C(40, 50, 90) * 0.9f, C(150, 175, 205), Daylight);
        Vector3 gnd = Vector3.Lerp(C(25, 22, 30), C(110, 100, 80), Daylight);

        // Rain greys everything out
        if (Rain > 0)
        {
            Vector3 grey = new(0.45f, 0.48f, 0.52f);
            top = Vector3.Lerp(top, grey * (0.4f + Daylight * 0.6f), Rain * 0.8f);
            hor = Vector3.Lerp(hor, grey * (0.5f + Daylight * 0.5f), Rain * 0.8f);
            sun *= 1f - Rain * 0.6f;
        }
        SkyTop = top;
        SkyHorizon = hor;
        SunColor = sun;
        Ambient = amb;
        GroundAmbient = gnd;
        FogColor = hor;
        FogDensity = BaseFog * (1f + (1f - Daylight) * 1.5f) + Rain * 0.02f;
    }
}
