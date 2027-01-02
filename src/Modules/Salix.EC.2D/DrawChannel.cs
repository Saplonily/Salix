using System.Numerics;
using Salix.Rendering;

namespace Salix.EC;

/// <summary>An identity shared by entities drawn in the same Draw2D call.</summary>
public sealed class DrawChannel
{
    public static DrawChannel Default { get; } = new();
}

