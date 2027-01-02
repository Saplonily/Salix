using System.Numerics;
using Salix.Actions;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class Runner : Entity2D
{
    private const float Speed = 146;
    private const float JumpSpeed = 354;
    private const float Gravity = 920;
    private readonly InputBuffer _jumpBuffer = new(0.1f);
    private SolidCollider? _floor;
    private float _verticalSpeed;
    private float _grace;
    private int _facing;
    private float _stride;

    // Position is the midpoint between the runner's feet.
    private static readonly Box2 Body = new(-7, -20, 14, 20);
    public Box2 Bounds => Body.Translated(Position);

    public bool Grounded => _floor is not null;

    public Runner(Vector2 start) => Respawn(start);

    public void Respawn(Vector2 position, int facing = 1)
    {
        Position = position;
        _floor = null;
        _jumpBuffer.Clear();
        _verticalSpeed = _stride = 0;
        _grace = 0.08f;
        _facing = facing;
    }

    public void Launch(float speed)
    {
        _verticalSpeed = -speed;
        _floor = null;
        _jumpBuffer.Clear();
        _grace = 0;
    }

    public override void Update(in UpdateContext context)
    {
        float dt = context.DeltaTimeF;
        TrailControls controls = ((Trail)Scene!).Controls;
        int direction = controls.Move.Direction;
        if (direction == 0) direction = controls.TouchMoveDirection;
        if (direction != 0)
        {
            _facing = direction;
        }
        _stride = direction == 0 ? 0 : _stride + dt * 18;

        _jumpBuffer.Update(controls.Jump.Pressed || controls.TouchJumpPressed, dt);
        SolidCollider? previousFloor = _floor;
        _grace = Grounded ? 0.08f : _grace - dt;
        if (_jumpBuffer.Buffered && _grace > 0)
        {
            Launch(JumpSpeed);
        }

        // Platforms update first, so the previous contact supplies this step's ride.
        float x = Position.X + direction * Speed * dt + (previousFloor?.Shift ?? 0);
        _floor = null;
        x = Math.Clamp(x, -Body.Left, Trail.WorldWidth - Body.Right);
        if (x != Position.X)
        {
            Move(new Vector2(x - Position.X, 0));
        }
        _verticalSpeed += Gravity * dt;
        Move(new Vector2(0, _verticalSpeed * dt));
        if (_floor != previousFloor && _floor?.Entity is ILandingSurface surface)
        {
            surface.OnLand(this);
        }
    }

    private void Move(Vector2 delta)
    {
        if (!Scene!.Cast<SolidCollider, (bool Down, float Feet)>(Body, Position, delta, out var hit,
            (delta.Y > 0, Position.Y), static (solid, step) => !solid.OneWay || (step.Down && step.Feet <= solid.Top)))
        {
            Position += delta;
            return;
        }

        Position = hit.SafePosition;
        if (hit.Normal.Y != 0)
        {
            _verticalSpeed = 0;
            if (hit.Normal.Y < 0)
            {
                _floor = hit.Collider;
            }
        }
    }

    public override void Draw(Canvas2D canvas)
    {
        base.Draw(canvas);
        Canvas2D local = canvas.Translated(Position).Scaled(new Vector2(_facing, 1));
        ((Trail)Scene!).Art.Runner(local, _floor is null ? 2 : (int)MathF.Round(2 * MathF.Sin(_stride)));
    }
}
