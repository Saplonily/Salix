using System.Drawing;
using System.Numerics;
using Salix.Resource;

namespace Salix.Rendering;

/// <summary>A lightweight drawing context with immutable local transform and clip state.</summary>
public readonly partial struct Canvas2D
{
    private readonly RenderPass _pass;
    private readonly Rectangle _clip;
    private readonly CanvasMaterial _material;
    private readonly MaterialSnapshot _snapshot;
    private readonly float _opacity;

    internal Canvas2D(RenderPass pass, Matrix3x2 transform, Rectangle clip, CanvasMaterial material, float opacity,
        MaterialSnapshot snapshot = default)
    {
        _pass = pass;
        Transform = transform;
        _clip = clip;
        _material = material;
        _snapshot = snapshot;
        _opacity = opacity;
    }

    public Matrix3x2 Transform { get; }
    internal void RequireActive()
    {
        if (_pass is null)
        {
            throw new InvalidOperationException(SR.CanvasNotInitialized);
        }

        _pass.RequireActive();
    }

    public Canvas2D Translated(Vector2 offset) => Compose(Matrix3x2.CreateTranslation(offset), nameof(offset));
    public Canvas2D Translated(float x, float y) => Translated(new Vector2(x, y));
    public Canvas2D Rotated(float radians) => Compose(Matrix3x2.CreateRotation(radians), nameof(radians));
    public Canvas2D Scaled(float scale) => Scaled(new Vector2(scale));
    public Canvas2D Scaled(Vector2 scale) => Compose(Matrix3x2.CreateScale(scale), nameof(scale));
    public Canvas2D Transformed(Matrix3x2 transform) => Compose(transform, nameof(transform));

    private Canvas2D Compose(Matrix3x2 local, string paramName)
    {
        Matrix3x2 result = local * Transform;
        if (!float.IsFinite(result.M11) || !float.IsFinite(result.M12) ||
            !float.IsFinite(result.M21) || !float.IsFinite(result.M22) ||
            !float.IsFinite(result.M31) || !float.IsFinite(result.M32))
        {
            throw new ArgumentOutOfRangeException(paramName, SR.TransformInvalid);
        }

        return new Canvas2D(_pass, result, _clip, _material, _opacity, _snapshot);
    }

    public Canvas2D WithMaterial(CanvasMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        ValidateMaterial(material, null);
        return new(_pass, Transform, _clip, material, _opacity);
    }

    /// <summary>Captures the current values and borrowed texture references for this canvas and its descendants.</summary>
    public Canvas2D WithMaterial(CanvasMaterial material, CanvasParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(parameters);
        ValidateMaterial(material, parameters);
        return new(_pass, Transform, _clip, material, _opacity, _pass.Capture(parameters));
    }

    private void ValidateMaterial(CanvasMaterial material, CanvasParameters? parameters)
    {
        CanvasShader? shader = material.Shader;
        if (parameters is not null && parameters.Shader != shader)
        {
            throw new ArgumentException(SR.MaterialShaderMismatch, nameof(parameters));
        }
        if (shader is null) return;
        RequireActive();
        ObjectDisposedException.ThrowIf(shader.IsDisposed, shader);
        if (shader.Device != _pass.Target.Device)
        {
            throw new ArgumentException(SR.ShaderFromAnotherDevice, nameof(material));
        }
        if (shader.Layout.HasParameters && parameters is null)
        {
            throw new ArgumentException(SR.CanvasParametersRequired, nameof(material));
        }
    }

    public Canvas2D WithOpacity(float opacity)
    {
        if (!float.IsFinite(opacity) || opacity < 0 || opacity > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(opacity), SR.OpacityInvalid);
        }

        return new Canvas2D(_pass, Transform, _clip, _material, _opacity * opacity, _snapshot);
    }

    public Canvas2D Clipped(RectangleF rectangle)
    {
        RequireActive();
        if (!float.IsFinite(rectangle.X) || !float.IsFinite(rectangle.Y) || !float.IsFinite(rectangle.Width) ||
            !float.IsFinite(rectangle.Height) || rectangle.Width < 0 || rectangle.Height < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rectangle), SR.ClipRectangleInvalid);
        }
        const float axisTolerance = 0.00001f;
        bool axisAligned = MathF.Abs(Transform.M12) <= axisTolerance && MathF.Abs(Transform.M21) <= axisTolerance;
        bool quarterTurn = MathF.Abs(Transform.M11) <= axisTolerance && MathF.Abs(Transform.M22) <= axisTolerance;
        if (!axisAligned && !quarterTurn)
        {
            throw new ArgumentException(SR.ClipMustRemainAxisAligned, nameof(rectangle));
        }

        Vector2 a = Vector2.Transform(new Vector2(rectangle.X, rectangle.Y), Transform);
        Vector2 b = Vector2.Transform(new Vector2(rectangle.Right, rectangle.Bottom), Transform);
        if (!float.IsFinite(a.X) || !float.IsFinite(a.Y) || !float.IsFinite(b.X) || !float.IsFinite(b.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(rectangle), SR.ClipRectangleInvalid);
        }

        return new Canvas2D(_pass, Transform, PixelBounds.Clip(_clip, a, b), _material, _opacity, _snapshot);
    }

    public void Sprite(Texture2D texture, Vector2 position, CanvasMaterial? material = null)
    {
        ArgumentNullException.ThrowIfNull(texture);
        Sprite(texture, position, new Vector2(texture.Width, texture.Height), Vector4.One, material: material);
    }

    public void Sprite(Texture2D texture, Vector2 position, Vector2 size, Vector4 tint,
        TextureAtlasRegion? source = null, float rotation = 0, Vector2? pivot = null, CanvasMaterial? material = null)
    {
        ValidateTexture(texture);
        TextureAtlasRegion region = source ?? new TextureAtlasRegion(0, 0, texture.Width, texture.Height);
        TextureRegion.ValidateSource(region, texture.Width, texture.Height);
        WriteRegion(texture, region, position, size, tint, rotation, pivot ?? position, material);
    }

    public void Sprite(Sprite sprite, Vector2 position, CanvasMaterial? material = null)
    {
        ArgumentNullException.ThrowIfNull(sprite);
        Sprite(sprite.Region, position, material);
    }

    public void Sprite(Sprite sprite, Vector2 position, Vector2 size, Vector4 tint,
        float rotation = 0, Vector2? pivot = null, CanvasMaterial? material = null)
    {
        ArgumentNullException.ThrowIfNull(sprite);
        Sprite(sprite.Region, position, size, tint, rotation, pivot, material);
    }

    /// <summary>Draws a resolved region at its source pixel size in local coordinates.</summary>
    public void Sprite(TextureRegion sprite, Vector2 position, CanvasMaterial? material = null)
        => Sprite(sprite, position, sprite.Size, Vector4.One, material: material);

    public void Sprite(TextureRegion sprite, Vector2 position, Vector2 size, Vector4 tint,
        float rotation = 0, Vector2? pivot = null, CanvasMaterial? material = null)
    {
        Texture2D texture = sprite.Texture;
        ValidateTexture(texture);
        WriteRegion(texture, sprite.Source, position, size, tint, rotation, pivot ?? position, material);
    }

    public void Sprite(TextureAtlas atlas, string regionName, Vector2 position, Vector2 size, Vector4 tint,
        float rotation = 0, Vector2? pivot = null, CanvasMaterial? material = null)
    {
        ArgumentNullException.ThrowIfNull(atlas);
        Sprite(atlas.Texture, position, size, tint, atlas.GetRegion(regionName), rotation, pivot, material);
    }

    public void Sprite(Texture2D texture, Vector2 position, Vector2 size, Vector4 tint,
        Vector2 uvStart, Vector2 uvEnd, float rotation = 0, Vector2? pivot = null, CanvasMaterial? material = null)
    {
        ValidateTexture(texture);
        WriteSprite(texture, position, size, tint, uvStart, uvEnd, rotation, pivot ?? position, material);
    }

    private void ValidateTexture(Texture2D texture)
    {
        RequireActive();
        ArgumentNullException.ThrowIfNull(texture);
        ObjectDisposedException.ThrowIf(texture.IsDisposed, texture);
        if (!ReferenceEquals(texture.Device, _pass.Target.Device))
        {
            throw new ArgumentException(SR.TextureFromAnotherDevice, nameof(texture));
        }
        if (_pass.Target.ContainsAttachment(texture))
        {
            throw new ArgumentException(SR.CannotSampleCurrentTarget, nameof(texture));
        }
    }

    private void WriteRegion(Texture2D texture, TextureAtlasRegion region, Vector2 position, Vector2 size, Vector4 tint,
        float rotation, Vector2 pivot, CanvasMaterial? material)
        => WriteSprite(texture, position, size, tint,
            new Vector2(region.Left(texture.Width), region.Top(texture.Height)),
            new Vector2(region.Right(texture.Width), region.Bottom(texture.Height)), rotation, pivot, material);

    private void WriteSprite(Texture2D texture, Vector2 position, Vector2 size, Vector4 tint,
        Vector2 uvStart, Vector2 uvEnd, float rotation, Vector2 pivot, CanvasMaterial? material)
    {
        if (IsClipEmpty) return;

        Span<VertexPositionTextureColor> vertices = ReserveQuad(texture, material);
        QuadGeometry.WriteSprite(vertices, position, size, Premultiply(tint), uvStart, uvEnd, rotation, pivot, Transform, TargetSize);
    }

    private bool IsClipEmpty => _clip.Width == 0 || _clip.Height == 0;
    private Vector2 TargetSize => new(_pass.Target.Width, _pass.Target.Height);

    private Span<VertexPositionTextureColor> ReserveQuad(Texture2D texture, CanvasMaterial? material)
    {
        if (material is not null) ValidateMaterial(material, null);
        return _pass.ReserveQuad(texture, material ?? _material, material is null ? _snapshot : default, _clip);
    }

    private Vector4 Premultiply(Vector4 color)
    {
        float alpha = color.W * _opacity;
        return new Vector4(color.X * alpha, color.Y * alpha, color.Z * alpha, alpha);
    }
}
