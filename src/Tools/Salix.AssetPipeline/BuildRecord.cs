namespace Salix.AssetPipeline;

internal sealed class BuildRecord
{
    public required string Fingerprint { get; init; }
    public required string[] Dependencies { get; init; }
    public required Dictionary<string, string> Outputs { get; init; }
}
