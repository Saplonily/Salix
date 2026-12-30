using System.Numerics;

namespace Salix.Sample.CraftGame;

// First-person player: walking, voxel collision, gravity, jumping, block editing and fall respawn.
internal sealed class Player
{
    private const float HalfWidth = 0.3f;
    private const float Height = 1.8f;
    private const float EyeHeight = 1.62f;
    private const float WalkSpeed = 4.5f;
    private const float Gravity = 26f;
    private const float JumpSpeed = 8f;
    private const float FallRespawnY = -16f;
    private const float MaxStep = 0.2f;
    private const float Skin = 1e-4f;
    private const float MaxPitch = MathF.PI / 2f - 0.001f;

    public const float Reach = 6f;

    public Player(VoxelWorld world)
    {
        Respawn(world);
    }

    // Feet position: bottom center of the player's bounding box.
    public Vector3 Position { get; private set; }

    // Radians. Zero faces +Z; positive yaw turns right, positive pitch looks up.
    public float Yaw { get; private set; }

    public float Pitch { get; private set; }

    public bool IsOnGround { get; private set; }

    public Vector3 EyePosition => Position + new Vector3(0f, EyeHeight, 0f);

    public Vector3 Forward
    {
        get
        {
            float cosPitch = MathF.Cos(Pitch);
            return new Vector3(
                MathF.Sin(Yaw) * cosPitch,
                MathF.Sin(Pitch),
                MathF.Cos(Yaw) * cosPitch);
        }
    }

    private Vector3 Velocity { get; set; }

    private Vector3 HorizontalForward => new(MathF.Sin(Yaw), 0f, MathF.Cos(Yaw));

    private Vector3 Right => new(MathF.Cos(Yaw), 0f, -MathF.Sin(Yaw));

    public void Respawn(VoxelWorld world)
    {
        Position = world.FindSpawnPoint();
        Velocity = Vector3.Zero;
        IsOnGround = false;
    }

    public void Look(float yawDelta, float pitchDelta)
    {
        Yaw = WrapAngle(Yaw + yawDelta);
        Pitch = Math.Clamp(Pitch + pitchDelta, -MaxPitch, MaxPitch);
    }

    // move is (strafe, forward) in -1..1; jump is only applied while standing on ground.
    public void Update(VoxelWorld world, float deltaSeconds, Vector2 move, bool jump)
    {
        if (deltaSeconds <= 0f)
            return;

        float dt = MathF.Min(deltaSeconds, 0.1f);

        Vector3 wish = Right * move.X + HorizontalForward * move.Y;
        if (wish.LengthSquared() > 1f)
            wish = Vector3.Normalize(wish);

        Velocity = new Vector3(wish.X * WalkSpeed, Velocity.Y, wish.Z * WalkSpeed);

        if (jump && IsOnGround)
            Velocity = new Vector3(Velocity.X, JumpSpeed, Velocity.Z);

        Velocity = new Vector3(Velocity.X, Velocity.Y - Gravity * dt, Velocity.Z);

        IsOnGround = false;
        Move(world, dt);

        if (Position.Y < FallRespawnY)
            Respawn(world);
    }

    // Places on the face hit by the camera ray, unless the new block would overlap the body.
    public bool TryPlaceBlock(VoxelWorld world, BlockType block)
    {
        BlockHit? hit = world.Raycast(EyePosition, Forward, Reach);
        if (hit is not { } target || !target.HasFace)
            return false;

        if (IntersectsBlock(target.PlaceX, target.PlaceY, target.PlaceZ))
            return false;

        return world.SetBlock(target.PlaceX, target.PlaceY, target.PlaceZ, block);
    }

    public bool TryBreakBlock(VoxelWorld world)
    {
        BlockHit? hit = world.Raycast(EyePosition, Forward, Reach);
        return hit is { } target && world.SetBlock(target.X, target.Y, target.Z, BlockType.Air);
    }

    private void Move(VoxelWorld world, float deltaSeconds)
    {
        Vector3 displacement = Velocity * deltaSeconds;
        int steps = Math.Max(1, (int)MathF.Ceiling(displacement.Length() / MaxStep));
        float stepSeconds = deltaSeconds / steps;

        for (int step = 0; step < steps; step++)
        {
            MoveY(world, Velocity.Y * stepSeconds);
            MoveX(world, Velocity.X * stepSeconds);
            MoveZ(world, Velocity.Z * stepSeconds);
        }
    }

