using System.Numerics;
using Salix.Collision;
using Salix.EC;

namespace Salix.Tests;

[TestClass]
public sealed class SceneCollisionTests
{
    [TestMethod]
    public void Collider_RejectsAnIncompatibleOwnerBeforeAttachmentAndOwnsItsShapes()
    {
        using Scene scene = new();
        var owner = scene.Add(new Entity());
        Collider2D collider = new();
        Assert.ThrowsExactly<InvalidOperationException>(() => owner.Add(collider));
        Assert.IsNull(collider.Entity);
        Assert.AreEqual(0, owner.Components.Count);
        Assert.IsNull(scene.GetComponent<Collider2D>());
        var actor = scene.Add(new Entity2D { Position = new Vector2(10, 0) });
        actor.Add(collider);
        var query = scene.Overlap<Collider2D>(new Box2(10, 0, 2, 2));
        Assert.IsFalse(query.Any());
        Shape2[] shapes = [new Box2(0, 0, 2, 2), new Circle2(new Vector2(-2, 0), 1)];
        collider.SetShapes(shapes);
        shapes[0] = default;
        Assert.IsTrue(query.Any());
        Assert.AreEqual(new Box2(-3, -1, 5, 3), collider.LocalBounds);
        Assert.AreEqual(new Box2(7, -1, 5, 3), collider.GetBoundsAt(actor.Position));
        actor.Position = default;
        Assert.IsFalse(query.Any());
        collider.SetShape(new Box2(9, 0, 2, 2));
        Assert.IsTrue(query.Any());
        collider.SetShapes();
        Assert.IsFalse(query.Any());
        Assert.AreEqual(default, collider.LocalBounds);
    }

    [TestMethod]
    public void Overlap_ReportsEachMatchingRegionOnceAndSupportsNestedEnumeration()
    {
        using Scene scene = new();
        Entity2D actor = scene.Add(new Entity2D { Active = false, Visible = false });
        Box2 body = new(0, 0, 4, 4);
        var first = actor.Add(new Solid(body, new Circle2(body.Center, 1)) { Active = false });
        var second = actor.Add(new Platform(body));
        var other = actor.Add(new Collider2D(body));
        var query = scene.Overlap<Solid>([body, body]);
        List<Solid> collected = [second];
        query.Collect(collected);
        CollectionAssert.AreEquivalent(new Solid[] { first, second }, collected);
        int pairs = 0;
        foreach (var a in query)
        {
            foreach (var b in query)
            {
                pairs++;
            }
        }

        Assert.AreEqual(4, pairs);
        first.Collidable = false;
        Assert.AreSame(second, query.FirstOrDefault());
        Assert.AreSame(other, scene.Overlap<Collider2D, Entity>(body, actor,
            static (hit, owner) => hit.Entity == owner && hit is not Solid).FirstOrDefault());
        Assert.IsFalse(scene.Overlap<Solid>(body, filter: static item => item is not Platform).Any());
        Assert.IsFalse(scene.Overlap<Solid>([]).Any());
        actor.Remove(second);
        query.Collect(collected);
        Assert.AreEqual(0, collected.Count);
    }

    [TestMethod]
    public void OverlapAndCast_UseRealShapesAtHypotheticalPositionsWithoutMovingTheOwner()
    {
        using Scene scene = new();
        var owner = scene.Add(new Entity2D { Position = new Vector2(4, 10) });
        Box2 tile = new(0, 0, 4, 4);
        var floor = owner.Add(new Solid(tile, tile.Translated(new Vector2(4, 0)), tile.Translated(new Vector2(16, 0))));
        Box2 player = new(-1, -2, 2, 2);
        Assert.IsFalse(scene.Overlap<Solid>(player, new Vector2(15, 11)).Any());
        Assert.IsTrue(scene.Overlap<Solid>(player, new Vector2(21, 11)).Any());
        Assert.IsFalse(scene.Cast<Solid>(player, new Vector2(6, 10), new Vector2(5, 0), out _));
        Assert.IsTrue(scene.Cast<Solid>([player.Translated(new Vector2(0, -2)), player],
            new Vector2(10, 5), new Vector2(0, 10), out var hit));
        Assert.AreSame(floor, hit.Collider);
        Assert.AreEqual(1, hit.MovingShapeIndex);
        Assert.AreEqual(1, hit.ShapeIndex);
        Assert.AreEqual(new Vector2(10, 10), hit.SafePosition);
        Assert.AreEqual(new Vector2(4, 10), owner.Position);
    }

