using System.Numerics;
using Salix.Rendering;

namespace Salix.EC;

/// <summary>Implement on a component to draw as part of its entity's default draw.</summary>
public interface IDraw2D
{
    bool Visible { get; }
    void Draw(Canvas2D canvas);
}

