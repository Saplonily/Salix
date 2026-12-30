using D3D11Blend = Silk.NET.Direct3D11.Blend;
using D3D11BlendOp = Silk.NET.Direct3D11.BlendOp;
using D3D11ComparisonFunc = Silk.NET.Direct3D11.ComparisonFunc;
using D3D11CullMode = Silk.NET.Direct3D11.CullMode;
using D3D11Filter = Silk.NET.Direct3D11.Filter;
using D3D11StencilOp = Silk.NET.Direct3D11.StencilOp;
using D3D11TextureAddressMode = Silk.NET.Direct3D11.TextureAddressMode;
using D3DPrimitiveTopology = Silk.NET.Core.Native.D3DPrimitiveTopology;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

/// <summary>Conversions from Salix graphics enums to Direct3D 11 enums.</summary>
internal static class DirectX11Conversions
{
    public static DxgiFormat ToDxgiFormat(DataFormat format) => format switch
    {
        DataFormat.R8Unorm => DxgiFormat.FormatR8Unorm,
        DataFormat.R8G8Unorm => DxgiFormat.FormatR8G8Unorm,
        DataFormat.R8G8B8A8Unorm => DxgiFormat.FormatR8G8B8A8Unorm,
        DataFormat.R8G8B8A8Srgb => DxgiFormat.FormatR8G8B8A8UnormSrgb,
        DataFormat.B8G8R8A8Unorm => DxgiFormat.FormatB8G8R8A8Unorm,
        DataFormat.B8G8R8A8Srgb => DxgiFormat.FormatB8G8R8A8UnormSrgb,
        DataFormat.R32Float => DxgiFormat.FormatR32Float,
        DataFormat.R32G32Float => DxgiFormat.FormatR32G32Float,
        DataFormat.R32G32B32Float => DxgiFormat.FormatR32G32B32Float,
        DataFormat.R32G32B32A32Float => DxgiFormat.FormatR32G32B32A32Float,
        DataFormat.Depth24Stencil8 => DxgiFormat.FormatD24UnormS8Uint,
        DataFormat.Depth32Float => DxgiFormat.FormatD32Float,
        _ => throw new SalixBackendException(SR.UnsupportedDataFormat(format))
    };

    public static uint BytesPerPixel(DataFormat format) => format switch
    {
        DataFormat.R8Unorm => 1,
        DataFormat.R8G8Unorm => 2,
        DataFormat.R8G8B8A8Unorm or DataFormat.R8G8B8A8Srgb => 4,
        DataFormat.B8G8R8A8Unorm or DataFormat.B8G8R8A8Srgb => 4,
        DataFormat.R32Float => 4,
        DataFormat.R32G32Float => 8,
        DataFormat.R32G32B32Float => 12,
        DataFormat.R32G32B32A32Float => 16,
        DataFormat.Depth24Stencil8 => 4,
        DataFormat.Depth32Float => 4,
        _ => throw new SalixBackendException(SR.UnsupportedDataFormat(format))
    };

    public static bool IsDepthStencil(DataFormat format)
        => format is DataFormat.Depth24Stencil8 or DataFormat.Depth32Float;

    /// <summary>Whether the format carries stencil bits alongside depth.</summary>
    public static bool HasStencil(DataFormat format) => format == DataFormat.Depth24Stencil8;

    /// <summary>Whether the format is one of the 32-bit RGBA layouts color attachments can be read back from.</summary>
    public static bool IsColorReadbackFormat(DataFormat format)
        => format is DataFormat.R8G8B8A8Unorm
            or DataFormat.R8G8B8A8Srgb
            or DataFormat.B8G8R8A8Unorm
            or DataFormat.B8G8R8A8Srgb;

    /// <summary>Whether the format stores colors in blue-green-red-alpha byte order.</summary>
    public static bool IsBgra(DataFormat format)
        => format is DataFormat.B8G8R8A8Unorm or DataFormat.B8G8R8A8Srgb;

    public static DxgiFormat ToIndexFormat(IndexBufferFormat format) => format switch
    {
        IndexBufferFormat.UInt16 => DxgiFormat.FormatR16Uint,
        IndexBufferFormat.UInt32 => DxgiFormat.FormatR32Uint,
        _ => throw new SalixBackendException(SR.UnsupportedIndexFormat(format))
    };

    public static D3DPrimitiveTopology ToPrimitiveTopology(RenderPrimitive primitive) => primitive switch
    {
        RenderPrimitive.Points => D3DPrimitiveTopology.D3DPrimitiveTopologyPointlist,
        RenderPrimitive.Lines => D3DPrimitiveTopology.D3DPrimitiveTopologyLinelist,
        RenderPrimitive.LineStrip => D3DPrimitiveTopology.D3DPrimitiveTopologyLinestrip,
        RenderPrimitive.Triangles => D3DPrimitiveTopology.D3DPrimitiveTopologyTrianglelist,
        RenderPrimitive.TriangleStrip => D3DPrimitiveTopology.D3DPrimitiveTopologyTrianglestrip,
        _ => throw new SalixBackendException(SR.UnsupportedPrimitiveType(primitive))
    };

