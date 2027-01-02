using System.Numerics;
using Salix.Collision;
using Salix.EC;
using Salix.Rendering;

namespace Salix.Sample.Skytrail;

internal sealed class CrumblingPlatform : Platform, ILandingSurface
{
    private float _remaining;

    public CrumblingPlatform(float x, float y, Sprite sprite)
        : base(x, y, 72, 8, sprite, oneWay: true)
    {
        Active = false;
    }

    public void OnLand(Runner runner)
    {
        if (!Active)
        {
            Active = true;
            _remaining = 0.8f;
        }
    }

    public override void Update(in UpdateContext context)
    {
        _remaining -= context.DeltaTimeF;
        if (_remaining > 0)
        {
            return;
        }

        if (Surface.Collidable)
        {
            Surface.Collidable = false;
            _remaining = 2;
        }
        else
        {
            Surface.Collidable = true;
            Active = false;
        }
    }

    public override void Draw(Canvas2D canvas)
    {
        if (!Surface.Collidable)
        {
            canvas = canvas.WithOpacity(0.22f);
        }
        else if (Active)
        {
            canvas = canvas.Translated(new Vector2(MathF.Sin(_remaining * 60) * 2, 0));
        }
        base.Draw(canvas);
    }
}

