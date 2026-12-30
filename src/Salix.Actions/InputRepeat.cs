namespace Salix.Actions;

/// <summary>Triggers immediately on hold, then at most once per update after an initial delay.</summary>
public sealed class InputRepeat
{
    private readonly float _initialDelay;
    private readonly float _interval;
    private float _remaining;
    private bool _held;

    public InputRepeat(float initialDelay, float interval)
    {
        if (initialDelay is not (>= 0 and <= float.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(initialDelay));
        }
        if (interval is not (> 0 and <= float.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(interval));
        }
        _initialDelay = initialDelay;
        _interval = interval;
    }

    public bool Update(bool down, float deltaTime)
    {
        if (deltaTime is not (>= 0 and <= float.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        }
        if (!down)
        {
            Reset();
            return false;
        }
        if (!_held)
        {
            _held = true;
            _remaining = _initialDelay;
            return true;
        }
        _remaining -= deltaTime;
        if (_remaining > 0) return false;
        _remaining = _interval + _remaining % _interval;
        return true;
    }

    public void Reset() => _held = false;
}

