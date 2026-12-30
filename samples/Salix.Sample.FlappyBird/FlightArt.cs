using Salix.Rendering;

namespace Salix.Sample.FlappyBird;

internal sealed class FlightArt
{
    public Sprite Sky { get; }
    public Sprite Cloud { get; }
    public Sprite Ground { get; }
    public Sprite Bird { get; }
    public Sprite Pipe { get; }
    public Sprite PipeCap { get; }
    public BitmapFont Font { get; }

    public FlightArt(SpriteSet sprites, BitmapFont hudFont)
    {
        Sky = sprites["sky"];
        Cloud = sprites["cloud"];
        Ground = sprites["ground"];
        Bird = sprites["bird"];
        Pipe = sprites["pipe"];
        PipeCap = sprites["pipe-cap"];
        Font = hudFont;
    }
}

