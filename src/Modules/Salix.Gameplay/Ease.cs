namespace Salix.Gameplay;

/// <summary>Maps normalized progress to an interpolation amount, which may overshoot.</summary>
public delegate float Easing(float t);

public static class Ease
{
    public static float Linear(float t) => t;

    public static float SineIn(float t) => 1 - float.CosPi(t * 0.5f);
    public static float SineOut(float t) => float.SinPi(t * 0.5f);
    public static float SineInOut(float t) => (1 - float.CosPi(t)) * 0.5f;

    public static float QuadIn(float t) => t * t;
    public static float QuadOut(float t) => t * (2 - t);
    public static float QuadInOut(float t) => Symmetric(QuadIn, t);

    public static float CubicIn(float t) => t * t * t;
    public static float CubicOut(float t) => 1 - CubicIn(1 - t);
    public static float CubicInOut(float t) => Symmetric(CubicIn, t);

    public static float QuartIn(float t) => t * t * t * t;
    public static float QuartOut(float t) => 1 - QuartIn(1 - t);
    public static float QuartInOut(float t) => Symmetric(QuartIn, t);

    public static float QuintIn(float t) => t * t * t * t * t;
    public static float QuintOut(float t) => 1 - QuintIn(1 - t);
    public static float QuintInOut(float t) => Symmetric(QuintIn, t);

    public static float ExpoIn(float t) => t == 0 ? 0 : float.Exp2(10 * (t - 1));
    public static float ExpoOut(float t) => 1 - ExpoIn(1 - t);
    public static float ExpoInOut(float t) => Symmetric(ExpoIn, t);

    public static float CircIn(float t) => 1 - MathF.Sqrt(1 - t * t);
    public static float CircOut(float t) => MathF.Sqrt(t * (2 - t));
    public static float CircInOut(float t) => Symmetric(CircIn, t);

    public static float BackIn(float t) => t * t * (t + 1.70158f * (t - 1));
    public static float BackOut(float t) => 1 - BackIn(1 - t);
    public static float BackInOut(float t) => Symmetric(BackIn, t);

    public static float ElasticIn(float t) => t == 0 ? 0 : float.Exp2(10 * (t - 1)) * float.CosPi((t - 1) * (20f / 3));
    public static float ElasticOut(float t) => 1 - ElasticIn(1 - t);
    public static float ElasticInOut(float t) => Symmetric(ElasticIn, t);

    public static float BounceIn(float t) => 1 - BounceOut(1 - t);
    public static float BounceInOut(float t) => Symmetric(BounceIn, t);

    public static float BounceOut(float t)
    {
        // Parabolic arcs with flight times in the ratio 4:4:2:1.
        float x = 11 * t;
        return x switch
        {
            < 4 => QuadIn(x) / 16,
            < 8 => (QuadIn(x - 6) + 12) / 16,
            < 10 => (QuadIn(x - 9) + 15) / 16,
            _ => (QuadIn(x - 10.5f) + 15.75f) / 16
        };
    }

    public static Easing Reverse(Easing easing)
    {
        ArgumentNullException.ThrowIfNull(easing);
        return t => 1 - easing(1 - t);
    }

    /// <summary>Fits each curve into one half of the input and output ranges.</summary>
    public static Easing Combine(Easing first, Easing second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return t => t < 0.5f ? first(2 * t) * 0.5f : (1 + second(2 * t - 1)) * 0.5f;
    }

    private static float Symmetric(Easing easeIn, float t) =>
        t < 0.5f ? easeIn(2 * t) * 0.5f : 1 - easeIn(2 * (1 - t)) * 0.5f;
}
