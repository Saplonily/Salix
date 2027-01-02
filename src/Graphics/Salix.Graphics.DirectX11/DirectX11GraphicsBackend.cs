using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;

namespace Salix.Graphics.DirectX11;

/// <summary>
/// DirectX 11 graphics backend entry point. It reads the native window handle exposed by the platform window and creates
/// the device and swap chain itself, so it stays decoupled from the concrete platform implementation.
/// </summary>
public sealed unsafe class DirectX11GraphicsBackend : IGraphicsBackend
{
    /// <summary>D3D11_SDK_VERSION, which every Direct3D 11 device creation call must pass.</summary>
    private const uint SdkVersion = 7;

    private static readonly D3DFeatureLevel[] SupportedFeatureLevels =
    [
        D3DFeatureLevel.Level111,
        D3DFeatureLevel.Level110,
        D3DFeatureLevel.Level101,
        D3DFeatureLevel.Level100
    ];

    // Salix drives its own Win32 window, so the entry point is loaded without a Silk.NET window instance.
    private static readonly D3D11 D3D11Api = D3D11.GetApi(null!, forceDxvk: false);

    private ComPtr<ID3D11Device> _device;
    private ComPtr<ID3D11DeviceContext> _context;
    private DirectX11SwapChain? _swapChain;
    private DirectX11RenderingDeviceBackend? _deviceBackend;

    public string Name => "DirectX11";

    public RenderingDevice Initialize(IPlatformWindow window, in GraphicsOptions options)
    {
        ArgumentNullException.ThrowIfNull(window);

        if (window.NativeHandle.Kind != NativePlatformKind.Win32 || window.NativeHandle.WindowHandle == 0)
        {
            throw new SalixBackendException(SR.Win32WindowRequired);
        }

        ComPtr<ID3D11Device> device = CreateDevice(options, out string failure);

        if (device.Handle is null)
        {
            throw new SalixBackendException(SR.DeviceCreationFailed(failure));
        }

        _device = device;

        ComPtr<ID3D11DeviceContext> context = default;
        _device.Get().GetImmediateContext(context.GetAddressOf());
        _context = context;

        _swapChain = DirectX11SwapChain.Create(
            _device.Handle,
            _context.Handle,
            window.NativeHandle.WindowHandle,
            window.ClientWidth,
            window.ClientHeight,
            options.UseSrgbBackbuffer);

        _deviceBackend = new DirectX11RenderingDeviceBackend(
            _device.Handle,
            _context.Handle,
            _swapChain,
            options,
            window.ClientWidth,
            window.ClientHeight);

        return new RenderingDevice(_deviceBackend);
    }

    public void ResizeBackbuffer(int width, int height)
    {
        _swapChain?.Resize(width, height);
        _deviceBackend?.SetScreenSize(width, height);
    }

    public void Present(VerticalSyncMode verticalSync) => _swapChain?.Present(verticalSync);

    public void Dispose()
    {
        _deviceBackend?.Dispose();
        _deviceBackend = null;

        _swapChain?.Dispose();
        _swapChain = null;

        _context.Dispose();
        _context = default;

        _device.Dispose();
        _device = default;
    }

    private static ComPtr<ID3D11Device> CreateDevice(GraphicsOptions options, out string failure)
    {
        uint creationFlags = (uint)CreateDeviceFlag.BgraSupport;

        if (options.EnableDebugLayer)
        {
            creationFlags |= (uint)CreateDeviceFlag.Debug;
        }

        // Hardware first, then the WARP software rasterizer, which keeps the backend usable without a graphics adapter.
        ComPtr<ID3D11Device> device = TryCreateDevice(D3DDriverType.Hardware, creationFlags, out failure);

        return device.Handle is not null ? device : TryCreateDevice(D3DDriverType.Warp, creationFlags, out failure);
    }

    private static ComPtr<ID3D11Device> TryCreateDevice(D3DDriverType driverType, uint creationFlags, out string failure)
    {
        ComPtr<ID3D11Device> device = default;
        ComPtr<ID3D11DeviceContext> context = default;
        int result;

        fixed (D3DFeatureLevel* featureLevels = SupportedFeatureLevels)
        {
            result = D3D11Api.CreateDevice(
                null,
                driverType,
                IntPtr.Zero,
                creationFlags,
                featureLevels,
                (uint)SupportedFeatureLevels.Length,
                SdkVersion,
                device.GetAddressOf(),
                null,
                context.GetAddressOf());
        }

        failure = DirectX11Result.Describe(result);

        // The immediate context is reached through the device, so the reference created alongside it is not kept.
        context.Dispose();

        if (result >= 0)
        {
            return device;
        }

        device.Dispose();
        return default;
    }
}
