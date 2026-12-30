using System.Numerics;

namespace Salix.Collision;

internal readonly partial struct ContactRegion
{
    internal bool Raycast(Vector2 motion, bool hitFromInside, out double time, out Vector2 normal)
    {
        if (ContainsOrigin())
        {
            time = 0;
            normal = default;
            return hitFromInside;
        }

        return Enter(motion, out time, out normal);
    }

    internal bool Sweep(Vector2 motion, Shape2 end, Shape2 target, out double time, out Vector2 normal)
    {
        if (Penetration(motion, out var penetration, out bool deepening))
        {
            time = 0;
            normal = penetration.Normal;
            return deepening;
        }

        if (Enter(motion, out time, out normal))
        {
            return true;
        }

        // A rounded full step can cross a surface even when the continuous entry lies just past it.
        if (Collision2D.Overlaps(end, target))
        {
            Between(end, target).Penetration(motion, out var contact, out _);
            time = 1;
            normal = contact.Normal;
            return true;
        }

        return false;
    }

    private bool Enter(Vector2 motion, out double time, out Vector2 normal)
    {
        time = 0;
        normal = default;
        if (motion == Vector2.Zero)
        {
            return false;
        }

        Vector2D direction = new(motion);
        if (_edgeCount != 0)
        {
            return _radius == 0
                ? EnterPolygon(direction, out time, out normal)
                : EnterRoundedPolygon(direction, out time, out normal);
        }

        if (_radius == 0)
        {
            return EnterBox(motion, out time, out normal);
        }

        if (Left == Right && Top == Bottom)
        {
            return EnterArc(direction, _vertices[0], default, default, out time, out normal);
        }

        if (motion.X != 0)
        {
            time = (motion.X > 0 ? Left - _radius : Right + _radius) / motion.X;
            double y = time * motion.Y;
            if (time >= 0 && time <= 1 && y >= Top && y <= Bottom)
            {
                normal = motion.X > 0 ? -Vector2.UnitX : Vector2.UnitX;
                return true;
            }
        }

        if (motion.Y != 0)
        {
            time = (motion.Y > 0 ? Top - _radius : Bottom + _radius) / motion.Y;
            double x = time * motion.X;
            if (time >= 0 && time <= 1 && x >= Left && x <= Right)
            {
                normal = motion.Y > 0 ? -Vector2.UnitY : Vector2.UnitY;
                return true;
            }
        }

        Vector2D xAxis = new(1, 0), yAxis = new(0, 1);
        return EnterArc(direction, _vertices[0], -yAxis, xAxis, out time, out normal) ||
            EnterArc(direction, new Vector2D(Right, Top), xAxis, yAxis, out time, out normal) ||
            EnterArc(direction, new Vector2D(Left, Bottom), -xAxis, -yAxis, out time, out normal) ||
            EnterArc(direction, _vertices[1], yAxis, -xAxis, out time, out normal);
    }

    private bool EnterBox(Vector2 motion, out double time, out Vector2 normal)
    {
        time = double.NegativeInfinity;
        normal = default;
        double exit = double.PositiveInfinity;
        return Clip(Left, Right, motion.X, Vector2.UnitX, ref time, ref exit, ref normal) &&
            Clip(Top, Bottom, motion.Y, Vector2.UnitY, ref time, ref exit, ref normal) &&
            time >= 0 && time <= 1 && time < exit;
    }

    private static bool Clip(double min, double max, double speed, Vector2 axis,
        ref double enter, ref double exit, ref Vector2 normal)
    {
        if (speed == 0)
        {
            return min < 0 && max > 0;
        }

        double near = (speed > 0 ? min : max) / speed;
        double far = (speed > 0 ? max : min) / speed;
        if (near > enter)
        {
            enter = near;
            normal = speed > 0 ? -axis : axis;
        }

        exit = Math.Min(exit, far);
        return true;
    }

    private bool EnterArc(Vector2D motion, Vector2D center, Vector2D incoming, Vector2D outgoing,
        out double time, out Vector2 normal)
    {
        time = 0;
        normal = default;
        double lengthSquared = motion.LengthSquared;
        double projection = motion.Dot(center);
        double cross = motion.Cross(center);
        double discriminant = _radius * _radius * lengthSquared - cross * cross;
        if (projection <= 0 || discriminant <= 0)
        {
            return false;
        }

        // Rationalize the near root to preserve small gaps at the start of a long cast.
        double root = Math.Sqrt(discriminant);
        time = (center.LengthSquared - _radius * _radius) / (projection + root);
        if (time < 0 || time > 1)
        {
            return false;
        }

        // The circular surface is exposed only between the two adjacent edge normals.
        Vector2D radial = -motion.Perpendicular * cross - motion * root;
        if (radial.Dot(incoming) < 0 || radial.Dot(outgoing) > 0)
        {
            return false;
        }

        normal = (radial * (1 / (lengthSquared * _radius))).ToVector2();
        return true;
    }
}
