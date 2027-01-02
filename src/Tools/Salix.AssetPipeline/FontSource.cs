using System.Text.Json.Nodes;

namespace Salix.AssetPipeline;

internal readonly struct FontSource
{
    internal string Path { get; }
    internal float Scale { get; }
    internal float BaselineOffset { get; }

    internal FontSource(string path, float scale = 1, float baselineOffset = 0)
    {
        if (!float.IsFinite(scale) || scale <= 0 || !float.IsFinite(baselineOffset))
        {
            throw new InvalidDataException(SR.FontSourceMetricsInvalid(path));
        }
        Path = path;
        Scale = scale;
        BaselineOffset = baselineOffset;
    }

    internal static FontSource Read(string directory, JsonNode? node)
    {
        if (node is not JsonObject item)
        {
            throw new InvalidDataException(SR.FontSourceInvalid);
        }
        item.AllowOnly("source", "scale", "baselineOffset");
        return new FontSource(AssetFiles.Resolve(directory, item.Text("source")),
            item.ContainsKey("scale") ? item.Required("scale").GetValue<float>() : 1,
            item.ContainsKey("baselineOffset") ? item.Required("baselineOffset").GetValue<float>() : 0);
    }
}
