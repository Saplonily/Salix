using Silk.NET.OpenGL;

namespace Salix.Graphics.OpenGL33;

/// <summary>Conversions from Salix graphics enums to OpenGL enums.</summary>
internal static class OpenGLConversions
{
    public static OpenGLFormatDescription GetFormat(DataFormat format) => format switch
    {
        DataFormat.R8Unorm => new(InternalFormat.R8, PixelFormat.Red, PixelType.UnsignedByte, 1, true),
        DataFormat.R8G8Unorm => new(InternalFormat.RG8, PixelFormat.RG, PixelType.UnsignedByte, 2, true),
        DataFormat.R8G8B8A8Unorm => new(InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte, 4, true),
        DataFormat.R8G8B8A8Srgb => new(InternalFormat.Srgb8Alpha8, PixelFormat.Rgba, PixelType.UnsignedByte, 4, true),
        DataFormat.B8G8R8A8Unorm => new(InternalFormat.Rgba8, PixelFormat.Bgra, PixelType.UnsignedByte, 4, true),
        DataFormat.B8G8R8A8Srgb => new(InternalFormat.Srgb8Alpha8, PixelFormat.Bgra, PixelType.UnsignedByte, 4, true),
        DataFormat.R32Float => new(InternalFormat.R32f, PixelFormat.Red, PixelType.Float, 1, false),
        DataFormat.R32G32Float => new(InternalFormat.RG32f, PixelFormat.RG, PixelType.Float, 2, false),
        DataFormat.R32G32B32Float => new(InternalFormat.Rgb32f, PixelFormat.Rgb, PixelType.Float, 3, false),
        DataFormat.R32G32B32A32Float => new(InternalFormat.Rgba32f, PixelFormat.Rgba, PixelType.Float, 4, false),
        DataFormat.Depth24Stencil8 => new(
            InternalFormat.Depth24Stencil8,
            PixelFormat.DepthStencil,
            PixelType.UnsignedInt248,
            1,
            false),
        DataFormat.Depth32Float => new(
            InternalFormat.DepthComponent32f,
            PixelFormat.DepthComponent,
            PixelType.Float,
            1,
            false),
        _ => throw new SalixBackendException(SR.UnsupportedDataFormat(format))
    };

    public static bool IsDepthStencil(DataFormat format)
        => format is DataFormat.Depth24Stencil8 or DataFormat.Depth32Float;

    public static bool IsColorFormat(DataFormat format) => !IsDepthStencil(format);

    public static bool IsSrgbFormat(DataFormat format)
        => format is DataFormat.R8G8B8A8Srgb or DataFormat.B8G8R8A8Srgb;

    /// <summary>Color formats whose attachments can be read back or resolved; the value is the stored, possibly sRGB-encoded byte order.</summary>
    public static bool IsColorReadbackFormat(DataFormat format)
        => format is DataFormat.R8G8B8A8Unorm or DataFormat.R8G8B8A8Srgb
            or DataFormat.B8G8R8A8Unorm or DataFormat.B8G8R8A8Srgb;

    /// <summary>The default-constructed sample count is zero, which means one sample.</summary>
    public static int GetSampleCount(TextureSamples samples) => (int)samples switch
    {
        0 or 1 => 1,
        2 => 2,
        4 => 4,
        8 => 8,
        _ => throw new SalixBackendException(SR.UnsupportedSampleCount(samples))
    };

    /// <summary>Canonical single-sample value for a possibly default-constructed sample count.</summary>
    public static TextureSamples NormalizeSamples(TextureSamples samples)
        => GetSampleCount(samples) == 1 ? TextureSamples.Samples1 : samples;

    public static TextureTarget ToTextureTarget(TextureType type) => type switch
    {
        TextureType.Texture2D => TextureTarget.Texture2D,
        TextureType.Texture3D => TextureTarget.Texture3D,
        TextureType.TextureCube => TextureTarget.TextureCubeMap,
        TextureType.Texture2DArray => TextureTarget.Texture2DArray,
        _ => throw new SalixBackendException(SR.UnsupportedTextureType(type))
    };

    public static PrimitiveType ToPrimitive(RenderPrimitive primitive) => primitive switch
    {
        RenderPrimitive.Points => PrimitiveType.Points,
        RenderPrimitive.Lines => PrimitiveType.Lines,
        RenderPrimitive.LineStrip => PrimitiveType.LineStrip,
        RenderPrimitive.Triangles => PrimitiveType.Triangles,
        RenderPrimitive.TriangleStrip => PrimitiveType.TriangleStrip,
        _ => throw new SalixBackendException(SR.UnsupportedPrimitiveType(primitive))
    };

    public static DrawElementsType ToIndexType(IndexBufferFormat format) => format switch
    {
        IndexBufferFormat.UInt16 => DrawElementsType.UnsignedShort,
        IndexBufferFormat.UInt32 => DrawElementsType.UnsignedInt,
        _ => throw new SalixBackendException(SR.UnsupportedIndexFormat(format))
    };

    public static DepthFunction ToCompareOperator(CompareOperator compareOperator) => compareOperator switch
    {
        CompareOperator.Never => DepthFunction.Never,
        CompareOperator.Less => DepthFunction.Less,
        CompareOperator.Equal => DepthFunction.Equal,
        CompareOperator.LessOrEqual => DepthFunction.Lequal,
        CompareOperator.Greater => DepthFunction.Greater,
        CompareOperator.NotEqual => DepthFunction.Notequal,
        CompareOperator.GreaterOrEqual => DepthFunction.Gequal,
        CompareOperator.Always => DepthFunction.Always,
        _ => throw new SalixBackendException(SR.UnsupportedCompareOperator(compareOperator))
    };

