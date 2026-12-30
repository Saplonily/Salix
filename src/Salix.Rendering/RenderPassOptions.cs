using System.Drawing;
using System.Numerics;

namespace Salix.Rendering;

/// <summary>Specifies which color contents are needed before and after a pass.</summary>
public readonly record struct RenderPassOptions
{
    private RenderPassOptions(InitialAction initialColorAction, ClearColor? clearColor)
    {
        InitialColorAction = initialColorAction;
        ClearColor = clearColor;
        FinalColorAction = FinalAction.Read;
    }

    public static RenderPassOptions Clear(ClearColor color) => new(InitialAction.Clear, color);
    public static RenderPassOptions Load => new(InitialAction.Keep, null);
    public static RenderPassOptions DontCare => new(InitialAction.Discard, null);

    public ClearColor? ClearColor { get; }
    public InitialAction InitialColorAction { get; }
    public FinalAction FinalColorAction { get; init; }

    internal ClearColor? PremultipliedClearColor => ClearColor is ClearColor color
        ? new ClearColor(color.Red * color.Alpha, color.Green * color.Alpha, color.Blue * color.Alpha, color.Alpha)
        : null;
}

