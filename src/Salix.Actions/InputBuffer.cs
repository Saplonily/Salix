namespace Salix.Actions;

/// <summary>Holds one pending press for a caller-controlled duration in seconds.</summary>
public sealed class InputBuffer
{
    private readonly float _duration;
    private float _remaining;

    public InputBuffer(float duration)
    {
        if (duration is not (> 0 and <= float.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }
        _duration = duration;
    }

    public bool Buffered => _remaining > 0;

    public void Update(bool pressed, float deltaTime)
    {
        if (deltaTime is not (>= 0 and <= float.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        }
        _remaining = pressed ? _duration : Math.Max(0, _remaining - deltaTime);
    }

    public bool Consume()
    {
        bool buffered = Buffered;
        Clear();
        return buffered;
    }

    public void Clear() => _remaining = 0;
}
