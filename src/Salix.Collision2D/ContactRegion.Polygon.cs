using System.Numerics;

namespace Salix.Collision;

internal readonly partial struct ContactRegion
{
    private bool PolygonPenetration(Vector2D motion, bool includeBoundary, out Penetration2D result, out bool deepening)
    {
        double nearest = double.PositiveInfinity;
        double alignment = double.NegativeInfinity;
        Vector2D normal = default;
        Vector2D incoming = _vertices[0] - _vertices[_edgeCount - 1];
        for (int i = 0; i < _edgeCount; i++)
        {
            Vector2D a = _vertices[i];
            Vector2D edge = _vertices[(i + 1) % _edgeCount] - a;
            // Beyond both adjacent edges the closest feature is the vertex itself.
            // This also covers the two end caps of a segment core.
            if (a.Dot(incoming) < 0 && a.Dot(edge) > 0)
            {
                nearest = -a.Length;
                normal = a * (1 / nearest);
                alignment = -a.Dot(motion);
                break;
            }

            double length = edge.Length;
            double distance = a.Cross(edge) / length;
            double speed = motion.Cross(edge) / length;
            if (distance < nearest || distance == nearest && speed > alignment)
            {
                nearest = distance;
                normal = -edge.Perpendicular * (1 / length);
                alignment = speed;
            }

            incoming = edge;
        }

        double depth = nearest + _radius;
        deepening = alignment < 0;
        result = depth > 0 ? new Penetration2D(normal.ToVector2(), depth) : default;
        return includeBoundary ? depth >= 0 : depth > 0;
    }

    private bool EnterPolygon(Vector2D motion, out double time, out Vector2 normal)
    {
        time = double.NegativeInfinity;
        double exit = double.PositiveInfinity;
        normal = default;
        for (int i = 0; i < _edgeCount; i++)
        {
            Vector2D a = _vertices[i];
            Vector2D edge = _vertices[(i + 1) % _edgeCount] - a;
            double offset = a.Cross(edge);
            double speed = motion.Cross(edge);
            if (speed == 0)
            {
                if (offset <= 0)
                {
                    return false;
                }
                continue;
            }

            double crossing = offset / speed;
            if (speed > 0)
            {
                exit = Math.Min(exit, crossing);
            }
            else if (crossing > time)
            {
                time = crossing;
                normal = (-edge.Perpendicular).Unit;
            }
        }

        return time >= 0 && time <= 1 && time < exit;
    }

    private bool EnterRoundedPolygon(Vector2D motion, out double time, out Vector2 normal)
    {
        Vector2D incoming = _vertices[0] - _vertices[_edgeCount - 1];
        for (int i = 0; i < _edgeCount; i++)
        {
            Vector2D a = _vertices[i];
            Vector2D edge = _vertices[(i + 1) % _edgeCount] - a;
            double speed = motion.Cross(edge);
            if (speed < 0)
            {
                double length = edge.Length;
                time = (a.Cross(edge) + _radius * length) / speed;
                if (time >= 0 && time <= 1)
                {
                    double projection = (motion * time - a).Dot(edge);
                    if (projection >= 0 && projection <= edge.LengthSquared)
                    {
                        normal = (-edge.Perpendicular * (1 / length)).ToVector2();
                        return true;
                    }
                }
            }

            if (EnterArc(motion, a, incoming, edge, out time, out normal))
            {
                return true;
            }

            incoming = edge;
        }

        time = 0;
        normal = default;
        return false;
    }
}
