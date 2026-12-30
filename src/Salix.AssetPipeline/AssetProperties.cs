using System.Text.Json.Nodes;

namespace Salix.AssetPipeline;

internal static class AssetProperties
{
    internal static void AllowOnly(this JsonObject obj, params string[] names)
    {
        foreach (string name in obj.Select(pair => pair.Key))
        {
            if (!names.Contains(name))
            {
                throw new InvalidDataException(SR.ResourcePropertyUnexpected(name));
            }
        }
    }

    internal static JsonNode Required(this JsonObject obj, string name)
        => obj[name] ?? throw new InvalidDataException(SR.ResourcePropertyMissing(name));

    internal static JsonArray ArrayOrEmpty(this JsonObject obj, string name)
        => obj.ContainsKey(name) ? obj.Required(name).AsArray() : [];

    internal static string Text(this JsonObject obj, string name, string? defaultValue = null)
    {
        if (!obj.ContainsKey(name) && defaultValue is not null)
        {
            return defaultValue;
        }
        string value = obj.Required(name).GetValue<string>();
        return !string.IsNullOrWhiteSpace(value) ? value : throw new InvalidDataException(SR.ResourcePropertyValueExpectedNonempty(name));
    }
}
