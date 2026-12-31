namespace Salix;

/// <summary>Window creation options.</summary>
public sealed class WindowOptions
{
    public string Title { get; set; } = "Salix Application";

    public int Width { get; set; } = 1280;

    public int Height { get; set; } = 720;

    public bool Resizable { get; set; } = true;

    public bool StartVisible { get; set; } = true;

    public bool HighDpi { get; set; } = true;

    /// <summary>Preferred startup mode. A host without mode control can ignore it.</summary>
    public WindowMode Mode
    {
        get;
        set => field = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = WindowMode.Windowed;

    internal WindowOptions Copy() => (WindowOptions)MemberwiseClone();
}
