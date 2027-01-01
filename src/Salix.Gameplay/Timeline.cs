namespace Salix.Gameplay;

/// <summary>Caller-driven playback in seconds. Duration is the length of one leg.</summary>
public struct Timeline
{
    private enum State : byte { Stopped, Running, Paused, Completed }

    private double _phase;
    private State _state;

    public Timeline(float duration, PlaybackMode mode = PlaybackMode.Once)
    {
        Timing.ValidateDuration(duration, nameof(duration));
        if (mode is < PlaybackMode.Once or > PlaybackMode.PingPongLoop)
            throw new ArgumentOutOfRangeException(nameof(mode));
        Duration = duration;
        Mode = mode;
    }

    private readonly bool Repeats => Mode is PlaybackMode.Loop or PlaybackMode.PingPongLoop;
    private readonly double Length => Mode is PlaybackMode.PingPong or PlaybackMode.PingPongLoop ? 2d * Duration : Duration;
    private readonly double Sample => _phase > Duration ? Length - _phase : _phase;

    public float Duration { get; }
    public PlaybackMode Mode { get; }
    public readonly float Position => (float)Sample;
    public readonly float Progress => Duration == 0 ? 0 : (float)(Sample / Duration);
    public readonly bool IsRunning => _state == State.Running;
    public readonly bool IsPaused => _state == State.Paused;
    public readonly bool IsCompleted => _state == State.Completed;

    /// <summary>Direction of travel along the whole path, independent of ping-pong reflection.</summary>
    public bool IsReversed { readonly get; private set; }

    /// <summary>Restarts at the beginning or, for reverse playback, the end of the path.</summary>
    public void Start(bool reverse = false)
    {
        RequireDuration();
        _phase = reverse ? Length : 0;
        IsReversed = reverse;
        _state = State.Running;
    }

    /// <summary>Plays from the current position; true moves forward and false moves backward.</summary>
    public void Play(bool forward) => SetDirection(!forward);

    public void PlayForward() => SetDirection(false);
    public void PlayBackward() => SetDirection(true);

    private void SetDirection(bool reverse)
    {
        RequireDuration();
        if (!Repeats && _phase == (reverse ? 0 : Length))
        {
            if (IsRunning || IsPaused) _state = State.Stopped;
            return;
        }
        IsReversed = reverse;
        _state = State.Running;
    }

    public void Pause()
    {
        if (IsRunning) _state = State.Paused;
    }

    public void Resume()
    {
        if (IsPaused) _state = State.Running;
    }

    public void Stop()
    {
        _phase = 0;
        IsReversed = false;
        _state = State.Stopped;
    }

    /// <summary>Returns true only when a finite path reaches its destination on this step.</summary>
    public bool Update(float dt)
    {
        Timing.ValidateStep(dt);
        if (!IsRunning || dt == 0) return false;

        // Advance from the directed start. Ping-pong is a sampling rule, not a direction change.
        double length = Length;
        double distance = IsReversed ? length - _phase : _phase;
        if (Repeats)
        {
            distance = Timing.Wrap(distance == length ? 0 : distance, dt, length, out _);
        }
        else
        {
            distance = Timing.Advance(distance, dt, length);
            if (distance >= length)
            {
                distance = length;
                _state = State.Completed;
            }
        }
        _phase = IsReversed ? length - distance : distance;
        return IsCompleted;
    }

    private readonly void RequireDuration()
    {
        if (Duration == 0) throw new InvalidOperationException(SR.DurationRequired);
    }
}
