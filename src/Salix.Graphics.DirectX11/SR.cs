using System.Globalization;
using System.Resources;

namespace Salix.Graphics.DirectX11;

/// <summary>
/// The single entry point for all exception messages in this assembly, following the .NET SR convention: the text lives in
/// <c>Properties/Resources.resx</c> and the strongly typed accessors live here. Only English (neutral) resources exist today.
/// </summary>
internal static class SR
{
    private static readonly ResourceManager ResourceManager = new(
        "Salix.Graphics.DirectX11.Properties.Resources",
        typeof(SR).Assembly);

    internal static string Win32WindowRequired => Get(nameof(Win32WindowRequired));

    internal static string DeviceCreationFailed(string result)
        => Format(nameof(DeviceCreationFailed), result);

    internal static string SwapChainCreationFailed(string result)
        => Format(nameof(SwapChainCreationFailed), result);

    internal static string BackBufferResizeFailed(string result)
        => Format(nameof(BackBufferResizeFailed), result);

    internal static string PresentFailed(string result)
        => Format(nameof(PresentFailed), result);

    internal static string InstanceBufferRequired => Get(nameof(InstanceBufferRequired));

    internal static string VertexShaderCompilationFailed(string log)
        => Format(nameof(VertexShaderCompilationFailed), log);

    internal static string PixelShaderCompilationFailed(string log)
        => Format(nameof(PixelShaderCompilationFailed), log);

    internal static string SpirvTranspilationFailed(string log)
        => Format(nameof(SpirvTranspilationFailed), log);

    internal static string SpirvEntryPointNotFound(string entryPoint, object stage)
        => Format(nameof(SpirvEntryPointNotFound), entryPoint, stage);

    internal static string ShaderStageMismatch(object shader, object expectedStage, object actualStage)
        => Format(nameof(ShaderStageMismatch), shader, expectedStage, actualStage);

    internal static string UniformSetIndexMismatch(object declaredSetIndex, object boundSetIndex)
        => Format(nameof(UniformSetIndexMismatch), declaredSetIndex, boundSetIndex);

    internal static string DrawListAlreadyActive => Get(nameof(DrawListAlreadyActive));

    internal static string DrawListNotRecording(object drawListId)
        => Format(nameof(DrawListNotRecording), drawListId);

    internal static string ResourceNotFound(object resourceId)
        => Format(nameof(ResourceNotFound), resourceId);

    internal static string ResourceTypeMismatch(object resourceId, string resourceType)
        => Format(nameof(ResourceTypeMismatch), resourceId, resourceType);

    internal static string IndexArrayRequired => Get(nameof(IndexArrayRequired));

    internal static string UnsupportedDataFormat(object format)
        => Format(nameof(UnsupportedDataFormat), format);

    internal static string UnsupportedTextureType(object textureType)
        => Format(nameof(UnsupportedTextureType), textureType);

    internal static string UnsupportedPrimitiveType(object primitive)
        => Format(nameof(UnsupportedPrimitiveType), primitive);

    internal static string UnsupportedIndexFormat(object format)
        => Format(nameof(UnsupportedIndexFormat), format);

    internal static string UnsupportedCompareOperator(object compareOperator)
        => Format(nameof(UnsupportedCompareOperator), compareOperator);

    internal static string UnsupportedStencilOperation(object stencilOperation)
        => Format(nameof(UnsupportedStencilOperation), stencilOperation);

    internal static string UnsupportedBlendFactor(object blendFactor)
        => Format(nameof(UnsupportedBlendFactor), blendFactor);

    internal static string UnsupportedBlendOperation(object blendOperation)
        => Format(nameof(UnsupportedBlendOperation), blendOperation);

    internal static string UnsupportedSamplerFilter(object filter)
        => Format(nameof(UnsupportedSamplerFilter), filter);

    internal static string UnsupportedWrapMode(object wrapMode)
        => Format(nameof(UnsupportedWrapMode), wrapMode);

    internal static string UnsupportedSampleCount(object sampleCount)
        => Format(nameof(UnsupportedSampleCount), sampleCount);

    internal static string MultisampleCountUnsupported(object format, object sampleCount)
        => Format(nameof(MultisampleCountUnsupported), format, sampleCount);

    internal static string MultisampledTextureRequirements(object sampleCount)
        => Format(nameof(MultisampledTextureRequirements), sampleCount);

