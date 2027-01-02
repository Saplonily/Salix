using Salix.Resource;

namespace Salix.Sample.CraftGame;

internal static class BlockTiles
{
    public const int Size = 16;
    public const int Count = 4;
    public const int GrassTop = 0;
    public const int GrassSide = 1;
    public const int Dirt = 2;
    public const int Stone = 3;

    public static Texture2D Create(RenderingDevice device)
    {
        byte[] pixels = new byte[Size * Size * Count * 4];
        Random random = new(1248);
        for (int tile = 0; tile < Count; tile++)
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    bool grass = tile == GrassTop || (tile == GrassSide && y < 3 + ((x * 13 ^ x >> 1) & 3));
                    int shade = random.Next(-17, 18);
                    if (tile == Stone && ((x + y / 2) % 9 == 0 || (y % 7 == 0 && x % 8 < 5)))
                    {
                        shade -= 19;
                    }

                    (int r, int g, int b) = grass ? (110, 158, 61) : tile == Stone ? (139, 144, 146) : (132, 94, 63);
                    int offset = ((tile * Size + y) * Size + x) * 4;
                    pixels[offset] = (byte)(r + shade);
                    pixels[offset + 1] = (byte)(g + shade);
                    pixels[offset + 2] = (byte)(b + shade);
                    pixels[offset + 3] = 255;
                }

        return new Texture2D(device, Size, Size * Count, DataFormat.R8G8B8A8Srgb, pixels);
    }

    public static TextureAtlasRegion Region(int tile) => new(0, tile * Size, Size, Size);
}
