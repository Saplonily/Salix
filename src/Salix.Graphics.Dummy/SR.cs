using System.Globalization;
using System.Resources;

namespace Salix.Graphics.Dummy;

/// <summary>
/// The single entry point for all exception messages in this assembly, following the .NET SR convention: the text lives in
/// <c>Properties/Resources.resx</c> and the strongly typed accessors live here. Only English (neutral) resources exist today.
/// </summary>
internal static class SR
{
    private static readonly ResourceManager ResourceManager = new(
        "Salix.Graphics.Dummy.Properties.Resources",
        typeof(SR).Assembly);

    internal static string ResourceNotFound(object resourceId)
        => Format(nameof(ResourceNotFound), resourceId);

    internal static string ResourceTypeMismatch(object resourceId, string resourceType)
        => Format(nameof(ResourceTypeMismatch), resourceId, resourceType);

    internal static string IndexArrayRequired => Get(nameof(IndexArrayRequired));

    internal static string DrawListAlreadyActive => Get(nameof(DrawListAlreadyActive));

    internal static string ShaderStageMismatch => Get(nameof(ShaderStageMismatch));

    internal static string DrawListNotRecording(object drawListId)
        => Format(nameof(DrawListNotRecording), drawListId);

    internal static string PipelineFramebufferFormatMismatch(FramebufferFormat pipelineFormat, FramebufferFormat targetFormat)
        => Format(nameof(PipelineFramebufferFormatMismatch), pipelineFormat, targetFormat);

    internal static string UniformSetIndexMismatch(object declaredSetIndex, object boundSetIndex)
        => Format(nameof(UniformSetIndexMismatch), declaredSetIndex, boundSetIndex);

    internal static string FramebufferAttachmentRequired => Get(nameof(FramebufferAttachmentRequired));

    internal static string FramebufferFormatOverrideMismatch => Get(nameof(FramebufferFormatOverrideMismatch));

    internal static string FramebufferFormatSampleCountMismatch => Get(nameof(FramebufferFormatSampleCountMismatch));

    internal static string UnsupportedSampleCount(object sampleCount)
        => Format(nameof(UnsupportedSampleCount), sampleCount);

    internal static string PipelineSampleCountMismatch(object pipelineSamples, object targetSamples)
        => Format(nameof(PipelineSampleCountMismatch), pipelineSamples, targetSamples);

    internal static string PipelineStencilRequiresStencilAttachment => Get(nameof(PipelineStencilRequiresStencilAttachment));

    internal static string FramebufferAttachmentSizeMismatch(object index, object width, object height, object expectedWidth, object expectedHeight)
        => Format(nameof(FramebufferAttachmentSizeMismatch), index, width, height, expectedWidth, expectedHeight);

    internal static string FramebufferColorAttachmentIndexOutOfRange(object index, object count)
        => Format(nameof(FramebufferColorAttachmentIndexOutOfRange), index, count);

    internal static string FramebufferAccessWhileDrawListActive => Get(nameof(FramebufferAccessWhileDrawListActive));

    private static string Get(string key)
        => ResourceManager.GetString(key, null)
            ?? throw new MissingManifestResourceException($"Missing resource string '{key}'.");

    private static string Format(string key, params object?[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
}
