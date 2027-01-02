namespace Salix.Collision;

public static partial class Collision2D
{
    public static bool ComputePenetration(Box2 a, Box2 b, out Penetration2D result)
        => ComputePenetration(ContactRegion.Between(a, b), a.IsEmpty || b.IsEmpty, out result);

    public static bool ComputePenetration(Box2 a, Circle2 b, out Penetration2D result)
        => ComputePenetration(ContactRegion.Between(a, b), a.IsEmpty || b.IsEmpty, out result);

    public static bool ComputePenetration(Circle2 a, Box2 b, out Penetration2D result)
        => ComputePenetration(ContactRegion.Between(a, b), a.IsEmpty || b.IsEmpty, out result);

    public static bool ComputePenetration(Circle2 a, Circle2 b, out Penetration2D result)
        => ComputePenetration(ContactRegion.Between(a, b), a.IsEmpty || b.IsEmpty, out result);

    public static bool ComputePenetration(Shape2 a, Shape2 b, out Penetration2D result)
        => ComputePenetration(ContactRegion.Between(a, b), a.IsEmpty || b.IsEmpty, out result);

    private static bool ComputePenetration(in ContactRegion region, bool empty, out Penetration2D result)
    {
        result = default;
        return !empty && region.Penetration(default, out result, out _);
    }
}
