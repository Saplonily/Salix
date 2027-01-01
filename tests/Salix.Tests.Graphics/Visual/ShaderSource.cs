namespace Salix.Tests.Graphics;

internal readonly record struct ShaderSource
{
    public ShaderSource(string hlsl, string entryPoint = "main")
    {
        Hlsl = hlsl;
        EntryPoint = entryPoint;
    }

    public string Hlsl { get; }
    public string EntryPoint { get; }
}

