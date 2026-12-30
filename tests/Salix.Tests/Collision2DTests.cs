using System.Numerics;
using Salix.Collision;

namespace Salix.Tests;

[TestClass]
public sealed class Collision2DTests
{
    [TestMethod]
    public void Primitives_HaveExplicitEdgesAndClampContractionAtTheCenter()
    {
        var box = Box2.FromMinMax(new Vector2(1, 2), new Vector2(11, 22));
        Assert.IsTrue(box.Contains(box.Min));
        Assert.IsFalse(box.Contains(new Vector2(box.Right, 3)));
        Assert.IsFalse(box.Contains(new Vector2(2, box.Bottom)));
        Assert.AreEqual(box, Box2.FromCenter(new Vector2(6, 12), new Vector2(10, 20)));
        Assert.AreEqual(new Box2(-1, 0, 14, 24), box.Inflated(2));
        Assert.AreEqual(new Box2(6, 8, 0, 8), box.Inflated(-6));
        Assert.AreEqual(new Box2(box.Center, default), box.Inflated(-12));
        var circle = new Circle2(new Vector2(4, 5), 2);
        Assert.IsTrue(circle.Contains(circle.Center));
        Assert.IsFalse(circle.Contains(new Vector2(6, 5)));
        Shape2 shape = circle;
        Assert.AreEqual(new Box2(3, 3, 4, 4), shape.Translated(Vector2.UnitX).Bounds);
        Assert.ThrowsExactly<InvalidOperationException>(() => shape.AsBox());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Box2(0, 0, -1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Circle2(default, -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => box.Inflated(float.PositiveInfinity));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Box2(new Vector2(float.NaN), Vector2.One));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Collision2D.Raycast(default, new Vector2(float.NaN), box, out _));
    }

    [TestMethod]
    public void Segments_IncludeSharedEndpointsCollinearPartsAndSinglePoints()
    {
        Segment2 line = new(default, new Vector2(4, 3));
        Vector2 point = new(0.5f, 3.5f);
        Assert.AreEqual(new Vector2(2, 1.5f), line.ClosestPoint(point));
        Assert.AreEqual(2.5f, line.DistanceTo(point));
        Assert.AreEqual(line.End, line.ClosestPoint(new Vector2(10, 10)));
        Assert.IsTrue(Collision2D.Intersects(line, new Segment2(line.End, point)));
        Assert.IsTrue(Collision2D.Intersects(line, new Segment2(line.End * 2, line.End * 0.5f)));
        Assert.IsFalse(Collision2D.Intersects(line, line.Translated(line.End * 2)));
        Assert.IsTrue(Collision2D.Intersects(line, new Segment2(new Vector2(0, 3), new Vector2(4, 0))));
        Segment2 single = new(line.End, line.End);
        Assert.AreEqual(Vector2.Zero, single.Direction);
        Assert.AreEqual(line.End, single.ClosestPoint(default));
        Assert.IsTrue(Collision2D.Intersects(single, line));
        Assert.IsFalse(Collision2D.Intersects(single, single.Translated(Vector2.UnitY)));
    }

    [TestMethod]
    public void SegmentIntersection_IsClosedAndDoesNotRequireEnteringAnArea()
    {
        Box2 box = new(0, 0, 4, 4);
        Segment2 edge = new(new Vector2(-1, 4), new Vector2(6, 4));
        Assert.IsTrue(Collision2D.Intersects(edge, box));
        Assert.IsTrue(Collision2D.Intersects(new Circle2(box.Center, 2), edge));
        Assert.IsFalse(Collision2D.Raycast(edge.Start, edge.End - edge.Start, box, out _));
        Assert.IsTrue(Collision2D.Intersects(new Segment2(Vector2.One, box.Center), box));
        Assert.IsFalse(Collision2D.Intersects(edge, new Circle2(edge.Start, 0)));
        Assert.IsFalse(Collision2D.Intersects(new Segment2(default, default), new RoundedBox2(box, 1)));
    }

    [TestMethod]
    public void RoundedBoxes_KeepOuterBoundsAndClampCornersToTheShorterSide()
    {
        Box2 bounds = new(-4, -2, 8, 4);
        RoundedBox2 pill = new(bounds, 100);
        Assert.AreEqual(2f, pill.Radius);
        Assert.IsTrue(pill.Contains(new Vector2(-3, 1)));
        Assert.IsFalse(pill.Contains(bounds.Min));
        Assert.IsTrue(new RoundedBox2(bounds, 0).Contains(bounds.Min));
        Assert.IsFalse(Collision2D.Overlaps(pill, new Box2(-4, -2, 0.5f, 0.5f)));
        Assert.IsFalse(Collision2D.Raycast(new Vector2(-8, -2), new Vector2(16, 0), pill, out _));
        Assert.IsTrue(Collision2D.Cast(new Circle2(new Vector2(-8, 0), 1), new Vector2(10, 0), pill, out var hit));
        Assert.AreEqual(0.3f, hit.Fraction);
        Assert.AreEqual(-Vector2.UnitX, hit.Normal);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new RoundedBox2(bounds, -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new RoundedBox2(bounds, float.PositiveInfinity));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new OrientedBox2(default, Vector2.One, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Capsule2(default, -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new Segment2(default, new Vector2(float.NaN)));
    }

    [TestMethod]
    public void Capsules_DistinguishObliqueSidesRoundCapsAndCollapsedSegments()
    {
        Capsule2 capsule = new(default, new Vector2(8, 6), 2);
        Circle2 circle = new(new Vector2(1, 7), 0.5f);
        Vector2 motion = new(3, -4);
        Assert.IsTrue(Collision2D.Cast(circle, motion, capsule, out var side));
        Assert.AreEqual(0.5f, side.Fraction);
        Assert.AreEqual(new Vector2(-0.6f, 0.8f), side.Normal);
        Assert.IsFalse(Collision2D.Overlaps(circle.Translated(side.SafePosition), capsule));
        Assert.IsTrue(Collision2D.Cast(capsule, -motion, circle, out var reverse));
        Assert.AreEqual(-side.Normal, reverse.Normal);
        Capsule2 cap = new(new Vector2(8, 4), new Vector2(12, 7), 5);
        Assert.IsTrue(Collision2D.Raycast(default, new Vector2(10, 0), cap, out var arc));
        Assert.AreEqual(0.5f, arc.Fraction);
        Assert.AreEqual(new Vector2(-0.6f, -0.8f), arc.Normal);
        Assert.IsFalse(Collision2D.Raycast(-Vector2.UnitY, new Vector2(10, 0), cap, out _));
        Assert.IsTrue(Collision2D.ComputePenetration(new Capsule2(default, default, 1), capsule, out var point));
        Assert.AreEqual(3f, point.Depth);
        Assert.IsFalse(Collision2D.Overlaps(new Capsule2(capsule.Segment, 0), capsule));
    }

    [TestMethod]
    public void CapsulePairs_HandleParallelContactAndEquallyShortExits()
    {
        Vector2 axis = new(4, 3), normal = new(-3, 4);
        Capsule2 a = new(-axis, axis, 2.5f);
        Capsule2 b = a.Translated(normal);
        Assert.IsFalse(Collision2D.Overlaps(a, b));
        Assert.IsTrue(Collision2D.Cast(a, normal, b, out var hit));
        Assert.AreEqual(0f, hit.Fraction);
        Assert.IsFalse(Collision2D.Cast(a, axis, b, out _));
        Assert.IsFalse(Collision2D.Cast(a, -normal, b, out _));
        Capsule2 crossed = new(-normal, normal, 2.5f);
        Assert.IsTrue(Collision2D.ComputePenetration(a, crossed, out var separation));
        Assert.AreEqual(10f, separation.Depth);
        Assert.IsFalse(Collision2D.Cast(a, axis, crossed, out _));
        Capsule2 offset = crossed.Translated(axis);
        Assert.IsTrue(Collision2D.Cast(a, axis, offset, out var deeper));
        Assert.AreEqual(0f, deeper.Fraction);
        Assert.IsFalse(Collision2D.Cast(a, -axis, offset, out _));
    }

    [TestMethod]
    public void OrientedBoxes_ClipAgainstRealEdgesRatherThanAxisAlignedBounds()
    {
        OrientedBox2 diamond = new(default, new Vector2(2), MathF.PI / 4);
        Box2 corner = new(1, 1, 1, 1);
        Assert.IsTrue(Collision2D.Overlaps(diamond.Bounds, corner));
        Assert.IsFalse(Collision2D.Overlaps(diamond, corner));
        Assert.IsFalse(diamond.Contains(corner.Min));
        Assert.IsTrue(Collision2D.Raycast(new Vector2(-3, 0.5f), new Vector2(3, 0), diamond, out var ray));
        Assert.AreEqual(0.5f - MathF.Sqrt(2), ray.Position.X, 0.000001f);
        Assert.AreEqual(Vector2.Normalize(new Vector2(-1, 1)), ray.Normal);
        Assert.IsTrue(Collision2D.Cast(corner, -Vector2.One, diamond, out var hit));
        Assert.AreEqual(1 - MathF.Sqrt(0.5f), hit.Fraction, 0.000001f);
        Assert.IsFalse(Collision2D.Overlaps(corner.Translated(hit.SafePosition), diamond));
        Assert.IsFalse(Collision2D.Raycast(default, Vector2.One, diamond, out _));
        Assert.IsTrue(Collision2D.Raycast(default, Vector2.One, diamond, out var inside, hitFromInside: true));
        Assert.AreEqual(Vector2.Zero, inside.Normal);
    }

    [TestMethod]
    public void QuarterTurns_KeepSlidingContactAndRotatedPairSweepsSymmetric()
    {
        OrientedBox2 wall = new(default, new Vector2(8, 2), MathF.PI / 2);
        Segment2 along = new(new Vector2(1, -6), new Vector2(1, 6));
        Assert.IsTrue(Collision2D.Intersects(along, wall));
        Assert.IsFalse(Collision2D.Raycast(along.Start, along.End - along.Start, wall, out _));
        OrientedBox2 body = new(new Vector2(-4, 0), new Vector2(2), MathF.PI / 4);
        Vector2 motion = new(8, 0);
        Assert.IsTrue(Collision2D.Cast(body, motion, wall, out var hit));
        Assert.AreEqual((3 - MathF.Sqrt(2)) / 8, hit.Fraction, 0.000001f);
        Assert.AreEqual(-Vector2.UnitX, hit.Normal);
        Assert.IsTrue(Collision2D.Cast(wall, -motion, body, out var reverse));
        Assert.AreEqual(hit.Fraction, reverse.Fraction);
        Assert.AreEqual(-hit.Normal, reverse.Normal);
    }

    [TestMethod]
    public void Overlap_RequiresPositiveAreaAndChecksTheUnionNotItsBounds()
    {
        Box2 box = new(0, 0, 4, 4);
        Circle2 circle = new(new Vector2(7, 8), 5);
        Assert.IsFalse(Collision2D.Overlaps(box, box.Translated(new Vector2(4, 0))));
        Assert.IsFalse(Collision2D.Overlaps(box, circle));
        Assert.IsTrue(Collision2D.Overlaps(circle.Translated(-Vector2.UnitX), box));
        Assert.IsFalse(Collision2D.Overlaps(circle, circle.Translated(new Vector2(0, 10))));
        Assert.IsFalse(Collision2D.Overlaps(new Circle2(box.Center, 0), box));
        Assert.IsFalse(Collision2D.Overlaps(new Box2(1, 1, 0, 2), box));
        Assert.IsFalse(Collision2D.Overlaps(box, []));
        ReadOnlySpan<Shape2> shapes = [box, circle];
        Assert.IsFalse(Collision2D.Overlaps(shapes, new Box2(10, 0, 2, 1)));
        Assert.IsTrue(Collision2D.Overlaps(shapes, [new Box2(10, 0, 2, 1), new Circle2(circle.Center, 1)]));
    }

    [TestMethod]
    public void Penetration_SeparatesTheFirstShapeEvenWhenContained()
    {
        Box2 outer = new(0, 0, 12, 10);
        Circle2 inner = new(new Vector2(2, 5), 1);
        Assert.IsTrue(Collision2D.ComputePenetration(inner, outer, out var separation));
        Assert.AreEqual(new Vector2(-3, 0), separation.Translation);
        Assert.IsFalse(Collision2D.Overlaps(inner.Translated(separation.Translation), outer));
        Assert.IsTrue(Collision2D.ComputePenetration(outer, inner, out var reverse));
        Assert.AreEqual(-separation.Translation, reverse.Translation);
        Assert.IsTrue(Collision2D.ComputePenetration(new Box2(9, 2, 1, 5), outer, out var contained));
        Assert.AreEqual(new Vector2(3, 0), contained.Translation);
        Assert.IsTrue(Collision2D.ComputePenetration(inner, inner, out var coincident));
        Assert.AreEqual(2f, coincident.Depth);
        Assert.AreEqual(1f, coincident.Normal.Length());
        Assert.IsFalse(Collision2D.ComputePenetration(inner, inner.Translated(new Vector2(2, 0)), out _));
    }

    [TestMethod]
    public void Cast_OnlyReportsEntryIncludingFirstOrLastInstant()
    {
        Box2 body = new(0, 0, 2, 2);
        Box2 wall = new(2, 0, 1, 5);
        Assert.IsTrue(Collision2D.Cast(body, Vector2.UnitX, wall, out var touching));
        Assert.AreEqual(0f, touching.Fraction);
        Assert.AreEqual(-Vector2.UnitX, touching.Normal);
        Assert.IsFalse(Collision2D.Cast(body, -Vector2.UnitX, wall, out _));
        Assert.IsFalse(Collision2D.Cast(body, Vector2.UnitY, wall, out _));
        Assert.IsFalse(Collision2D.Cast(body, default, wall, out _));
        Assert.IsFalse(Collision2D.Cast(default(Box2), Vector2.UnitX, wall, out _));
        Assert.IsFalse(Collision2D.Cast(body, new Vector2(2, -4), wall.Translated(Vector2.UnitX), out _));
        Assert.IsTrue(Collision2D.Cast(body, Vector2.One, wall.Translated(new Vector2(1, 3)), out var endpoint));
        Assert.AreEqual(1f, endpoint.Fraction);
        Assert.AreEqual(-Vector2.UnitX, endpoint.Normal);
        Assert.IsTrue(Collision2D.Cast(body, new Vector2(1000, 0), wall.Translated(new Vector2(10, 0)), out var fast));
        Assert.AreEqual(0.01f, fast.Fraction);
        Assert.AreEqual(new Vector2(10, 0), fast.SafePosition);
    }

    [TestMethod]
    public void Cast_InitialOverlapOnlyBlocksDeeperMotion()
    {
        Box2 body = new(0, 0, 4, 4);
        Box2 wall = new(3, -1, 3, 6);
        Assert.IsTrue(Collision2D.Cast(body, Vector2.UnitX, wall, out var hit));
        Assert.AreEqual(0f, hit.Fraction);
        Assert.AreEqual(Vector2.Zero, hit.SafePosition);
        Assert.IsFalse(Collision2D.Cast(body, Vector2.UnitY, wall, out _));
        Assert.IsFalse(Collision2D.Cast(body, -Vector2.UnitX, wall, out _));
        Assert.IsTrue(Collision2D.Cast(body, default, new Vector2(-4, 0), [wall, new Box2(-3, 0, 1, 4)], out var exit));
        Assert.AreEqual(0.5f, exit.Fraction);
        Assert.AreEqual(1, exit.ShapeIndex);
        Circle2 circle = new(default, 2);
        Assert.IsFalse(Collision2D.Cast(circle, Vector2.One, circle, out _));
        Assert.IsFalse(Collision2D.Cast(body, -Vector2.One, body, out _));
        Assert.IsTrue(Collision2D.Cast(circle, Vector2.One, circle.Translated(Vector2.One), out _));
    }

    [TestMethod]
    public void Cast_CircularCornersRespectTheArcNotTheExpandedBox()
    {
        Circle2 circle = new(default, 5);
        Box2 box = new(8, 4, 4, 3);
        Vector2 motion = new(10, 0);
        Assert.IsFalse(Collision2D.Cast(circle, new Vector2(4, 0), box, out _));
        Assert.IsFalse(Collision2D.Cast(circle, motion, box.Translated(Vector2.UnitY), out _));
        Assert.IsTrue(Collision2D.Cast(circle, motion, box, out var arc));
        Assert.AreEqual(0.5f, arc.Fraction);
        Assert.AreEqual(new Vector2(-0.6f, -0.8f), arc.Normal);
        Assert.IsTrue(Collision2D.Cast(box, -motion, circle, out var reverse));
        Assert.AreEqual(-arc.Normal, reverse.Normal);
        Assert.AreEqual(arc.Fraction, reverse.Fraction);
        Assert.IsTrue(Collision2D.Cast(circle, motion, new Circle2(new Vector2(9, 0), 2), out var disk));
        Assert.AreEqual(0.2f, disk.Fraction);
        Assert.AreEqual(-Vector2.UnitX, disk.Normal);
        Assert.IsFalse(Collision2D.Cast(circle, motion, new Circle2(new Vector2(9, 7), 2), out _));
    }

    [TestMethod]
    public void SafePosition_AccountsForRoundingAtTheLocalOriginAcrossRepeatedSteps()
    {
        CheckLanding(new Box2(-1, -1, 2, 1), -0.1f, 0, 3);
        CheckLanding(new Box2(-1, 0, 2, 8), -7.71f, 0.3f, 0.125f);
        CheckLanding(new Box2(-1, 0, 2, 18), 3.288869f, 21.984251f, 0.69538295f);

        static void CheckLanding(Box2 local, float start, float floor, float step)
        {
            Box2 ground = new(-4, floor, 8, 2);
            Vector2 position = new(0, start);
            for (int i = 0; i < 8; i++)
            {
                Assert.IsTrue(Collision2D.Cast(local, position, new Vector2(0, step), ground, out var hit));
                position = hit.SafePosition;
                Box2 landed = local.Translated(position);
                Assert.IsFalse(Collision2D.Overlaps(landed, ground));
                Assert.AreEqual(floor, landed.Bottom, 0.000001f);
            }
        }
    }

    [TestMethod]
    public void Raycast_DistinguishesInsideBoundaryAndTangencyPerPrimitive()
    {
        Box2 box = new(-1, -1, 2, 2);
        Circle2 circle = new(new Vector2(5, 0), 1);
        Vector2 motion = new(8, 0);
        Assert.IsTrue(Collision2D.Raycast(default, motion, [box, circle], out var next));
        Assert.AreEqual(1, next.ShapeIndex);
        Assert.AreEqual(new Vector2(4, 0), next.Position);
        Assert.AreEqual(0.5f, next.Fraction);
        Assert.IsTrue(Collision2D.Raycast(default, motion, [box, circle], out var inside, hitFromInside: true));
        Assert.AreEqual(0f, inside.Fraction);
        Assert.AreEqual(Vector2.Zero, inside.Normal);
        Assert.IsTrue(Collision2D.Raycast(-Vector2.UnitX, motion, box, out var surface, hitFromInside: true));
        Assert.AreEqual(-Vector2.UnitX, surface.Normal);
        Assert.IsFalse(Collision2D.Raycast(-Vector2.UnitX, -motion, box, out _, hitFromInside: true));
        Assert.IsFalse(Collision2D.Raycast(Vector2.UnitY, motion, circle, out _));
        Assert.IsFalse(Collision2D.Raycast(circle.Center, motion, circle, out _));
    }
}
