using System.Numerics;
using Salix.Resource;

namespace Salix.Rendering;

/// <summary>A drawable, non-owning pixel region. Keep the texture or its owner alive through the drawing pass.</summary>
public readonly struct TextureRegion
{
    private readonly Texture2D? _texture;

    public Texture2D Texture => _texture ?? throw new InvalidOperationException(SR.TextureRegionNotInitialized);

    /// <summary>The absolute pixel rectangle in the backing texture.</summary>
    public TextureAtlasRegion Source { get; }
    public int Width => Source.Width;
    public int Height => Source.Height;
    public Vector2 Size => new(Width, Height);

    /// <summary>Uses the whole texture when no source rectangle is specified.</summary>
    public TextureRegion(Texture2D texture, TextureAtlasRegion? source = null)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ObjectDisposedException.ThrowIf(texture.IsDisposed, texture);
        _texture = texture;
        Source = source ?? new TextureAtlasRegion(0, 0, texture.Width, texture.Height);
        ValidateSource(Source, texture.Width, texture.Height);
    }

    private TextureRegion(TextureRegion parent, TextureAtlasRegion source)
    {
        _texture = parent.Texture;
        ValidateSource(source, parent.Width, parent.Height);
        Source = new TextureAtlasRegion(parent.Source.X + source.X, parent.Source.Y + source.Y, source.Width, source.Height);
    }

    /// <summary>Returns a nonempty rectangle relative to this region's top-left corner, entirely within this region.</summary>
    public TextureRegion Subregion(int x, int y, int width, int height) => Subregion(new TextureAtlasRegion(x, y, width, height));

    /// <summary>Interprets the source rectangle in this region's local pixel coordinates.</summary>
    public TextureRegion Subregion(TextureAtlasRegion source) => new(this, source);

    internal static void ValidateSource(TextureAtlasRegion source, int width, int height)
    {
        if (!Fits(source, width, height))
        {
            throw new ArgumentOutOfRangeException(nameof(source), SR.SourceOutsideTexture);
        }
    }

    internal static bool Fits(TextureAtlasRegion source, int width, int height)
        => source.X >= 0 && source.Y >= 0 && source.Width > 0 && source.Height > 0 &&
            source.X <= width - source.Width && source.Y <= height - source.Height;
}
