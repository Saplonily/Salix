using System.Numerics;

namespace Salix.Sample.CraftGame;

// Finite 48x48x48 voxel world with deterministic, gently rolling terrain.
internal sealed class VoxelWorld
{
    public const int SizeX = 48;
    public const int SizeY = 48;
    public const int SizeZ = 48;

    private const int BaseHeight = 10;
    private const int NoiseCellSize = 12;
    private const int NoiseAmplitude = 3;
    private const int Seed = 1337;
    private const float DirectionEpsilon = 1e-8f;

    private readonly BlockType[] _blocks = new BlockType[SizeX * SizeY * SizeZ];

    public VoxelWorld()
    {
        GenerateTerrain();
    }

    public bool InBounds(int x, int y, int z) =>
        x >= 0 && x < SizeX &&
        y >= 0 && y < SizeY &&
        z >= 0 && z < SizeZ;

    public BlockType GetBlock(int x, int y, int z) =>
        InBounds(x, y, z) ? _blocks[Index(x, y, z)] : BlockType.Air;

    public bool IsSolid(int x, int y, int z) => GetBlock(x, y, z) != BlockType.Air;

    public bool SetBlock(int x, int y, int z, BlockType block)
    {
        if (!InBounds(x, y, z))
            return false;

        int index = Index(x, y, z);
        if (_blocks[index] == block)
            return false;

        _blocks[index] = block;
        return true;
    }

    public int SurfaceHeight(int x, int z)
    {
        if (x < 0 || x >= SizeX || z < 0 || z >= SizeZ)
            return -1;

        for (int y = SizeY - 1; y >= 0; y--)
        {
            if (_blocks[Index(x, y, z)] != BlockType.Air)
                return y;
        }

        return -1;
    }

    // Nearest column to the center with ground, at feet height above its current top block.
    // The player is centered in that column, so its body stays clear of neighboring columns.
    public Vector3 FindSpawnPoint()
    {
        int centerX = SizeX / 2;
        int centerZ = SizeZ / 2;
        Vector3 best = new(centerX + 0.5f, SizeY, centerZ + 0.5f);
        int bestDistance = int.MaxValue;

        for (int z = 0; z < SizeZ; z++)
        {
            for (int x = 0; x < SizeX; x++)
            {
                int surface = SurfaceHeight(x, z);
                if (surface < 0)
                    continue;

                int dx = x - centerX;
                int dz = z - centerZ;
                int distance = dx * dx + dz * dz;
                if (distance >= bestDistance)
                    continue;

                bestDistance = distance;
                best = new Vector3(x + 0.5f, surface + 1f, z + 0.5f);
            }
        }

        return best;
    }

    // Grid traversal (Amanatides & Woo): walks cell by cell and returns the first solid block.
    public BlockHit? Raycast(Vector3 origin, Vector3 direction, float maxDistance = 6f)
    {
        if (direction.LengthSquared() < DirectionEpsilon)
            return null;

        direction = Vector3.Normalize(direction);

        int x = (int)MathF.Floor(origin.X);
        int y = (int)MathF.Floor(origin.Y);
        int z = (int)MathF.Floor(origin.Z);

        int stepX = Math.Sign(direction.X);
        int stepY = Math.Sign(direction.Y);
        int stepZ = Math.Sign(direction.Z);

        float deltaX = stepX != 0 ? MathF.Abs(1f / direction.X) : float.PositiveInfinity;
        float deltaY = stepY != 0 ? MathF.Abs(1f / direction.Y) : float.PositiveInfinity;
        float deltaZ = stepZ != 0 ? MathF.Abs(1f / direction.Z) : float.PositiveInfinity;

        float nextX = stepX switch
        {
            > 0 => (x + 1 - origin.X) * deltaX,
            < 0 => (origin.X - x) * deltaX,
            _ => float.PositiveInfinity,
        };
        float nextY = stepY switch
        {
            > 0 => (y + 1 - origin.Y) * deltaY,
            < 0 => (origin.Y - y) * deltaY,
            _ => float.PositiveInfinity,
        };
        float nextZ = stepZ switch
        {
            > 0 => (z + 1 - origin.Z) * deltaZ,
            < 0 => (origin.Z - z) * deltaZ,
            _ => float.PositiveInfinity,
        };

        int faceX = 0;
        int faceY = 0;
        int faceZ = 0;
        float distance = 0f;

        while (distance <= maxDistance)
        {
            if (InBounds(x, y, z) && _blocks[Index(x, y, z)] != BlockType.Air)
                return new BlockHit(x, y, z, faceX, faceY, faceZ);

            if (nextX <= nextY && nextX <= nextZ)
            {
                x += stepX;
                distance = nextX;
                nextX += deltaX;
                faceX = -stepX;
                faceY = 0;
                faceZ = 0;
            }
            else if (nextY <= nextZ)
            {
                y += stepY;
                distance = nextY;
                nextY += deltaY;
                faceX = 0;
                faceY = -stepY;
                faceZ = 0;
            }
            else
            {
                z += stepZ;
                distance = nextZ;
                nextZ += deltaZ;
                faceX = 0;
                faceY = 0;
                faceZ = -stepZ;
            }
        }

        return null;
    }

    private static int Index(int x, int y, int z) => (y * SizeZ + z) * SizeX + x;

    private void GenerateTerrain()
    {
        // Smoothstep has a maximum slope of 1.5. With a 12-cell interval and a
        // 6-block height range, adjacent columns differ by less than one before rounding.
        for (int z = 0; z < SizeZ; z++)
            for (int x = 0; x < SizeX; x++)
            {
                int height = BaseHeight + (int)MathF.Round(SampleNoise(x, z) * NoiseAmplitude);
                for (int y = 0; y <= height; y++)
                {
                    _blocks[Index(x, y, z)] = y == height ? BlockType.Grass
                        : y >= height - 2 ? BlockType.Dirt : BlockType.Stone;
                }
            }
    }

    // Bilinear value noise over a coarse integer lattice, in -1..1.
    private static float SampleNoise(int x, int z)
    {
        int cellX = x / NoiseCellSize;
        int cellZ = z / NoiseCellSize;
        float fx = Smooth((x % NoiseCellSize) / (float)NoiseCellSize);
        float fz = Smooth((z % NoiseCellSize) / (float)NoiseCellSize);

        float top = Lerp(LatticeValue(cellX, cellZ), LatticeValue(cellX + 1, cellZ), fx);
        float bottom = Lerp(LatticeValue(cellX, cellZ + 1), LatticeValue(cellX + 1, cellZ + 1), fx);
        return Lerp(top, bottom, fz) * 2f - 1f;
    }

    private static float LatticeValue(int x, int z) => Hash(x, z) / (float)uint.MaxValue;

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static uint Hash(int x, int z)
    {
        unchecked
        {
            uint hash = (uint)(x * 374761393 + z * 668265263 + Seed * 1013904223);
            hash = (hash ^ (hash >> 13)) * 1274126177u;
            return hash ^ (hash >> 16);
        }
    }
}
