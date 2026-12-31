namespace Salix;

/// <summary>Graphics device options.</summary>
public sealed class GraphicsOptions
{
    public VerticalSyncMode VerticalSync { get; set; } = VerticalSyncMode.On;

    public bool EnableDebugLayer { get; set; } = false;

    public bool UseSrgbBackbuffer { get; set; } = true;

    public int DepthBits { get; set; } = 24;

    public int StencilBits { get; set; } = 8;

    internal GraphicsOptions Copy() => (GraphicsOptions)MemberwiseClone();
}

