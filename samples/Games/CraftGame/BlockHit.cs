using System.Numerics;

namespace Salix.Sample.CraftGame;

// A solid block hit by a ray, plus the empty face cell the ray entered through.
internal readonly record struct BlockHit(int X, int Y, int Z, int FaceX, int FaceY, int FaceZ)
{
    public bool HasFace => FaceX != 0 || FaceY != 0 || FaceZ != 0;

    public int PlaceX => X + FaceX;
    public int PlaceY => Y + FaceY;
    public int PlaceZ => Z + FaceZ;
}

