namespace Salix.Tests.Graphics;

/// <summary>Names of the reference-backed scenes and the factory the tests use to create them by name.</summary>
internal static class VisualScenes
{
    public static IReadOnlyList<string> Names { get; } =
    [
        QuadrantScene.SceneName,
        BlendScene.SceneName,
        ViewportScene.SceneName,
        ScissorScene.SceneName,
        DepthScene.SceneName,
        SamplerScene.SceneName,
        InstancingScene.SceneName,
        WireframeScene.SceneName,
        MultiTextureScene.SceneName,
        MipmapScene.SceneName
    ];

    public static VisualScene Create(string name, RenderingDevice device) => name switch
    {
        QuadrantScene.SceneName => QuadrantScene.Create(device),
        BlendScene.SceneName => BlendScene.Create(device),
        ViewportScene.SceneName => ViewportScene.Create(device),
        ScissorScene.SceneName => ScissorScene.Create(device),
        DepthScene.SceneName => DepthScene.Create(device),
        SamplerScene.SceneName => SamplerScene.Create(device),
        InstancingScene.SceneName => InstancingScene.Create(device),
        WireframeScene.SceneName => WireframeScene.Create(device),
        MultiTextureScene.SceneName => MultiTextureScene.Create(device),
        MipmapScene.SceneName => MipmapScene.Create(device),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown visual scene.")
    };
}
