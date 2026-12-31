using System.Runtime.InteropServices;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D11;
using Silk.NET.DXGI;
using Silk.NET.Maths;
using DxgiFormat = Silk.NET.DXGI.Format;

namespace Salix.Graphics.DirectX11;

/// <summary>
/// Owns the DirectX 11 swap chain together with the render target and depth stencil views of its back buffer.
/// The backend presents through it and captures back buffer contents for screenshots.
/// </summary>
internal sealed unsafe class DirectX11SwapChain : IDisposable
{
    private const DxgiFormat BackBufferFormat = DxgiFormat.FormatR8G8B8A8Unorm;

    /// <summary>DXGI_USAGE_RENDER_TARGET_OUTPUT, which DXGI declares as a usage flag rather than an enum.</summary>
    private const uint RenderTargetOutputUsage = 0x20;

    /// <summary>DXGI_PRESENT_ALLOW_TEARING, which DXGI declares as a present flag rather than an enum.</summary>
    private const uint PresentAllowTearing = 0x200;

    // Salix drives its own Win32 window, so the entry point is loaded without a Silk.NET window instance.
    private static readonly DXGI Dxgi = DXGI.GetApi(null!, forceDxvk: false);

    private readonly ID3D11Device* _device;
    private readonly ID3D11DeviceContext* _context;
    private readonly ComPtr<IDXGISwapChain1> _swapChain;
    private readonly bool _useSrgbBackBuffer;
    private readonly uint _flags;

    private ComPtr<ID3D11Texture2D> _backBuffer;
    private ComPtr<ID3D11RenderTargetView> _renderTargetView;
    private ComPtr<ID3D11Texture2D> _depthTexture;
    private ComPtr<ID3D11DepthStencilView> _depthStencilView;

    private DirectX11SwapChain(
        ID3D11Device* device,
        ID3D11DeviceContext* context,
        ComPtr<IDXGISwapChain1> swapChain,
        int width,
        int height,
        bool useSrgbBackBuffer,
        uint flags)
    {
        _device = device;
        _context = context;
        _swapChain = swapChain;
        _useSrgbBackBuffer = useSrgbBackBuffer;
        _flags = flags;

        Width = width;
        Height = height;

        CreateBackBufferViews(width, height);
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public ID3D11RenderTargetView* RenderTargetView => _renderTargetView.Handle;

    public ID3D11DepthStencilView* DepthStencilView => _depthStencilView.Handle;

    public static DirectX11SwapChain Create(
        ID3D11Device* device,
        ID3D11DeviceContext* context,
        nint windowHandle,
        int width,
        int height,
        bool useSrgbBackBuffer)
    {
        SilkMarshal.ThrowHResult(Dxgi.CreateDXGIFactory2(0, out ComPtr<IDXGIFactory2> factory));

        ComPtr<IDXGISwapChain1> swapChain = default;
        uint flags;

        try
        {
            flags = SupportsTearing(factory.Handle) ? (uint)SwapChainFlag.AllowTearing : 0;
            SwapChainDesc1 description = new()
            {
                Width = (uint)width,
                Height = (uint)height,
                Format = BackBufferFormat,
                SampleDesc = new SampleDesc { Count = 1, Quality = 0 },
                BufferUsage = RenderTargetOutputUsage,
                BufferCount = 2,
                Scaling = Scaling.Stretch,
                SwapEffect = SwapEffect.FlipDiscard,
                AlphaMode = AlphaMode.Ignore,
                Flags = flags
            };

            // The swap chain only needs the device as its owning IUnknown; the interface pointer is passed through as is.
            SilkMarshal.ThrowHResult(factory.Get().CreateSwapChainForHwnd(
                (IUnknown*)device,
                windowHandle,
                &description,
                null,
                null,
                swapChain.GetAddressOf()));
        }
        catch (Exception exception)
        {
            swapChain.Dispose();
            throw new SalixBackendException(SR.SwapChainCreationFailed(exception.Message), exception);
        }
        finally
        {
            factory.Dispose();
        }

        return new DirectX11SwapChain(device, context, swapChain, width, height, useSrgbBackBuffer, flags);
    }

    private static bool SupportsTearing(IDXGIFactory2* factory)
    {
        if (factory->QueryInterface(out ComPtr<IDXGIFactory5> factory5) < 0)
        {
            return false;
        }

        using (factory5)
        {
            int supported = 0;
            return factory5.Get().CheckFeatureSupport(Silk.NET.DXGI.Feature.PresentAllowTearing, &supported, sizeof(int)) >= 0
                && supported != 0;
        }
    }

    /// <summary>Recreates the back buffer at a new client size; every back buffer reference must be released first.</summary>
    public void Resize(int width, int height)
    {
        if (width <= 0 || height <= 0 || (width == Width && height == Height))
        {
            return;
        }

        ReleaseBackBufferViews();

        // DXGI rejects a resize that drops a flag the swap chain was created with, so the creation flags are repeated here.
        int result = _swapChain.Get().ResizeBuffers(0, (uint)width, (uint)height, DxgiFormat.FormatUnknown, _flags);
        if (result < 0)
        {
            throw new SalixBackendException(SR.BackBufferResizeFailed(DirectX11Result.Describe(result)));
        }

        Width = width;
        Height = height;

        CreateBackBufferViews(width, height);
    }

    public void Present(VerticalSyncMode verticalSync)
    {
        int result = verticalSync switch
        {
            VerticalSyncMode.Off or VerticalSyncMode.Adaptive when CanPresentWithTearing() =>
                _swapChain.Get().Present(0, PresentAllowTearing),
            VerticalSyncMode.Off => _swapChain.Get().Present(0, 0),
            _ => _swapChain.Get().Present(1, 0)
        };

        if (result < 0)
        {
            throw new SalixBackendException(SR.PresentFailed(DirectX11Result.Describe(result)));
        }
    }

    private bool CanPresentWithTearing()
    {
        // DXGI can enter exclusive fullscreen via Alt+Enter even on a windowed swap chain.
        int fullscreen;
        return (_flags & (uint)SwapChainFlag.AllowTearing) != 0
            && _swapChain.Get().GetFullscreenState(&fullscreen, null) >= 0
            && fullscreen == 0;
    }

    /// <summary>Reads the back buffer back into RGBA8 rows ordered from the top row down.</summary>
    public byte[] Capture(int width, int height)
    {
        if (_backBuffer.Handle is null || width <= 0 || height <= 0)
        {
            return [];
        }

        // A resource that is still bound as a render target cannot be copied from, so unbind the views first.
        UnbindRenderTargets();

        Texture2DDesc stagingDescription = new()
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = BackBufferFormat,
            SampleDesc = new SampleDesc { Count = 1, Quality = 0 },
            Usage = Usage.Staging,
            BindFlags = 0,
            CPUAccessFlags = (uint)CpuAccessFlag.Read,
            MiscFlags = 0
        };

        ComPtr<ID3D11Texture2D> staging = default;
        SilkMarshal.ThrowHResult(_device->CreateTexture2D(&stagingDescription, null, staging.GetAddressOf()));

        _context->CopyResource((ID3D11Resource*)staging.Handle, (ID3D11Resource*)_backBuffer.Handle);

        MappedSubresource mapped;
        SilkMarshal.ThrowHResult(_context->Map((ID3D11Resource*)staging.Handle, 0, Map.Read, 0, &mapped));

        try
        {
            byte[] pixels = new byte[width * height * 4];
            int rowLength = width * 4;

            for (int y = 0; y < height; y++)
            {
                Marshal.Copy((nint)mapped.PData + (y * (int)mapped.RowPitch), pixels, y * rowLength, rowLength);
            }

            return pixels;
        }
        finally
        {
            _context->Unmap((ID3D11Resource*)staging.Handle, 0);
            staging.Dispose();

            ID3D11RenderTargetView* renderTargetView = _renderTargetView.Handle;
            _context->OMSetRenderTargets(1, &renderTargetView, _depthStencilView.Handle);
        }
    }

