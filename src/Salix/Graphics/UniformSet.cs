namespace Salix;

public sealed class UniformSet : GraphicsResource
{
    public UniformSet(RenderingDevice device, ReadOnlySpan<BoundUniform> uniforms, ShaderProgram shaderProgram, uint setIndex)
        : base(device)
    {
        BackendUniform[] bindings = new BackendUniform[uniforms.Length];
        for (int i = 0; i < bindings.Length; i++)
        {
            bindings[i] = uniforms[i].Resolve(device);
        }
        Handle = device.Backend.UniformSetCreate(bindings, device.HandleOf(shaderProgram), setIndex);
        SetIndex = setIndex;
    }

    public uint SetIndex { get; }
}

