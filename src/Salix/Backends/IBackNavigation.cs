namespace Salix;

/// <summary>Optional system back navigation available through <see cref="IPlatformWindow.GetFeature{TFeature}"/>.</summary>
public interface IBackNavigation
{
    /// <summary>
    /// Handles a committed back action on the game thread between frames.
    /// Set to null to leave navigation to the system. Access only on the game thread.
    /// </summary>
    Action? Handler { get; set; }
}
