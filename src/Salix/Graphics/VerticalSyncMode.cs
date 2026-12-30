namespace Salix;

/// <summary>Vertical synchronization mode.</summary>
public enum VerticalSyncMode
{
    Off = 0,
    On = 1,

    /// <summary>Requests adaptive synchronization, falling back to <see cref="On"/> when unavailable.</summary>
    Adaptive = 2
}

