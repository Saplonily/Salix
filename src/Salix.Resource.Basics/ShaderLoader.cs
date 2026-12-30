using Salix;

namespace Salix.Resource;

/// <summary>
/// Loads a single shader stage from SPIR-V. The caller owns the returned <see cref="Shader"/>
/// and can dispose it after linking a <see cref="ShaderProgram"/>.
/// </summary>
public sealed class ShaderLoader
{
    private readonly RenderingDevice _device;
    private readonly ShaderStage _stage;
    private readonly string _entryPoint;

    /// <param name="device">Device the shader is created on.</param>
    /// <param name="stage">Which pipeline stage the blob provides.</param>
    /// <param name="entryPoint">Entry point name; used by backends that expose a selectable entry point.</param>
    public ShaderLoader(RenderingDevice device, ShaderStage stage, string entryPoint = "main")
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentException.ThrowIfNullOrEmpty(entryPoint);

        _device = device;
        _stage = stage;
        _entryPoint = entryPoint;
    }

    public Shader Load<TKey>(TKey key, IBlobSource<TKey> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return LoadFromBytes(source.ReadAllBytes(key));
    }

    /// <summary>Creates a caller-owned shader directly from in-memory SPIR-V bytes.</summary>
    public Shader LoadFromBytes(ReadOnlySpan<byte> bytes)
        => new(_device, _stage, bytes, _entryPoint);
}
