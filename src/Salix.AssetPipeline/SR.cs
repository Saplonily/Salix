using System.Globalization;
using System.Resources;

namespace Salix.AssetPipeline;

internal static class SR
{
    private static readonly ResourceManager ResourceManager = new("Salix.AssetPipeline.Properties.Resources", typeof(SR).Assembly);

    internal static string AliasRequiresOriginal(string alias, string original) => Format(nameof(AliasRequiresOriginal), alias, original);

    internal static string AtlasEntryTooLarge(string name, int width, int height, int maximumWidth, int maximumHeight)
        => Format(nameof(AtlasEntryTooLarge), name, width, height, maximumWidth, maximumHeight);

    internal static string AtlasHeightExceeded(int maximum) => Format(nameof(AtlasHeightExceeded), maximum);

    internal static string AtlasSourceOrRegionsConflict => Format(nameof(AtlasSourceOrRegionsConflict));
    internal static string AudioExtensionUnsupported(string path) => Format(nameof(AudioExtensionUnsupported), path);
    internal static string AudioLoadModeUnknown(string mode) => Format(nameof(AudioLoadModeUnknown), mode);
    internal static string BuildCacheInvalid(string path) => Format(nameof(BuildCacheInvalid), path);
    internal static string BuildJobFailed(string id, string message) => Format(nameof(BuildJobFailed), id, message);
    internal static string DxcCompilationFailed(string source, string profile, string entryPoint, string output)
        => Format(nameof(DxcCompilationFailed), source, profile, entryPoint, output);
    internal static string ShaderToolStartFailed(string tool, string error) => Format(nameof(ShaderToolStartFailed), tool, error);
    internal static string GlslValidationFailed(ShaderTarget target, string error) => Format(nameof(GlslValidationFailed), target, error);
    internal static string FontAtlasBudgetExceeded(string glyph) => Format(nameof(FontAtlasBudgetExceeded), glyph);
    internal static string FontCharacterFileInvalid(string path) => Format(nameof(FontCharacterFileInvalid), path);
    internal static string FontFileSizeExceeded(string path, int maximum) => Format(nameof(FontFileSizeExceeded), path, maximum);
    internal static string FontGlyphsMissing(int count, string scalars) => Format(nameof(FontGlyphsMissing), count, scalars);
    internal static string FontKerningBudgetExceeded(int maximum) => Format(nameof(FontKerningBudgetExceeded), maximum);
    internal static string FontOutlinesUnsupported(string path) => Format(nameof(FontOutlinesUnsupported), path);
    internal static string FontPixelSizeOutOfRange(int maximum) => Format(nameof(FontPixelSizeOutOfRange), maximum);
    internal static string FontSourceInvalid => Format(nameof(FontSourceInvalid));
    internal static string FontSourceMetricsInvalid(string path) => Format(nameof(FontSourceMetricsInvalid), path);
    internal static string FontVerticalMetricsInvalid(string path) => Format(nameof(FontVerticalMetricsInvalid), path);
    internal static string GlobPatternEmpty => Format(nameof(GlobPatternEmpty));
    internal static string GlobPatternInvalid(string pattern, string root) => Format(nameof(GlobPatternInvalid), pattern, root);
    internal static string GlobSelectorExpected => Format(nameof(GlobSelectorExpected));
    internal static string ImageDecodeFailed(string path, string message) => Format(nameof(ImageDecodeFailed), path, message);
    internal static string ImportCycleDetected(string chain) => Format(nameof(ImportCycleDetected), chain);
    internal static string ImportPathExpected(string file) => Format(nameof(ImportPathExpected), file);
    internal static string InputFileNotFound(string path) => Format(nameof(InputFileNotFound), path);
    internal static string InputOverlapsBuildOutput(string path) => Format(nameof(InputOverlapsBuildOutput), path);
    internal static string OpenTypeDirectoryInvalid(string path) => Format(nameof(OpenTypeDirectoryInvalid), path);
    internal static string OutputFileDirectoryConflict(string path) => Format(nameof(OutputFileDirectoryConflict), path);
    internal static string OutputAlreadyProduced(string path) => Format(nameof(OutputAlreadyProduced), path);
    internal static string PerFileKeyTemplateInvalid(string template) => Format(nameof(PerFileKeyTemplateInvalid), template);
    internal static string PerFileSourceNotAllowed => Format(nameof(PerFileSourceNotAllowed));
    internal static string ProfileInvalid(string name) => Format(nameof(ProfileInvalid), name);
    internal static string ProfileInvalidOrDuplicate(string name, string mode) => Format(nameof(ProfileInvalidOrDuplicate), name, mode);
    internal static string ProfileNotFound(string name) => Format(nameof(ProfileNotFound), name);
    internal static string RelativePathExpected(string path) => Format(nameof(RelativePathExpected), path);
    internal static string AssetProjectFailure(string file, string message) => Format(nameof(AssetProjectFailure), file, message);
    internal static string ResourceDeclarationExpected => Format(nameof(ResourceDeclarationExpected));
    internal static string ResourceKeyDuplicate(string key, string file) => Format(nameof(ResourceKeyDuplicate), key, file);
    internal static string ResourceKeyInvalid(string key) => Format(nameof(ResourceKeyInvalid), key);
    internal static string ResourcePlanFailed(string key, string message) => Format(nameof(ResourcePlanFailed), key, message);
    internal static string ResourceProjectObjectExpected => Format(nameof(ResourceProjectObjectExpected));
    internal static string ResourceProjectVersionExpected => Format(nameof(ResourceProjectVersionExpected));
    internal static string ResourcePropertyMissing(string name) => Format(nameof(ResourcePropertyMissing), name);
    internal static string ResourcePropertyUnexpected(string name) => Format(nameof(ResourcePropertyUnexpected), name);
    internal static string ResourcePropertyValueExpectedNonempty(string name) => Format(nameof(ResourcePropertyValueExpectedNonempty), name);
    internal static string ResourceSelectorExactlyOneRequired => Format(nameof(ResourceSelectorExactlyOneRequired));
    internal static string ResourceTypePerFileUnsupported(string type) => Format(nameof(ResourceTypePerFileUnsupported), type);
    internal static string ResourceTypeUnknown(string type) => Format(nameof(ResourceTypeUnknown), type);
    internal static string ShaderTargetInvalid(string name) => Format(nameof(ShaderTargetInvalid), name);
    internal static string ShaderTranslationFailed(ShaderTarget target, string stage, string error)
        => Format(nameof(ShaderTranslationFailed), target, stage, error);
    internal static string ShaderVaryingMismatch(uint location) => Format(nameof(ShaderVaryingMismatch), location);
    internal static string ShaderResourceUnsupported(string kind) => Format(nameof(ShaderResourceUnsupported), kind);
    internal static string ShaderBindingDuplicate(string kind, uint slot) => Format(nameof(ShaderBindingDuplicate), kind, slot);
    internal static string ShaderBindingInvalid(string name) => Format(nameof(ShaderBindingInvalid), name);
    internal static string CanvasShaderBufferInvalid => Format(nameof(CanvasShaderBufferInvalid));
    internal static string CanvasShaderFragmentBuiltins => Format(nameof(CanvasShaderFragmentBuiltins));
    internal static string CanvasShaderInterfaceInvalid(string kind, string types) => Format(nameof(CanvasShaderInterfaceInvalid), kind, types);
    internal static string CanvasShaderNameInvalid(string name) => Format(nameof(CanvasShaderNameInvalid), name);
    internal static string CanvasShaderParameterInvalid(string name) => Format(nameof(CanvasShaderParameterInvalid), name);
    internal static string SpirvFailed(string error) => Format(nameof(SpirvFailed), error);
    internal static string CanvasShaderTexturesInvalid => Format(nameof(CanvasShaderTexturesInvalid));
    internal static string CanvasShaderUnsupportedResource(string stage, string type) => Format(nameof(CanvasShaderUnsupportedResource), stage, type);
    internal static string CanvasShaderVertexPosition => Format(nameof(CanvasShaderVertexPosition));
    internal static string SpriteRegionInvalidOrDuplicate(string name) => Format(nameof(SpriteRegionInvalidOrDuplicate), name);
    internal static string UnicodeRangeCountExceeded(int maximum) => Format(nameof(UnicodeRangeCountExceeded), maximum);
    internal static string UnicodeRangeExpected => Format(nameof(UnicodeRangeExpected));
    internal static string UnicodeRangeInvalid(string range) => Format(nameof(UnicodeRangeInvalid), range);
    internal static string UnicodeSelectionRequired => Format(nameof(UnicodeSelectionRequired));
    internal static string VariantInvalid(string key) => Format(nameof(VariantInvalid), key);
    internal static string VariantsRequired => Format(nameof(VariantsRequired));
    internal static string LoosePackagingOnly => Format(nameof(LoosePackagingOnly));
    internal static string NoImagesMatched => Format(nameof(NoImagesMatched));

    private static string Format(string key, params object[] arguments)
        => string.Format(CultureInfo.CurrentCulture, ResourceManager.GetString(key) ?? throw new MissingManifestResourceException(), arguments);
}