    private void MoveY(VoxelWorld world, float amount)
    {
        if (amount == 0f)
            return;

        Position += new Vector3(0f, amount, 0f);

        int minX = Floor(Position.X - HalfWidth);
        int maxX = Floor(Position.X + HalfWidth - Skin);
        int minZ = Floor(Position.Z - HalfWidth);
        int maxZ = Floor(Position.Z + HalfWidth - Skin);

        if (amount < 0f)
        {
            int blockY = Floor(Position.Y);
            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (!world.IsSolid(x, blockY, z))
                        continue;

                    Position = new Vector3(Position.X, blockY + 1f, Position.Z);
                    Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
                    IsOnGround = true;
                    return;
                }
            }
        }
        else
        {
            int blockY = Floor(Position.Y + Height - Skin);
            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (!world.IsSolid(x, blockY, z))
                        continue;

                    Position = new Vector3(Position.X, blockY - Height, Position.Z);
                    Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
                    return;
                }
            }
        }
    }

    private void MoveX(VoxelWorld world, float amount)
    {
        if (amount == 0f)
            return;

        Position += new Vector3(amount, 0f, 0f);

        int minY = Floor(Position.Y);
        int maxY = Floor(Position.Y + Height - Skin);
        int minZ = Floor(Position.Z - HalfWidth);
        int maxZ = Floor(Position.Z + HalfWidth - Skin);

        if (amount > 0f)
        {
            int blockX = Floor(Position.X + HalfWidth - Skin);
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (!world.IsSolid(blockX, y, z))
                        continue;

                    Position = new Vector3(blockX - HalfWidth, Position.Y, Position.Z);
                    Velocity = new Vector3(0f, Velocity.Y, Velocity.Z);
                    return;
                }
            }
        }
        else
        {
            int blockX = Floor(Position.X - HalfWidth);
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (!world.IsSolid(blockX, y, z))
                        continue;

                    Position = new Vector3(blockX + 1f + HalfWidth, Position.Y, Position.Z);
                    Velocity = new Vector3(0f, Velocity.Y, Velocity.Z);
                    return;
                }
            }
        }
    }

    private void MoveZ(VoxelWorld world, float amount)
    {
        if (amount == 0f)
            return;

        Position += new Vector3(0f, 0f, amount);

        int minX = Floor(Position.X - HalfWidth);
        int maxX = Floor(Position.X + HalfWidth - Skin);
        int minY = Floor(Position.Y);
        int maxY = Floor(Position.Y + Height - Skin);

        if (amount > 0f)
        {
            int blockZ = Floor(Position.Z + HalfWidth - Skin);
            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    if (!world.IsSolid(x, y, blockZ))
                        continue;

                    Position = new Vector3(Position.X, Position.Y, blockZ - HalfWidth);
                    Velocity = new Vector3(Velocity.X, Velocity.Y, 0f);
                    return;
                }
            }
        }
        else
        {
            int blockZ = Floor(Position.Z - HalfWidth);
            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    if (!world.IsSolid(x, y, blockZ))
                        continue;

                    Position = new Vector3(Position.X, Position.Y, blockZ + 1f + HalfWidth);
                    Velocity = new Vector3(Velocity.X, Velocity.Y, 0f);
                    return;
                }
            }
        }
    }

    private bool IntersectsBlock(int x, int y, int z) =>
        Position.X - HalfWidth < x + 1 &&
        Position.X + HalfWidth > x &&
        Position.Y < y + 1 &&
        Position.Y + Height > y &&
        Position.Z - HalfWidth < z + 1 &&
        Position.Z + HalfWidth > z;

    private static int Floor(float value) => (int)MathF.Floor(value);

    private static float WrapAngle(float angle)
    {
        angle %= MathF.Tau;
        if (angle > MathF.PI)
            angle -= MathF.Tau;
        else if (angle < -MathF.PI)
            angle += MathF.Tau;

        return angle;
    }
}
