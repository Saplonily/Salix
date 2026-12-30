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
}
