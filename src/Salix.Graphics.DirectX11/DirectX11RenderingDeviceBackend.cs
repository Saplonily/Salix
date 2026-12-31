using System.Runtime.InteropServices;
using System.Text;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D.Compilers;
using Silk.NET.Direct3D11;
using Silk.NET.Maths;
using DxgiFormat = Silk.NET.DXGI.Format;
using DxgiSampleDesc = Silk.NET.DXGI.SampleDesc;

namespace Salix.Graphics.DirectX11;

internal sealed unsafe partial class DirectX11RenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    /// <summary>
    /// DirectX 11 rendering device implementation. VertexArray records the buffer bindings and strides of a draw,
    /// render pipelines own the immutable device state objects, and uniform sets map to consecutive constant buffer,
    /// shader resource, and sampler slots. Because Direct3D 11 state is applied immediately, every draw binds the
    /// vertex buffers, index buffer, and uniform slots it needs.
    /// </summary>
    private static readonly D3DCompiler Compiler = D3DCompiler.GetApi();

    private readonly ID3D11Device* _device;
    private readonly ID3D11DeviceContext* _context;
    private readonly DirectX11SwapChain _swapChain;
    private readonly ResourceTable<DirectX11Resource> _resources = new();

    private readonly List<nint> _constantBuffers = [];
    private readonly List<nint> _shaderResources = [];
    private readonly List<nint> _samplers = [];

    private int _screenWidth;
    private int _screenHeight;

    private ResourceId _boundPipeline = ResourceId.Invalid;
    private byte _boundStencilReference;

    private long _nextDrawListId = 1;
    private DrawListState? _activeDrawList;

    public DirectX11RenderingDeviceBackend(
        ID3D11Device* device,
        ID3D11DeviceContext* context,
        DirectX11SwapChain swapChain,
        GraphicsOptions options,
        int screenWidth,
        int screenHeight)
    {
        _device = device;
        _context = context;
        _swapChain = swapChain;
        Capabilities = GetCapabilities(device->GetFeatureLevel());
        _screenWidth = screenWidth;
        _screenHeight = screenHeight;
        ScreenFormat = new FramebufferFormat(
            new AttachmentFormat(options.UseSrgbBackbuffer ? DataFormat.R8G8B8A8Srgb : DataFormat.R8G8B8A8Unorm),
            new AttachmentFormat(DataFormat.Depth24Stencil8));
    }

    public string BackendName => "DirectX11";

    public GraphicsCapabilities Capabilities { get; }

    public FramebufferFormat ScreenFormat { get; }

    /// <summary>Updates the screen size baseline used by draws that target the swap chain.</summary>
    public void SetScreenSize(int width, int height)
    {
        _screenWidth = width;
        _screenHeight = height;
    }

    public void Dispose()
    {
        foreach (DirectX11Resource resource in _resources.Drain())
        {
            resource.Destroy();
        }

        _activeDrawList = null;
    }

    private T Get<T>(ResourceId resourceId)
        where T : DirectX11Resource
    {
        if (_resources.TryGet(resourceId, out DirectX11Resource? resource) && resource is T typed)
        {
            return typed;
        }

        throw new InvalidOperationException(SR.ResourceTypeMismatch(resourceId, typeof(T).Name));
    }

    private sealed class DrawListState
    {
        public long Id;
        public required FramebufferFormat FramebufferFormat;
        public ResourceId Pipeline = ResourceId.Invalid;
        public ResourceId VertexArray = ResourceId.Invalid;
        public ResourceId IndexArray = ResourceId.Invalid;
        public byte StencilReference;
        public readonly SortedList<uint, ResourceId> UniformSets = [];
    }
}
