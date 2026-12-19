namespace Akamsi.AI;

/// <summary>
/// Utility AI: each option scores itself 0..1 from considerations; the agent picks the best,
/// with momentum (bonus for the current choice) to avoid jittering between options.
/// </summary>
public sealed class UtilityOption<TCtx>(string id, Func<TCtx, float> score, float weight = 1f)
{
    public string Id { get; } = id;
    public float Weight { get; } = weight;
    public float Score(TCtx ctx) => Math.Clamp(score(ctx), 0, 1) * Weight;
}

public sealed class UtilitySelector<TCtx>(params UtilityOption<TCtx>[] options)
{
    public IReadOnlyList<UtilityOption<TCtx>> Options => options;
    public float Momentum { get; init; } = 0.12f;

    public int Pick(TCtx ctx, int current, out float bestScore)
    {
        int best = -1;
        bestScore = float.MinValue;
        for (int i = 0; i < options.Length; i++)
        {
            float s = options[i].Score(ctx) + (i == current ? Momentum : 0);
            if (s > bestScore) { bestScore = s; best = i; }
        }
        return best;
    }
}

/// <summary>Common response curves for considerations.</summary>
public static class Curves
{
    public static float Linear(float x) => Math.Clamp(x, 0, 1);
    public static float Inverse(float x) => 1 - Math.Clamp(x, 0, 1);
    public static float Quadratic(float x) { x = Math.Clamp(x, 0, 1); return x * x; }
    public static float Logistic(float x, float steep = 10, float mid = 0.5f) => 1f / (1f + MathF.Exp(-steep * (x - mid)));
    public static float Bell(float x, float center, float width) { float d = (x - center) / width; return MathF.Exp(-d * d); }
}