    internal static string MultisampledTextureInitialData(object sampleCount)
        => Format(nameof(MultisampledTextureInitialData), sampleCount);

    internal static string MultisampledTextureCannotBeUpdated(object texture)
        => Format(nameof(MultisampledTextureCannotBeUpdated), texture);

    internal static string MultisampledTextureCannotBeSampled(object texture)
        => Format(nameof(MultisampledTextureCannotBeSampled), texture);

    internal static string CubeInitialDataIncomplete => Get(nameof(CubeInitialDataIncomplete));

    internal static string FramebufferAttachmentRequired => Get(nameof(FramebufferAttachmentRequired));

    internal static string FramebufferDuplicateAttachment(object texture)
        => Format(nameof(FramebufferDuplicateAttachment), texture);

    internal static string FramebufferAttachmentTypeUnsupported(object textureType)
        => Format(nameof(FramebufferAttachmentTypeUnsupported), textureType);

    internal static string FramebufferAttachmentUsageMismatch(object texture)
        => Format(nameof(FramebufferAttachmentUsageMismatch), texture);

    internal static string FramebufferAttachmentSizeInvalid(object width, object height)
        => Format(nameof(FramebufferAttachmentSizeInvalid), width, height);

    internal static string FramebufferColorAttachmentLimitExceeded(object colorAttachmentCount)
        => Format(nameof(FramebufferColorAttachmentLimitExceeded), colorAttachmentCount);

    internal static string FramebufferAttachmentSizeMismatch(object width, object height, object otherWidth, object otherHeight)
        => Format(nameof(FramebufferAttachmentSizeMismatch), width, height, otherWidth, otherHeight);

    internal static string FramebufferAttachmentSampleCountMismatch(object sampleCount, object otherSampleCount)
        => Format(nameof(FramebufferAttachmentSampleCountMismatch), sampleCount, otherSampleCount);

    internal static string FramebufferMultipleDepthAttachments => Get(nameof(FramebufferMultipleDepthAttachments));

    internal static string FramebufferFormatOverrideMismatch => Get(nameof(FramebufferFormatOverrideMismatch));

    internal static string FramebufferFormatSampleCountMismatch => Get(nameof(FramebufferFormatSampleCountMismatch));

    internal static string FramebufferOperationWhileRecording => Get(nameof(FramebufferOperationWhileRecording));

    internal static string ColorAttachmentIndexOutOfRange(object index, object colorAttachmentCount)
        => Format(nameof(ColorAttachmentIndexOutOfRange), index, colorAttachmentCount);

    internal static string ColorReadbackRequiresSingleSample(object framebuffer)
        => Format(nameof(ColorReadbackRequiresSingleSample), framebuffer);

    internal static string ColorReadbackFormatUnsupported(object format)
        => Format(nameof(ColorReadbackFormatUnsupported), format);

    internal static string ColorResolveRequiresMultisampledSource => Get(nameof(ColorResolveRequiresMultisampledSource));

    internal static string ColorResolveRequiresSingleSampledDestination => Get(nameof(ColorResolveRequiresSingleSampledDestination));

    internal static string ColorResolveSizeMismatch(object sourceWidth, object sourceHeight, object destinationWidth, object destinationHeight)
        => Format(nameof(ColorResolveSizeMismatch), sourceWidth, sourceHeight, destinationWidth, destinationHeight);

    internal static string ColorResolveFormatUnsupported(object format)
        => Format(nameof(ColorResolveFormatUnsupported), format);

    internal static string ColorResolveFormatMismatch(object sourceFormat, object destinationFormat)
        => Format(nameof(ColorResolveFormatMismatch), sourceFormat, destinationFormat);

    internal static string PipelineSampleCountMismatch(object pipelineSampleCount, object framebufferSampleCount)
        => Format(nameof(PipelineSampleCountMismatch), pipelineSampleCount, framebufferSampleCount);

    internal static string PipelineFramebufferFormatMismatch(FramebufferFormat pipelineFormat, FramebufferFormat targetFormat)
        => Format(nameof(PipelineFramebufferFormatMismatch), pipelineFormat, targetFormat);

    internal static string PipelineStencilRequiresStencilAttachment => Get(nameof(PipelineStencilRequiresStencilAttachment));

    private static string Get(string key)
        => ResourceManager.GetString(key, null)
            ?? throw new MissingManifestResourceException($"Missing resource string '{key}'.");

    private static string Format(string key, params object?[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
}