    public static D3D11ComparisonFunc ToComparisonFunction(CompareOperator compareOperator) => compareOperator switch
    {
        CompareOperator.Never => D3D11ComparisonFunc.Never,
        CompareOperator.Less => D3D11ComparisonFunc.Less,
        CompareOperator.Equal => D3D11ComparisonFunc.Equal,
        CompareOperator.LessOrEqual => D3D11ComparisonFunc.LessEqual,
        CompareOperator.Greater => D3D11ComparisonFunc.Greater,
        CompareOperator.NotEqual => D3D11ComparisonFunc.NotEqual,
        CompareOperator.GreaterOrEqual => D3D11ComparisonFunc.GreaterEqual,
        CompareOperator.Always => D3D11ComparisonFunc.Always,
        _ => throw new SalixBackendException(SR.UnsupportedCompareOperator(compareOperator))
    };

    public static D3D11StencilOp ToStencilOperation(StencilOperation operation) => operation switch
    {
        StencilOperation.Keep => D3D11StencilOp.Keep,
        StencilOperation.Zero => D3D11StencilOp.Zero,
        StencilOperation.Replace => D3D11StencilOp.Replace,
        StencilOperation.IncrementClamp => D3D11StencilOp.IncrSat,
        StencilOperation.DecrementClamp => D3D11StencilOp.DecrSat,
        StencilOperation.Invert => D3D11StencilOp.Invert,
        StencilOperation.IncrementWrap => D3D11StencilOp.Incr,
        StencilOperation.DecrementWrap => D3D11StencilOp.Decr,
        _ => throw new SalixBackendException(SR.UnsupportedStencilOperation(operation))
    };

    public static D3D11Blend ToBlend(BlendFactor factor) => factor switch
    {
        BlendFactor.Zero => D3D11Blend.Zero,
        BlendFactor.One => D3D11Blend.One,
        BlendFactor.SourceColor => D3D11Blend.SrcColor,
        BlendFactor.OneMinusSourceColor => D3D11Blend.InvSrcColor,
        BlendFactor.DestinationColor => D3D11Blend.DestColor,
        BlendFactor.OneMinusDestinationColor => D3D11Blend.InvDestColor,
        BlendFactor.SourceAlpha => D3D11Blend.SrcAlpha,
        BlendFactor.OneMinusSourceAlpha => D3D11Blend.InvSrcAlpha,
        BlendFactor.DestinationAlpha => D3D11Blend.DestAlpha,
        BlendFactor.OneMinusDestinationAlpha => D3D11Blend.InvDestAlpha,
        _ => throw new SalixBackendException(SR.UnsupportedBlendFactor(factor))
    };

    public static D3D11BlendOp ToBlendOperation(BlendOperation operation) => operation switch
    {
        BlendOperation.Add => D3D11BlendOp.Add,
        BlendOperation.Subtract => D3D11BlendOp.Subtract,
        BlendOperation.ReverseSubtract => D3D11BlendOp.RevSubtract,
        BlendOperation.Minimum => D3D11BlendOp.Min,
        BlendOperation.Maximum => D3D11BlendOp.Max,
        _ => throw new SalixBackendException(SR.UnsupportedBlendOperation(operation))
    };

    /// <summary>Direct3D samples magnification, minification, and mipmaps with one filter value, so the three Salix filters combine into one.</summary>
    public static D3D11Filter ToFilter(in SamplerState state)
    {
        if (state.AnisotropyMaximum > 1.0f)
        {
            return D3D11Filter.Anisotropic;
        }

        bool nearestMin = state.MinificationFilter == SamplerFilter.Nearest;
        bool nearestMag = state.MagnificationFilter == SamplerFilter.Nearest;
        bool nearestMipmap = state.MipmapFilter == SamplerFilter.Nearest;

        return (nearestMin, nearestMag, nearestMipmap) switch
        {
            (true, true, true) => D3D11Filter.MinMagMipPoint,
            (true, true, false) => D3D11Filter.MinMagPointMipLinear,
            (true, false, true) => D3D11Filter.MinPointMagLinearMipPoint,
            (true, false, false) => D3D11Filter.MinPointMagMipLinear,
            (false, true, true) => D3D11Filter.MinLinearMagMipPoint,
            (false, true, false) => D3D11Filter.MinLinearMagPointMipLinear,
            (false, false, true) => D3D11Filter.MinMagLinearMipPoint,
            (false, false, false) => D3D11Filter.MinMagMipLinear
        };
    }

    public static D3D11TextureAddressMode ToAddressMode(SamplerRepeatMode repeatMode) => repeatMode switch
    {
        SamplerRepeatMode.Repeat => D3D11TextureAddressMode.Wrap,
        SamplerRepeatMode.MirroredRepeat => D3D11TextureAddressMode.Mirror,
        SamplerRepeatMode.ClampToEdge => D3D11TextureAddressMode.Clamp,
        SamplerRepeatMode.ClampToBorder => D3D11TextureAddressMode.Border,
        _ => throw new SalixBackendException(SR.UnsupportedWrapMode(repeatMode))
    };

    public static D3D11CullMode ToCullMode(PolygonCullMode cullMode) => cullMode switch
    {
        PolygonCullMode.Disabled => D3D11CullMode.None,
        PolygonCullMode.Front => D3D11CullMode.Front,
        PolygonCullMode.Back => D3D11CullMode.Back,
        _ => D3D11CullMode.None
    };
}