    public static StencilFunction ToStencilFunction(CompareOperator compareOperator) => compareOperator switch
    {
        CompareOperator.Never => StencilFunction.Never,
        CompareOperator.Less => StencilFunction.Less,
        CompareOperator.Equal => StencilFunction.Equal,
        CompareOperator.LessOrEqual => StencilFunction.Lequal,
        CompareOperator.Greater => StencilFunction.Greater,
        CompareOperator.NotEqual => StencilFunction.Notequal,
        CompareOperator.GreaterOrEqual => StencilFunction.Gequal,
        CompareOperator.Always => StencilFunction.Always,
        _ => throw new SalixBackendException(SR.UnsupportedCompareOperator(compareOperator))
    };

    public static StencilOp ToStencilOperation(StencilOperation operation) => operation switch
    {
        StencilOperation.Keep => StencilOp.Keep,
        StencilOperation.Zero => StencilOp.Zero,
        StencilOperation.Replace => StencilOp.Replace,
        StencilOperation.IncrementClamp => StencilOp.Incr,
        StencilOperation.DecrementClamp => StencilOp.Decr,
        StencilOperation.Invert => StencilOp.Invert,
        StencilOperation.IncrementWrap => StencilOp.IncrWrap,
        StencilOperation.DecrementWrap => StencilOp.DecrWrap,
        _ => throw new SalixBackendException(SR.UnsupportedStencilOperation(operation))
    };

    public static BlendingFactor ToBlendFactor(BlendFactor factor) => factor switch
    {
        BlendFactor.Zero => BlendingFactor.Zero,
        BlendFactor.One => BlendingFactor.One,
        BlendFactor.SourceColor => BlendingFactor.SrcColor,
        BlendFactor.OneMinusSourceColor => BlendingFactor.OneMinusSrcColor,
        BlendFactor.DestinationColor => BlendingFactor.DstColor,
        BlendFactor.OneMinusDestinationColor => BlendingFactor.OneMinusDstColor,
        BlendFactor.SourceAlpha => BlendingFactor.SrcAlpha,
        BlendFactor.OneMinusSourceAlpha => BlendingFactor.OneMinusSrcAlpha,
        BlendFactor.DestinationAlpha => BlendingFactor.DstAlpha,
        BlendFactor.OneMinusDestinationAlpha => BlendingFactor.OneMinusDstAlpha,
        _ => throw new SalixBackendException(SR.UnsupportedBlendFactor(factor))
    };

    public static BlendEquationModeEXT ToBlendOperation(BlendOperation operation) => operation switch
    {
        BlendOperation.Add => BlendEquationModeEXT.FuncAdd,
        BlendOperation.Subtract => BlendEquationModeEXT.FuncSubtract,
        BlendOperation.ReverseSubtract => BlendEquationModeEXT.FuncReverseSubtract,
        BlendOperation.Minimum => BlendEquationModeEXT.Min,
        BlendOperation.Maximum => BlendEquationModeEXT.Max,
        _ => throw new SalixBackendException(SR.UnsupportedBlendOperation(operation))
    };

    public static TextureMagFilter ToFilter(SamplerFilter filter) => filter switch
    {
        SamplerFilter.Nearest => TextureMagFilter.Nearest,
        SamplerFilter.Linear => TextureMagFilter.Linear,
        _ => throw new SalixBackendException(SR.UnsupportedSamplerFilter(filter))
    };

    /// <summary>Minification filter that includes the mipmap stage.</summary>
    public static TextureMinFilter ToMinFilter(in SamplerState state)
    {
        bool nearestMin = state.MinificationFilter == SamplerFilter.Nearest;
        bool nearestMipmap = state.MipmapFilter == SamplerFilter.Nearest;

        return (nearestMin, nearestMipmap) switch
        {
            (true, true) => TextureMinFilter.NearestMipmapNearest,
            (true, false) => TextureMinFilter.NearestMipmapLinear,
            (false, true) => TextureMinFilter.LinearMipmapNearest,
            (false, false) => TextureMinFilter.LinearMipmapLinear
        };
    }

    /// <summary>Minification filter used when the texture has no mipmaps.</summary>
    public static TextureMinFilter ToMinFilterWithoutMipmaps(in SamplerState state) => state.MinificationFilter switch
    {
        SamplerFilter.Nearest => TextureMinFilter.Nearest,
        SamplerFilter.Linear => TextureMinFilter.Linear,
        _ => throw new SalixBackendException(SR.UnsupportedSamplerFilter(state.MinificationFilter))
    };

    public static TextureWrapMode ToWrapMode(SamplerRepeatMode repeatMode) => repeatMode switch
    {
        SamplerRepeatMode.Repeat => TextureWrapMode.Repeat,
        SamplerRepeatMode.MirroredRepeat => TextureWrapMode.MirroredRepeat,
        SamplerRepeatMode.ClampToEdge => TextureWrapMode.ClampToEdge,
        SamplerRepeatMode.ClampToBorder => TextureWrapMode.ClampToBorder,
        _ => throw new SalixBackendException(SR.UnsupportedWrapMode(repeatMode))
    };
}