    public void Dispose()
    {
        ReleaseBackBufferViews();
        _swapChain.Dispose();
    }

    private void UnbindRenderTargets() => _context->OMSetRenderTargets(0, null, null);

    private void CreateBackBufferViews(int width, int height)
    {
        _backBuffer = _swapChain.Get().GetBuffer<ID3D11Texture2D>(0);

        RenderTargetViewDesc renderTargetDescription = new()
        {
            Format = _useSrgbBackBuffer ? DxgiFormat.FormatR8G8B8A8UnormSrgb : BackBufferFormat,
            ViewDimension = RtvDimension.Texture2D
        };

        SilkMarshal.ThrowHResult(_device->CreateRenderTargetView(
            (ID3D11Resource*)_backBuffer.Handle,
            &renderTargetDescription,
            _renderTargetView.GetAddressOf()));

        Texture2DDesc depthDescription = new()
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = DxgiFormat.FormatD24UnormS8Uint,
            SampleDesc = new SampleDesc { Count = 1, Quality = 0 },
            Usage = Usage.Default,
            BindFlags = (uint)BindFlag.DepthStencil,
            CPUAccessFlags = (uint)CpuAccessFlag.None,
            MiscFlags = 0
        };

        SilkMarshal.ThrowHResult(_device->CreateTexture2D(&depthDescription, null, _depthTexture.GetAddressOf()));
        SilkMarshal.ThrowHResult(_device->CreateDepthStencilView(
            (ID3D11Resource*)_depthTexture.Handle,
            null,
            _depthStencilView.GetAddressOf()));

        Viewport viewport = new()
        {
            TopLeftX = 0.0f,
            TopLeftY = 0.0f,
            Width = width,
            Height = height,
            MinDepth = 0.0f,
            MaxDepth = 1.0f
        };

        _context->RSSetViewports(1, &viewport);

        Box2D<int> scissorRect = new(0, 0, width, height);
        _context->RSSetScissorRects(1, &scissorRect);
    }

    private void ReleaseBackBufferViews()
    {
        UnbindRenderTargets();

        _renderTargetView.Dispose();
        _renderTargetView = default;

        _depthStencilView.Dispose();
        _depthStencilView = default;

        _depthTexture.Dispose();
        _depthTexture = default;

        _backBuffer.Dispose();
        _backBuffer = default;
    }
}
