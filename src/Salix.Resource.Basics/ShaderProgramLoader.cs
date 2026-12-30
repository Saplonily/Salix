namespace Salix.Resource;

/// <summary>Links a vertex and fragment pair, releasing both temporary stages after linking.</summary>
public sealed class ShaderProgramLoader
{
    private readonly RenderingDevice _device;
    private readonly ShaderLoader _vertex;
    private readonly ShaderLoader _fragment;

    public ShaderProgramLoader(RenderingDevice device, string vertexEntryPoint = "main", string fragmentEntryPoint = "main")
    {
        _device = device;
        _vertex = new(device, ShaderStage.Vertex, vertexEntryPoint);
        _fragment = new(device, ShaderStage.Fragment, fragmentEntryPoint);
    }

    public ShaderProgram Load<TKey>(TKey key, IBlobSource<(TKey Key, ShaderStage Stage)> source)
    {
        using Shader vertex = _vertex.Load((key, ShaderStage.Vertex), source);
        using Shader fragment = _fragment.Load((key, ShaderStage.Fragment), source);
        return new ShaderProgram(_device, vertex, fragment);
    }
}
