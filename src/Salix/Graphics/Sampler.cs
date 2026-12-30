namespace Salix;

public sealed class Sampler : GraphicsResource
{
    public Sampler(RenderingDevice device, SamplerState state) : base(device)
    {
        Handle = device.Backend.SamplerCreate(state);
        State = state;
    }

    public SamplerState State { get; }
}
