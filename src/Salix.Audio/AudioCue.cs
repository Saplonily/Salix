using System.Collections.Immutable;

namespace Salix.Audio;

public enum AudioSelection
{
    /// <summary>Draws independently on each play, allowing repeats.</summary>
    Random,
    /// <summary>Plays each entry once per shuffled round.</summary>
    Shuffle
}

/// <summary>Chooses a borrowed clip and playback multipliers. Buses sharing a cue share its shuffle order, not a voice budget.</summary>
public sealed class AudioCue
{
    private AudioClip[]? _order;
    private int _next;

    public required ImmutableArray<AudioClip> Clips
    {
        get;
        init
        {
            if (value.IsDefaultOrEmpty)
            {
                throw new ArgumentException(SR.EmptyCue, nameof(Clips));
            }
            foreach (var clip in value)
            {
                ArgumentNullException.ThrowIfNull(clip, nameof(Clips));
            }
            field = value;
        }
    }

    public AudioSelection Selection
    {
        get;
        init => field = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(Selection));
    }

    public (float Min, float Max) PitchRange
    {
        get;
        init
        {
            AudioPlayOptions.ValidatePitch(value.Min);
            AudioPlayOptions.ValidatePitch(value.Max);
            ArgumentOutOfRangeException.ThrowIfLessThan(value.Max, value.Min, nameof(PitchRange));
            field = value;
        }
    } = (1, 1);

    public (float Min, float Max) VolumeRange
    {
        get;
        init
        {
            AudioPlayOptions.ValidateGain(value.Min);
            AudioPlayOptions.ValidateGain(value.Max);
            ArgumentOutOfRangeException.ThrowIfLessThan(value.Max, value.Min, nameof(VolumeRange));
            field = value;
        }
    } = (1, 1);

    internal AudioClip Pick()
    {
        if (Clips.Length == 1) return Clips[0];
        if (Selection == AudioSelection.Random) return Clips[Random.Shared.Next(Clips.Length)];

        if (_order is null || _next == _order.Length)
        {
            var last = _order?[^1];
            _order ??= Clips.ToArray();
            Random.Shared.Shuffle(_order);
            if (_order[0] == last)
            {
                int i = Random.Shared.Next(1, _order.Length);
                (_order[0], _order[i]) = (_order[i], _order[0]);
            }
            _next = 0;
        }
        return _order[_next];
    }

    internal void Advance()
    {
        if (_order is not null) _next++;
    }

    internal AudioPlayOptions Apply(AudioPlayOptions options)
    {
        if (PitchRange == (1, 1) && VolumeRange == (1, 1)) return options;

        float pitch = options.Pitch * Sample(PitchRange);
        float volume = options.Volume * Sample(VolumeRange);
        AudioPlayOptions.ValidatePitch(pitch);
        AudioPlayOptions.ValidateGain(volume);
        return new AudioPlayOptions
        {
            Pitch = pitch,
            Volume = volume,
            Pan = options.Pan,
            Loop = options.Loop,
            FadeIn = options.FadeIn,
            Priority = options.Priority
        };
    }

    private static float Sample((float Min, float Max) range) => range.Min == range.Max
        ? range.Min
        : float.Lerp(range.Min, range.Max, Random.Shared.NextSingle());
}
