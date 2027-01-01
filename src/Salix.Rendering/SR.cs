using System.Globalization;
using System.Resources;

namespace Salix.Rendering;

internal static class SR
{
    private static readonly ResourceManager ResourceManager = new("Salix.Rendering.Properties.Resources", typeof(SR).Assembly);

    internal static string TextureFromAnotherDevice => Get(nameof(TextureFromAnotherDevice));
    internal static string ShaderPackageInvalid => Get(nameof(ShaderPackageInvalid));
    internal static string ShaderFromAnotherDevice => Get(nameof(ShaderFromAnotherDevice));
    internal static string MaterialShaderRequired => Get(nameof(MaterialShaderRequired));
    internal static string CanvasParametersRequired => Get(nameof(CanvasParametersRequired));
    internal static string MaterialShaderMismatch => Get(nameof(MaterialShaderMismatch));
    internal static string ParameterUnknown(string name) => Format(nameof(ParameterUnknown), name);
    internal static string ParameterTypeMismatch(string name, Type type) => Format(nameof(ParameterTypeMismatch), name, type);
    internal static string TextureParameterRequired(string name) => Format(nameof(TextureParameterRequired), name);
    internal static string TextureParameterUnknown(string name) => Format(nameof(TextureParameterUnknown), name);
    internal static string SourceOutsideTexture => Get(nameof(SourceOutsideTexture));
    internal static string TextureRegionNotInitialized => Get(nameof(TextureRegionNotInitialized));
    internal static string SpriteSetHeaderInvalid => Get(nameof(SpriteSetHeaderInvalid));
    internal static string SpriteSetPackingInvalid => Get(nameof(SpriteSetPackingInvalid));
    internal static string SpriteSetEmpty => Get(nameof(SpriteSetEmpty));
    internal static string SpriteEntryInvalid(int line, string entry) => Format(nameof(SpriteEntryInvalid), line, entry);
    internal static string SpriteAliasInvalid(string alias, string original) => Format(nameof(SpriteAliasInvalid), alias, original);
    internal static string FontHeaderInvalid => Get(nameof(FontHeaderInvalid));
    internal static string FontMetricsInvalid => Get(nameof(FontMetricsInvalid));
    internal static string FontGlyphInvalid(int line, string glyph) => Format(nameof(FontGlyphInvalid), line, glyph);
    internal static string FontGlyphDuplicate(int line, string glyph) => Format(nameof(FontGlyphDuplicate), line, glyph);
    internal static string FontKerningInvalid(int line, string pair) => Format(nameof(FontKerningInvalid), line, pair);
    internal static string TextScaleInvalid => Get(nameof(TextScaleInvalid));
    internal static string TransformInvalid => Get(nameof(TransformInvalid));
    internal static string OpacityInvalid => Get(nameof(OpacityInvalid));
    internal static string ThicknessInvalid => Get(nameof(ThicknessInvalid));
    internal static string ProgressInvalid => Get(nameof(ProgressInvalid));
    internal static string RadiusInvalid => Get(nameof(RadiusInvalid));
    internal static string ResolutionInvalid => Get(nameof(ResolutionInvalid));
    internal static string QuadNotConvex => Get(nameof(QuadNotConvex));
    internal static string ClipMustRemainAxisAligned => Get(nameof(ClipMustRemainAxisAligned));
    internal static string FrameAlreadyActive => Get(nameof(FrameAlreadyActive));
    internal static string FrameDoesNotBelongToRenderer => Get(nameof(FrameDoesNotBelongToRenderer));
    internal static string EndFrameBeforeDisposingRenderer => Get(nameof(EndFrameBeforeDisposingRenderer));
    internal static string PassOptionsInvalid => Get(nameof(PassOptionsInvalid));
    internal static string ScreenPassOptionsInvalid => Get(nameof(ScreenPassOptionsInvalid));
    internal static string PassAlreadyActive => Get(nameof(PassAlreadyActive));
    internal static string TargetFromAnotherDevice => Get(nameof(TargetFromAnotherDevice));
    internal static string OutputDoesNotBelongToFrame => Get(nameof(OutputDoesNotBelongToFrame));
    internal static string EndPassBeforeDisposingFrame => Get(nameof(EndPassBeforeDisposingFrame));
    internal static string FrameSizeInvalid => Get(nameof(FrameSizeInvalid));
    internal static string ViewportInvalid => Get(nameof(ViewportInvalid));
    internal static string DesignSizeInvalid => Get(nameof(DesignSizeInvalid));
    internal static string LayoutNotInitialized => Get(nameof(LayoutNotInitialized));
    internal static string ClipRectangleInvalid => Get(nameof(ClipRectangleInvalid));
    internal static string ColorTargetFormatRequired => Get(nameof(ColorTargetFormatRequired));
    internal static string RenderTargetSizeInvalid => Get(nameof(RenderTargetSizeInvalid));
    internal static string CannotSampleCurrentTarget => Get(nameof(CannotSampleCurrentTarget));
    internal static string CanvasNotInitialized => Get(nameof(CanvasNotInitialized));

    private static string Get(string key)
        => ResourceManager.GetString(key, null) ?? throw new MissingManifestResourceException();

    private static string Format(string key, params object?[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
}
