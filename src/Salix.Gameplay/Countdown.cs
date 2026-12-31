namespace Salix.Gameplay;

/// <summary>A one-shot timer in seconds. Construction configures but does not start it.</summary>
public struct Countdown
{
    private double _elapsed;

    public Countdown(float duration)
    {
        Timing.ValidateDuration(duration, nameof(duration));
        Duration = duration;
    }

    public float Duration { get; }
    public readonly float Elapsed => (float)_elapsed;
    public readonly float Remaining => (float)(Duration - _elapsed);
    public readonly float Progress => Duration == 0 ? 0 : (float)(_elapsed / Duration);
    public bool IsRunning { readonly get; private set; }
    public readonly bool IsCompleted => Duration > 0 && _elapsed == Duration;

    public void Start()
    {
        if (Duration == 0) throw new InvalidOperationException(SR.DurationRequired);
        _elapsed = 0;
        IsRunning = true;
    }

    public void Start(float duration)
    {
        this = new Countdown(duration);
        IsRunning = true;
    }

    public void Stop()
    {
        _elapsed = 0;
        IsRunning = false;
    }

    /// <summary>Returns true only on the step that reaches the deadline.</summary>
    public bool Update(float dt)
    {
        Timing.ValidateStep(dt);
        if (!IsRunning) return false;

        _elapsed = Timing.Advance(_elapsed, dt, Duration);
        if (_elapsed < Duration) return false;
        _elapsed = Duration;
        IsRunning = false;
        return true;
    }
}
