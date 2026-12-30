using Salix.Collision;
using Salix.EC;

namespace Salix.Sample.Skytrail;

internal sealed class GoalArea : Collider2D
{
    public GoalArea(params ReadOnlySpan<Shape2> shapes) : base(shapes) { }
}

