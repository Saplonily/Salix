using Salix.Rendering;
using Salix.Resource;

namespace Salix.Sample.FlappyBird;

internal static class GameAssets
{
    public static Asset<string, SpriteSet> Sprites => new("sprites");
    public static Asset<string, BitmapFont> HudFont => new("hud");
}
