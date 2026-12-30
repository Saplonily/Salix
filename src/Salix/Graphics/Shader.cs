namespace Salix;

public sealed class Shader : GraphicsResource
{
    public Shader(RenderingDevice device, ShaderStage stage, ReadOnlySpan<byte> spirv, string entryPoint = "main")
        : base(device)
    {
        Handle = device.Backend.ShaderCreateFromSpirv(stage, spirv, entryPoint);
        Stage = stage;
    }

    public ShaderStage Stage { get; }
}