    [TestMethod]
    public void Overlap_TranslatesCircleCentersBeforeTestingCompoundBounds()
    {
        using Scene scene = new();
        var owner = scene.Add(new Entity2D { Position = new Vector2(-100, 0) });
        Circle2 circle = new(new Vector2(100, 0), 0.1f);
        var region = owner.Add(new Solid(circle, new Box2(0, 0, 1, 1)));
        Box2 edge = new(0.099999f, -0.02f, 0.1f, 0.04f);
        Assert.IsTrue(Collision2D.Overlaps(circle.Translated(owner.Position), edge));
        Assert.AreSame(region, scene.Overlap<Solid>(edge).FirstOrDefault());
    }

    [TestMethod]
    public void MixedShapes_UseTranslatedGeometryForCompoundBoundsAndNearestHits()
    {
        using Scene scene = new();
        var owner = scene.Add(new Entity2D { Position = new Vector2(-100, 0) });
        Capsule2 capsule = new(new Vector2(100, 0), new Vector2(100, 1), 0.1f);
        OrientedBox2 diamond = new(new Vector2(105, 0), new Vector2(2), MathF.PI / 4);
        var region = owner.Add(new Solid(diamond, capsule));
        Box2 edge = new(0.099999f, -0.02f, 0.1f, 0.04f);
        Assert.AreSame(region, scene.Overlap<Solid>(edge).FirstOrDefault());
        Assert.IsTrue(scene.Raycast<Solid>(new Vector2(2, 0), new Vector2(6, 0), out var ray));
        Assert.AreEqual(0, ray.ShapeIndex);
        Assert.AreEqual(5 - MathF.Sqrt(2), ray.Position.X, 0.000001f);
        RoundedBox2 body = new(new Box2(-1, -1, 2, 2), 0.25f);
        Assert.IsTrue(scene.Cast<Solid>(body, new Vector2(-4, 0), new Vector2(10, 0), out var cast));
        Assert.AreEqual(1, cast.ShapeIndex);
        Assert.AreEqual(-1.1f, cast.SafePosition.X, 0.000001f);
        Assert.IsFalse(scene.Overlap<Solid>(body, cast.SafePosition).Any());
        region.SetShape(diamond);
        Assert.IsTrue(scene.Overlap<Solid>(body, new Vector2(5, 0)).Any());
        owner.Position = default;
        Assert.IsFalse(scene.Overlap<Solid>(body, new Vector2(5, 0)).Any());
    }

    [TestMethod]
    public void CastAndRaycast_FilterBeforeSelectingTheNearestEnabledTarget()
    {
        using Scene scene = new();
        Box2 wall = new(0, -1, 1, 2);
        var far = scene.Add(new Entity2D { Position = new Vector2(20, 0) }).Add(new Solid(wall));
        var mid = scene.Add(new Entity2D { Position = new Vector2(10, 0) }).Add(new Platform(wall));
        var near = scene.Add(new Entity2D { Position = new Vector2(4, 0) }).Add(new Solid(wall));
        Vector2 motion = new(30, 0);
        Assert.IsTrue(scene.Cast<Solid, Solid>(wall, default, motion, out var cast, near,
            static (item, ignore) => item != ignore));
        Assert.AreSame(mid, cast.Collider);
        Assert.AreEqual(new Vector2(9, 0), cast.SafePosition);
        Assert.IsTrue(scene.Raycast<Solid>(default, motion, out var ray, filter: item => item != near));
        Assert.AreSame(mid, ray.Collider);
        Assert.AreEqual(new Vector2(10, 0), ray.Position);
        mid.Collidable = false;
        Assert.IsTrue(scene.Raycast<Solid, Solid>(default, motion, out ray, near, static (item, ignore) => item != ignore));
        Assert.AreSame(far, ray.Collider);
        Assert.IsTrue(scene.Cast<Solid>(wall, motion, out cast));
        Assert.AreSame(near, cast.Collider);
        Assert.IsTrue(scene.Raycast<Solid>(new Vector2(4.5f, 0), motion, out ray, hitFromInside: true));
        Assert.AreSame(near, ray.Collider);
        Assert.AreEqual(Vector2.Zero, ray.Normal);
    }

    private class Solid : Collider2D
    {
        public Solid(params ReadOnlySpan<Shape2> shapes) : base(shapes) { }
    }

    private sealed class Platform : Solid
    {
        public Platform(Shape2 shape) : base(shape) { }
    }
}
