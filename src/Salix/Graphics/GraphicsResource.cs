namespace Salix;

/// <summary>Owns one device resource. Disposal does not release its dependencies or the device.</summary>
public abstract class GraphicsResource : IDisposable
{
    private ResourceId _handle;

    private protected GraphicsResource(RenderingDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        Device = device;
    }

    public RenderingDevice Device { get; }
    public bool IsDisposed => !_handle.IsValid;

    internal ResourceId Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            return _handle;
        }
        private protected init => _handle = value;
    }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        ResourceId handle = _handle;
        _handle = ResourceId.Invalid;
        Device.Backend.FreeResource(handle);
    }
}
