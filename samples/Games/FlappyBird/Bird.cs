using System.Numerics;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.FlappyBird;

internal sealed class Bird : FlightEntity
{
    private const float Width = 56f;
    private const float Height = 42f;
    private const float GroundLimit = FlightScene.GroundTop - Height * 0.5f;
    private const float FlapVelocity = -470f;
    private const float Gravity = 1500f;
    private const float MaximumFallVelocity = 760f;
    private static readonly Vector2 StartPosition = new(130f, 320f);
    private float _velocity;
    private float _rotation;

    public bool OnGround => Position.Y >= GroundLimit;

    public Bird()
    {
        Position = StartPosition;
    }

    public void Start()
    {
        Position = StartPosition;
        _rotation = 0f;
        Flap();
    }

    public void Flap() => _velocity = FlapVelocity;

    public void StopRising() => _velocity = MathF.Max(_velocity, 0f);

    public override void Update(in UpdateContext context)
    {
        if (Flight.State == GameState.Ready)
        {
            return;
        }

        _velocity = MathF.Min(_velocity + Gravity * context.DeltaTimeF, MaximumFallVelocity);
        float y = Position.Y + _velocity * context.DeltaTimeF;
        if (y < Height * 0.5f || y >= GroundLimit)
        {
            y = Math.Clamp(y, Height * 0.5f, GroundLimit);
            _velocity = 0f;
        }

        Position = new Vector2(Position.X, y);
        _rotation = Math.Clamp(_velocity * 0.0016f, -0.5f, 1.4f);
    }

    public bool Hits(Pipe pipe)
    {
        float left = Position.X - Width * 0.5f + 6f;
        float right = Position.X + Width * 0.5f - 6f;
        float top = Position.Y - Height * 0.5f + 4f;
        float bottom = Position.Y + Height * 0.5f - 4f;
        return right >= pipe.Position.X && left <= pipe.Position.X + Pipe.Width
            && (top < pipe.Position.Y || bottom > pipe.Position.Y + Pipe.Gap);
    }

    public override void Draw(Canvas2D canvas)
    {
        Vector2 center = Position;
        if (Flight.State == GameState.Ready)
        {
            center.Y += MathF.Sin(Flight.RenderTime * 3.2f) * 10f;
        }

        Vector2 size = new(Width, Height);
        canvas.Sprite(Art.Bird, center - size * 0.5f, size, White, rotation: _rotation, pivot: center);
    }
}
