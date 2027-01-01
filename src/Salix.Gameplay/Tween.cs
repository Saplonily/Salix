using System.Numerics;

namespace Salix.Gameplay;

/// <summary>Playback with both normalized progress and an unclamped eased amount.</summary>
public struct Tween
{
    private Timeline _timeline;
    private readonly Easing? _easing;

    public Tween(float duration, Easing? easing = null, PlaybackMode mode = PlaybackMode.Once)
    {
        _timeline = new Timeline(duration, mode);
        _easing = easing;
    }

    public readonly Easing Easing => _easing ?? Ease.Linear;
    public readonly float Eased => Easing(Progress);
    public readonly float Duration => _timeline.Duration;
    public readonly PlaybackMode Mode => _timeline.Mode;
    public readonly float Position => _timeline.Position;
    public readonly float Progress => _timeline.Progress;
    public readonly bool IsRunning => _timeline.IsRunning;
    public readonly bool IsPaused => _timeline.IsPaused;
    public readonly bool IsCompleted => _timeline.IsCompleted;
    public readonly bool IsReversed => _timeline.IsReversed;

    public void Start(bool reverse = false) => _timeline.Start(reverse);
    public void Play(bool forward) => _timeline.Play(forward);
    public void PlayForward() => _timeline.PlayForward();
    public void PlayBackward() => _timeline.PlayBackward();
    public void Pause() => _timeline.Pause();
    public void Resume() => _timeline.Resume();
    public void Stop() => _timeline.Stop();
    public bool Update(float dt) => _timeline.Update(dt);

    public static Tween<float> FromTo(float from, float to, float duration, Easing? easing = null, PlaybackMode mode = PlaybackMode.Once)
        => new(from, to, duration, float.Lerp, easing, mode);

    public static Tween<double> FromTo(double from, double to, float duration, Easing? easing = null, PlaybackMode mode = PlaybackMode.Once)
        => new(from, to, duration, static (a, b, t) => double.Lerp(a, b, t), easing, mode);

    public static Tween<Vector2> FromTo(Vector2 from, Vector2 to, float duration, Easing? easing = null, PlaybackMode mode = PlaybackMode.Once)
        => new(from, to, duration, Vector2.Lerp, easing, mode);

    public static Tween<Vector3> FromTo(Vector3 from, Vector3 to, float duration, Easing? easing = null, PlaybackMode mode = PlaybackMode.Once)
        => new(from, to, duration, Vector3.Lerp, easing, mode);

    public static Tween<Vector4> FromTo(Vector4 from, Vector4 to, float duration, Easing? easing = null, PlaybackMode mode = PlaybackMode.Once)
        => new(from, to, duration, Vector4.Lerp, easing, mode);

    public static Tween<Quaternion> FromTo(Quaternion from, Quaternion to, float duration, Easing? easing = null, PlaybackMode mode = PlaybackMode.Once)
        => new(from, to, duration, Quaternion.Slerp, easing, mode);
}
