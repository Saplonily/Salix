using System.Numerics;

namespace Salix.Sample.CraftGame;

internal static class SkyTexture
{
    public const int FaceSize = 256;
    private static readonly Vector3 SunDirection = Vector3.Normalize(new Vector3(-0.22f, 0.28f, 1));
    private static readonly Vector3 Horizon = new(0.78f, 0.86f, 0.94f);
    private static readonly Vector3 Zenith = new(0.18f, 0.42f, 0.70f);
    private static readonly Vector3 SunnyHorizon = new(1.0f, 0.78f, 0.58f);

    public static byte[] Generate()
    {
        byte[] pixels = new byte[6 * FaceSize * FaceSize * 4];
        int index = 0;
        for (int face = 0; face < 6; face++)
            for (int y = 0; y < FaceSize; y++)
                for (int x = 0; x < FaceSize; x++)
                {
                    float u = 2f * (x + 0.5f) / FaceSize - 1;
                    float v = 2f * (y + 0.5f) / FaceSize - 1;
                    // Inverse of the native cube lookup, with v increasing down the uploaded face.
                    Vector3 direction = Vector3.Normalize(face switch
                    {
                        0 => new Vector3(1, -v, -u),
                        1 => new Vector3(-1, -v, u),
                        2 => new Vector3(u, 1, v),
                        3 => new Vector3(u, -1, -v),
                        4 => new Vector3(u, -v, 1),
                        _ => new Vector3(-u, -v, -1),
                    });
                    Vector3 color = Shade(direction);
                    pixels[index++] = Encode(color.X);
                    pixels[index++] = Encode(color.Y);
                    pixels[index++] = Encode(color.Z);
                    pixels[index++] = 255;
                }

        return pixels;
    }

    private static Vector3 Shade(Vector3 ray)
    {
        float altitude = ray.Y;
        float sun = Vector3.Dot(ray, SunDirection);
        float glow = MathF.Pow(MathF.Max(0, sun), 8);
        Vector3 horizon = Vector3.Lerp(Horizon, SunnyHorizon, 0.78f * glow);
        Vector3 color = altitude < 0
            ? Vector3.Lerp(horizon, new Vector3(0.55f, 0.69f, 0.79f), Smooth(0, 0.78f, -altitude))
            : Vector3.Lerp(horizon, Zenith, MathF.Pow(altitude, 0.65f));
        color = Vector3.Lerp(color, new Vector3(1, 0.83f, 0.60f), 0.50f * MathF.Pow(MathF.Max(0, sun), 42));
        color = Vector3.Lerp(color, new Vector3(1, 0.96f, 0.80f), Smooth(0.9986f, 0.9992f, sun));

        if (altitude > 0.025f)
        {
            // Project onto a single cloud sheet in world directions, rather than painting six separate images.
            Vector2 p = new Vector2(ray.X, ray.Z) * (1.45f / altitude) + new Vector2(17.2f, 6.4f);
            float density = CloudNoise(p);
            float cover = Smooth(0.52f, 0.69f, density) * Smooth(0.025f, 0.22f, altitude);
            float lit = Smooth(0.43f, 0.72f, CloudNoise(p + new Vector2(-0.22f, 0.19f)));
            Vector3 shadow = Vector3.Lerp(new Vector3(0.59f, 0.69f, 0.83f), new Vector3(0.84f, 0.69f, 0.68f), glow);
            Vector3 light = Vector3.Lerp(new Vector3(0.95f, 0.97f, 1), new Vector3(1, 0.88f, 0.72f), glow);
            color = Vector3.Lerp(color, Vector3.Lerp(shadow, light, lit), cover * 0.94f);
        }

        return color;
    }

    private static float CloudNoise(Vector2 p) => 0.56f * Noise(p) + 0.26f * Noise(p * 2.03f)
        + 0.12f * Noise(p * 4.11f) + 0.06f * Noise(p * 8.23f);

    private static float Noise(Vector2 p)
    {
        int x = (int)MathF.Floor(p.X);
        int y = (int)MathF.Floor(p.Y);
        float u = Smooth(0, 1, p.X - x);
        float v = Smooth(0, 1, p.Y - y);
        return float.Lerp(float.Lerp(Hash(x, y), Hash(x + 1, y), u),
            float.Lerp(Hash(x, y + 1), Hash(x + 1, y + 1), u), v);
    }

    private static float Hash(int x, int y)
    {
        unchecked
        {
            uint value = (uint)x * 0x9e3779b9u + (uint)y * 0x85ebca6bu;
            value = (value ^ (value >> 16)) * 0x7feb352du;
            value = (value ^ (value >> 15)) * 0x846ca68bu;
            return (value ^ (value >> 16)) / (float)uint.MaxValue;
        }
    }

    private static float Smooth(float low, float high, float value)
    {
        float t = Math.Clamp((value - low) / (high - low), 0, 1);
        return t * t * (3 - 2 * t);
    }

    // The art colors are authored in sRGB, matching the texture's stored encoding.
    private static byte Encode(float channel) => (byte)MathF.Round(255 * channel);
}
