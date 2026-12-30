using System.Globalization;
using System.Resources;

namespace Salix.Graphics.OpenGL33;

/// <summary>
/// The single entry point for all exception messages in this assembly, following the .NET SR convention: the text lives in
/// <c>Properties/Resources.resx</c> and the strongly typed accessors live here. Only English (neutral) resources exist today.
/// </summary>
internal static class SR
{
    private static readonly ResourceManager ResourceManager = new(
        "Salix.Graphics.OpenGL33.Properties.Resources",
        typeof(SR).Assembly);

    internal static string ContextFeatureMissing => Get(nameof(ContextFeatureMissing));

    internal static string ContextCreationFailed => Get(nameof(ContextCreationFailed));

    internal static string InstanceBufferRequired => Get(nameof(InstanceBufferRequired));

    internal static string VertexShaderCompilationFailed(string log)
        => Format(nameof(VertexShaderCompilationFailed), log);

    internal static string FragmentShaderCompilationFailed(string log)
        => Format(nameof(FragmentShaderCompilationFailed), log);

    internal static string SpirvTranspilationFailed(string log)
        => Format(nameof(SpirvTranspilationFailed), log);

    internal static string SpirvEntryPointNotFound(string entryPoint, object stage)
        => Format(nameof(SpirvEntryPointNotFound), entryPoint, stage);

    internal static string TargetYSignUniformMissing => Get(nameof(TargetYSignUniformMissing));

    internal static string ShaderStageMismatch(object shader, ShaderStage expected, ShaderStage actual)
        => Format(nameof(ShaderStageMismatch), shader, expected, actual);

    internal static string ProgramLinkFailed(string log)
        => Format(nameof(ProgramLinkFailed), log);

    internal static string FramebufferIncomplete(string status)
        => Format(nameof(FramebufferIncomplete), status);

    internal static string UniformSetIndexMismatch(object declaredSetIndex, object boundSetIndex)
        => Format(nameof(UniformSetIndexMismatch), declaredSetIndex, boundSetIndex);

    internal static string DrawListAlreadyActive => Get(nameof(DrawListAlreadyActive));

    internal static string DrawListNotRecording(object drawListId)
        => Format(nameof(DrawListNotRecording), drawListId);

    internal static string TextureSlotNotBound(int slot) => Format(nameof(TextureSlotNotBound), slot);

    internal static string UniformBlockCountMismatch(object declaredBlockCount, object boundBlockCount)
        => Format(nameof(UniformBlockCountMismatch), declaredBlockCount, boundBlockCount);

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

    internal static string UnsupportedStencilOperation(object operation)
        => Format(nameof(UnsupportedStencilOperation), operation);

    internal static string MultisampleTextureShape => Get(nameof(MultisampleTextureShape));

    internal static string MultisampleTextureAttachmentOnly => Get(nameof(MultisampleTextureAttachmentOnly));

    internal static string CubeInitialDataIncomplete => Get(nameof(CubeInitialDataIncomplete));

    internal static string MultisampleTextureInitialData => Get(nameof(MultisampleTextureInitialData));

    internal static string MultisampleSampleCountUnsupported(object sampleCount, object maximum)
        => Format(nameof(MultisampleSampleCountUnsupported), sampleCount, maximum);

    internal static string MultisampleSampleCountUnavailable(object requested, object actual)
        => Format(nameof(MultisampleSampleCountUnavailable), requested, actual);

    internal static string MultisampleTextureCannotUpdate => Get(nameof(MultisampleTextureCannotUpdate));

    internal static string MultisampleTextureCannotSample => Get(nameof(MultisampleTextureCannotSample));

    internal static string FramebufferAttachmentSizeMismatch(object index, object width, object height, object expectedWidth, object expectedHeight)
        => Format(nameof(FramebufferAttachmentSizeMismatch), index, width, height, expectedWidth, expectedHeight);

    internal static string FramebufferAttachmentSamplesMismatch(object index, object samples, object expectedSamples)
        => Format(nameof(FramebufferAttachmentSamplesMismatch), index, samples, expectedSamples);

