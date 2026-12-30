using System.Numerics;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class SpringPad : Platform, ILandingSurface
{
    private float _compressedUntil;

    public SpringPad(float x, float y, Sprite sprite)
        : base(x, y, 56, 6, sprite, spriteTop: -9, oneWay: true) { }

    public void OnLand(Runner runner)
    {
        _compressedUntil = Trail.Time + 0.12f;
        runner.Launch(548);
    }

    public override void Draw(Canvas2D canvas)
        => base.Draw(Trail.Time < _compressedUntil ? canvas.Translated(new Vector2(0, 4)) : canvas);
}

