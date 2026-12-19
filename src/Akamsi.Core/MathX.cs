using System.Numerics;
using System.Runtime.CompilerServices;

namespace Akamsi.Core;

public static class MathX
{
    public const float Deg2Rad = MathF.PI / 180f;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;

    /// <summary>Frame-rate independent exponential smoothing factor.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Damp(float sharpness, float dt) => 1f - MathF.Exp(-sharpness * dt);

    public static float SmoothStep(float e0, float e1, float x)
    {
        float t = Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    /// <summary>Shortest signed angle difference in radians.</summary>
    public static float DeltaAngle(float from, float to)
    {
        float d = (to - from) % MathF.Tau;
        if (d > MathF.PI) d -= MathF.Tau;
        if (d < -MathF.PI) d += MathF.Tau;
        return d;
    }

    public static float LerpAngle(float a, float b, float t) => a + DeltaAngle(a, b) * t;

    public static float YawTowards(Vector3 from, Vector3 to) => MathF.Atan2(to.X - from.X, to.Z - from.Z);

    public static Vector3 Forward(float yaw) => new(MathF.Sin(yaw), 0, MathF.Cos(yaw));

    public static float DistanceXZ(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X, dz = a.Z - b.Z;
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    public static float DistanceSqXZ(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X, dz = a.Z - b.Z;
        return dx * dx + dz * dz;
    }

    public static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDelta)
    {
        Vector3 d = target - current;
        float len = d.Length();
        return len <= maxDelta || len < 1e-5f ? target : current + d / len * maxDelta;
    }
}
