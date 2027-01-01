namespace Salix.Gameplay;

public delegate T Interpolator<T>(T from, T to, float amount);

/// <summary>Samples a pair of values using an eased timeline.</summary>
public struct Tween<T>
{
    private Tween _tween;
    private readonly Interpolator<T>? _interpolator;

    public Tween(T from, T to, float duration, Interpolator<T> interpolator,
        Easing? easing = null, PlaybackMode mode = PlaybackMode.Once)
    {
        ArgumentNullException.ThrowIfNull(interpolator);
        _tween = new Tween(duration, easing, mode);
        _interpolator = interpolator;
        From = from;
        To = to;
    }

    public T From { readonly get; private set; }
    public T To { readonly get; private set; }
    public readonly T Value => _interpolator is null ? default! : _interpolator(From, To, Eased);
    public readonly Easing Easing => _tween.Easing;
    public readonly float Eased => _tween.Eased;
    public readonly float Duration => _tween.Duration;
    public readonly PlaybackMode Mode => _tween.Mode;
    public readonly float Position => _tween.Position;
    public readonly float Progress => _tween.Progress;
    public readonly bool IsRunning => _tween.IsRunning;
    public readonly bool IsPaused => _tween.IsPaused;
    public readonly bool IsCompleted => _tween.IsCompleted;
    public readonly bool IsReversed => _tween.IsReversed;

    public void SetRange(T from, T to)
    {
        From = from;
        To = to;
    }

    public void Start(bool reverse = false) => _tween.Start(reverse);
    public void Play(bool forward) => _tween.Play(forward);
    public void PlayForward() => _tween.PlayForward();
    public void PlayBackward() => _tween.PlayBackward();
    public void Pause() => _tween.Pause();
    public void Resume() => _tween.Resume();
    public void Stop() => _tween.Stop();
    public bool Update(float dt) => _tween.Update(dt);
}
