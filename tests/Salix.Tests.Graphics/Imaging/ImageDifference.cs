namespace Salix.Tests.Graphics;

/// <summary>Outcome of comparing a rendered frame with a reference image.</summary>
/// <param name="Width">Width of both images.</param>
/// <param name="Height">Height of both images.</param>
/// <param name="DifferingPixels">Pixels whose largest channel difference exceeds the tolerance.</param>
/// <param name="MaxChannelDifference">Largest single channel difference over the whole image.</param>
/// <param name="MeanChannelDifference">Mean channel difference over the whole image.</param>
/// <param name="DiffImage">Visualization: matching pixels dimmed, differing pixels red.</param>
internal sealed record ImageDifference(
    int Width,
    int Height,
    int DifferingPixels,
    int MaxChannelDifference,
    double MeanChannelDifference,
    RenderedImage DiffImage)
{
    public int TotalPixels => Width * Height;

    public double DifferenceRatio => TotalPixels == 0 ? 0.0 : DifferingPixels / (double)TotalPixels;
}

