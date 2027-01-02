using System.Numerics;
using Salix.EC;
using Salix.Rendering;
using static Salix.Sample.FlappyBird.FlightScene;

namespace Salix.Sample.FlappyBird;

internal sealed class Background : FlightEntity
{
    private const float CloudSpeed = 16f;
    private float _cloudOffset;

    public override void Update(in UpdateContext context)
        => _cloudOffset += CloudSpeed * context.DeltaTimeF;

    public override void Draw(Canvas2D canvas)
    {
        canvas.Sprite(Art.Sky, Vector2.Zero, new Vector2(DesignWidth, DesignHeight), White);
        for (int index = 0; index < 3; index++)
        {
            float cloudX = Wrap(_cloudOffset + index * 190f, DesignWidth + 160f) - 80f;
            canvas.Sprite(Art.Cloud, new Vector2(cloudX, 18f + index * 54f), new Vector2(128f, 64f), White);
        }
    }
}