    internal static string FramebufferAttachmentType(object index, object textureType)
        => Format(nameof(FramebufferAttachmentType), index, textureType);

    internal static string FramebufferAttachmentLayer(object index, object layers)
        => Format(nameof(FramebufferAttachmentLayer), index, layers);

    internal static string FramebufferAttachmentSize(object index, object width, object height)
        => Format(nameof(FramebufferAttachmentSize), index, width, height);

    internal static string FramebufferAttachmentRequired => Get(nameof(FramebufferAttachmentRequired));

    internal static string FramebufferAttachmentUsage(object index, object formatKind, object usage)
        => Format(nameof(FramebufferAttachmentUsage), index, formatKind, usage);

    internal static string FramebufferDepthAttachmentLimit(object count)
        => Format(nameof(FramebufferDepthAttachmentLimit), count);

    internal static string FramebufferDuplicateAttachment(object resourceId)
        => Format(nameof(FramebufferDuplicateAttachment), resourceId);

    internal static string FramebufferColorAttachmentLimit(object count, object limit)
        => Format(nameof(FramebufferColorAttachmentLimit), count, limit);

    internal static string FramebufferFormatAttachmentCountMismatch(object declared, object attached)
        => Format(nameof(FramebufferFormatAttachmentCountMismatch), declared, attached);

    internal static string FramebufferFormatAttachmentMismatch(object index, object declared, object actual)
        => Format(nameof(FramebufferFormatAttachmentMismatch), index, declared, actual);

    internal static string FramebufferFormatSamplesMismatch(object index, object declared, object actual)
        => Format(nameof(FramebufferFormatSamplesMismatch), index, declared, actual);

    internal static string FramebufferFormatSampleCountMismatch => Get(nameof(FramebufferFormatSampleCountMismatch));

    internal static string FramebufferColorAttachmentIndexOutOfRange(object index, object count)
        => Format(nameof(FramebufferColorAttachmentIndexOutOfRange), index, count);

    internal static string FramebufferAccessWhileDrawListActive => Get(nameof(FramebufferAccessWhileDrawListActive));

    internal static string FramebufferColorAttachmentFormatUnsupported(object format)
        => Format(nameof(FramebufferColorAttachmentFormatUnsupported), format);

    internal static string FramebufferColorAttachmentNotSingleSampled => Get(nameof(FramebufferColorAttachmentNotSingleSampled));

    internal static string FramebufferResolveSameFramebuffer => Get(nameof(FramebufferResolveSameFramebuffer));

    internal static string FramebufferResolveSourceNotMultisampled => Get(nameof(FramebufferResolveSourceNotMultisampled));

    internal static string FramebufferResolveDestinationMultisampled => Get(nameof(FramebufferResolveDestinationMultisampled));

    internal static string FramebufferResolveSizeMismatch(object width, object height, object destinationWidth, object destinationHeight)
        => Format(nameof(FramebufferResolveSizeMismatch), width, height, destinationWidth, destinationHeight);

    internal static string FramebufferResolveFormatMismatch(object sourceFormat, object destinationFormat)
        => Format(nameof(FramebufferResolveFormatMismatch), sourceFormat, destinationFormat);

    internal static string PipelineSampleCountMismatch(object pipelineSamples, object targetSamples)
        => Format(nameof(PipelineSampleCountMismatch), pipelineSamples, targetSamples);

    internal static string PipelineFramebufferFormatMismatch(FramebufferFormat pipelineFormat, FramebufferFormat targetFormat)
        => Format(nameof(PipelineFramebufferFormatMismatch), pipelineFormat, targetFormat);

    internal static string PipelineStencilRequiresStencilAttachment => Get(nameof(PipelineStencilRequiresStencilAttachment));

    private static string Get(string key)
        => ResourceManager.GetString(key, null)
            ?? throw new MissingManifestResourceException($"Missing resource string '{key}'.");

    private static string Format(string key, params object?[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
}
