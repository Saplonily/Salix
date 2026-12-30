using System.Text.Json;
using System.Text.Json.Serialization;

namespace Salix.AssetPipeline;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, GenerationMode = JsonSourceGenerationMode.Metadata,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(Dictionary<string, BuildRecord>))]
internal sealed partial class ManifestJsonContext : JsonSerializerContext;

