namespace Salix.Tests.Graphics;

internal static class BackendCases
{
    private static readonly string[] Names = OperatingSystem.IsWindows() ? ["DirectX11", "OpenGL33"] : ["OpenGL33"];

    public static IEnumerable<object[]> All() => Names.Select(name => new object[] { name });

    public static IEnumerable<(string, string)> Scenes() => With(VisualScenes.Names);

    public static IEnumerable<(string, TextureSamples)> SampleCounts()
        => With<TextureSamples>([TextureSamples.Samples1, TextureSamples.Samples4]);

    public static IEnumerable<(string, IndexBufferFormat)> IndexFormats()
        => With<IndexBufferFormat>([IndexBufferFormat.UInt16, IndexBufferFormat.UInt32]);

    public static IEnumerable<(string, DataFormat)> RgbaFormats()
        => With<DataFormat>([DataFormat.R8G8B8A8Unorm, DataFormat.R8G8B8A8Srgb]);

    public static IEnumerable<(string, DataFormat)> SrgbFormats()
        => With<DataFormat>([DataFormat.R8G8B8A8Srgb, DataFormat.B8G8R8A8Srgb]);

    public static IEnumerable<(string, DataFormat)> TextureFormats()
        => With<DataFormat>([DataFormat.R8Unorm, DataFormat.R8G8Unorm, DataFormat.R8G8B8A8Unorm,
            DataFormat.R8G8B8A8Srgb, DataFormat.B8G8R8A8Srgb, DataFormat.R32Float]);

    private static IEnumerable<(string, T)> With<T>(IEnumerable<T> values)
        => from name in Names from value in values select (name, value);
}
