using System.Numerics;

namespace Salix.Sample.PhysicsBench;

internal sealed class ParticleField
{
    internal const int Width = 1072;
    internal const int Height = 490;
    internal const int Side = 3;

    private const float MaxX = Width - Side;
    private const float MaxY = Height - Side;
    private const float Gravity = 650;
    private const float TerminalSpeed = 900;

    private readonly Vector2[] _positions;
    private readonly Vector2[] _velocities;
    private int _count;

    public ParticleField(int capacity)
    {
        _positions = new Vector2[capacity];
        _velocities = new Vector2[capacity];
    }

    public ReadOnlySpan<Vector2> Positions => _positions.AsSpan(0, _count);

    public void Reset(int count)
    {
        Random random = new(37);
        for (int i = 0; i < count; i++)
        {
            _positions[i] = new Vector2(random.NextSingle() * MaxX, random.NextSingle() * MaxY);
            _velocities[i] = new Vector2((random.NextSingle() - 0.5f) * 480, (random.NextSingle() - 0.5f) * 680);
        }
        _count = count;
    }

    public void Step(float seconds)
    {
        float gravityDelta = Gravity * seconds;
        for (int i = 0; i < _count; i++)
        {
            Vector2 velocity = _velocities[i];
            velocity.Y = MathF.Min(velocity.Y + gravityDelta, TerminalSpeed);
            Vector2 position = _positions[i] + velocity * seconds;
            if (position.X < 0 || position.X > MaxX)
            {
                position.X = position.X < 0 ? -position.X : 2 * MaxX - position.X;
                velocity.X = -velocity.X;
            }
            if (position.Y < 0 || position.Y > MaxY)
            {
                position.Y = position.Y < 0 ? -position.Y : 2 * MaxY - position.Y;
                velocity.Y = -velocity.Y;
            }
            _positions[i] = position;
            _velocities[i] = velocity;
        }
    }
}
