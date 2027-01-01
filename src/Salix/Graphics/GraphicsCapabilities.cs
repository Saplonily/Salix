namespace Salix;

/// <summary>Immutable limits and optional features exposed by one rendering device.</summary>
public sealed class GraphicsCapabilities
{
    public GraphicsCapabilities(
        ShaderFormat? shaderFormat,
        int maximumTexture2DSize,
        int maximumTexture3DSize,
        int maximumTextureCubeSize,
        int maximumTextureArrayLayers,
        int maximumColorAttachments,
        int maximumVertexAttributes,
        int maximumUniformBufferSize,
        int maximumFragmentTextureUnits,
        float maximumAnisotropy,
        bool supportsWireframe,
        bool supportsDepthClamp,
        bool supportsIndependentBlend,
        bool supportsClampToBorder)
    {
        ShaderFormat = shaderFormat;
        MaximumTexture2DSize = maximumTexture2DSize;
        MaximumTexture3DSize = maximumTexture3DSize;
        MaximumTextureCubeSize = maximumTextureCubeSize;
        MaximumTextureArrayLayers = maximumTextureArrayLayers;
        MaximumColorAttachments = maximumColorAttachments;
        MaximumVertexAttributes = maximumVertexAttributes;
        MaximumUniformBufferSize = maximumUniformBufferSize;
        MaximumFragmentTextureUnits = maximumFragmentTextureUnits;
        MaximumAnisotropy = maximumAnisotropy;
        SupportsWireframe = supportsWireframe;
        SupportsDepthClamp = supportsDepthClamp;
        SupportsIndependentBlend = supportsIndependentBlend;
        SupportsClampToBorder = supportsClampToBorder;
    }

    /// <summary>The required program format, or null for a headless device accepting any format.</summary>
    public ShaderFormat? ShaderFormat { get; }

    public int MaximumTexture2DSize { get; }
    public int MaximumTexture3DSize { get; }
    public int MaximumTextureCubeSize { get; }
    public int MaximumTextureArrayLayers { get; }
    public int MaximumColorAttachments { get; }
    public int MaximumVertexAttributes { get; }

    /// <summary>Maximum size in bytes of a single uniform buffer bound to a shader.</summary>
    public int MaximumUniformBufferSize { get; }

    /// <summary>Maximum simultaneous texture and sampler pairs in the fragment stage.</summary>
    public int MaximumFragmentTextureUnits { get; }

    /// <summary>Maximum sampler anisotropy, or 1 when anisotropic filtering is unavailable.</summary>
    public float MaximumAnisotropy { get; }

    public bool SupportsWireframe { get; }
    public bool SupportsDepthClamp { get; }
    public bool SupportsIndependentBlend { get; }
    public bool SupportsClampToBorder { get; }
}
