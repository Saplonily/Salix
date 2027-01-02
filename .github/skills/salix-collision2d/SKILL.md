---
name: salix-collision2d
description: Use for changes to Salix 2D collision geometry or its Salix.EC.2D integration, including Segment2, Box2, Circle2, Capsule2, OrientedBox2, RoundedBox2, Shape2, intersections, overlap, penetration, casts, raycasts, SafePosition, Collider2D, and typed scene queries.
---

# Salix 2D collision

Read `docs\arch\collision.md` and `docs\modules\collision-2d.md` before changing contracts.

## Geometry boundary

- `Salix.Collision2D` is a .NET-only library in the `Salix.Collision` namespace. Keep scene indexes, update scheduling, automatic collision response, and game rules out of it.
- `Box2`, `Circle2`, `Capsule2`, `OrientedBox2` and `RoundedBox2` implicitly convert to `Shape2`. Keep the kind outside the nested union. Reuse the `Shape2` overloads rather than enumerating every concrete pair. Multiple shapes form a union, not one solid bounding box.
- `Segment2` is a closed segment, not a `Shape2`. `Intersects` includes endpoints, tangency, containment and collinear overlap; coincident endpoints denote a point. `Overlaps` requires positive area. A zero-radius capsule is empty, while coincident endpoints with positive radius form a disk.
- `Box2` takes position and size; `FromMinMax` and `FromCenter` are explicit alternatives. `OrientedBox2` takes center, size and radians. `RoundedBox2` clamps a finite nonnegative radius to half the shorter outer side. Box containment is half-open in local axes. Circular and positively rounded boundaries are excluded by `Contains`.
- Broad-phase bounds must follow narrow-phase translation: move circle and oriented box centers or capsule endpoints before computing extents. Translating precomputed local bounds can round inward. Single-shape pairs do not need a duplicate bounds test in overlap queries.

## Sweeps and rays

- Casts translate at fixed orientation and size. Zero displacement and tangency do not hit. Starting contact blocks inward motion; initial overlap blocks further penetration but permits escape or tangential motion. Use `ComputePenetration` for a single pair when deliberate separation is needed.
- `src\Modules\Salix.Collision2D\ContactRegion.Core.cs` combines symmetric core segments and adds disk radii. Four distinct directions bound the core at eight vertices. Preserve axis-aligned fast paths, open half-plane clipping, and arc limits at adjacent edges.
- Compare hit times in `double`. Keep geometric `Fraction` distinct from `SafePosition`: reapplying a float fraction can introduce penetration when entity position and local geometry are rounded separately. Check the actual translated shapes against eligible targets, including a full step that only overlaps after rounding. Return a position in the caller's input coordinate space, without a global epsilon, and do not attempt to resolve pre-existing overlaps.
- `Raycast` ignores shapes that strictly contain the origin by default. `hitFromInside: true` returns fraction zero and a zero normal. Boundary origins are classified by entry direction, not by half-open containment.

## Scene queries

- `Collider2D` is a composable, independently queryable region attached only to `Entity2D`; there is no default collider. It owns its local shapes, stores one inline, allows zero shapes, and updates `LocalBounds` when shapes are replaced. Use derived types for capabilities like `SolidCollider` or `GoalArea`, not to encode the identity of the entire game object.
- Candidate enumeration uses live `GetComponents<T>()` views, not a separate spatial index. Query current shapes, positions, and `Collidable`; do not bind collision to `Active` or `Visible` or automatically exclude the caller. Apply read-only predicates before selecting the nearest Cast/Raycast hit. `TState` overloads support static delegates without captures, and filters may run more than once.
- `Overlap` borrows shape spans through a `ref struct` query with independent enumerators. It has no hit-order guarantee and yields each collider at most once. `Any` and `FirstOrDefault` short-circuit; `Collect` clears and refills a caller-owned list. Do not rely on iteration after changing geometry or membership; collect references first when needed.

## Changes and validation

Test positive-area boundaries, initial contact and overlap, mixed shape pairs, compound results, and representable world positions. For EC integration, test the public results with live shape and position changes, filter-before-nearest behavior, and independent nested enumeration. `samples\Games\Skytrail\Shared` demonstrates player-owned query geometry and game-owned movement response.

```powershell
dotnet test --project tests\Salix.Tests\Salix.Tests.csproj --filter 'FullyQualifiedName~Collision2DTests|FullyQualifiedName~SceneCollisionTests'
```
