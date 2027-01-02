namespace Salix.Audio;

public enum AudioLoadMode
{
    Decoded = 0,
    Compressed = 1,
    Streaming = 2
}

public enum VoiceOverflow
{
    RejectNew,
    StopOldest,
    StopLowestPriority
}

public sealed class AudioPlayOptions
{
    /// <summary>Repeats the entire clip from its beginning. Set before playback to include the first buffered pages.</summary>
    public bool Loop { get; init; }
    public float Volume { get; init; } = 1;
    public float Pitch { get; init; } = 1;
    public float Pan { get; init; }
    public TimeSpan FadeIn { get; init; }
    public int Priority { get; init; }

    internal void Validate()
    {
        ValidateGain(Volume);
        ValidatePitch(Pitch);
        ValidatePan(Pan);
        ArgumentOutOfRangeException.ThrowIfLessThan(FadeIn, TimeSpan.Zero);
    }

    internal static void ValidateGain(float value)
    {
        if (!float.IsFinite(value) || value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }
    }

    internal static void ValidatePitch(float value)
    {
        if (!float.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }
    }

    internal static void ValidatePan(float value)
    {
        if (!(value >= -1 && value <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }
    }
}
