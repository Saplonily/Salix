using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Silk.NET.OpenGL;
using GLUniformType = Silk.NET.OpenGL.UniformType;

namespace Salix.Graphics.OpenGL33;

/// <summary>
/// OpenGL 3.3 Core Profile rendering device implementation. VertexArray maps directly to a VAO, viewports and scissor
/// rectangles are converted internally from the top-left origin to OpenGL's bottom-left origin, and the current program,
/// VAO, and framebuffer are mirrored to skip redundant calls.
/// </summary>
internal sealed unsafe partial class OpenGL33RenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    private readonly GL _gl;
    private readonly bool _hasInternalFormatQuery2;
    private readonly ResourceTable<OpenGLResource> _resources = new();
    private readonly Dictionary<SamplerState, uint> _nonMipmapSamplers = [];
    private readonly List<OpenGLTextureResource> _textureSlots = [];
    private readonly List<OpenGLSamplerResource> _samplerSlots = [];

    private int _screenWidth;
    private int _screenHeight;

    private uint _boundProgram;
    private uint _boundVertexArray;
    private uint _boundFramebuffer;
    private ResourceId _boundPipeline = ResourceId.Invalid;
    private bool _scissorEnabled;
    private bool _framebufferSrgbEnabled;
    private bool _multisampleEnabled;
    private int _maximumSamples = -1;
    private ResourceId _srgbResolveProgram = ResourceId.Invalid;
    private uint _emptyVertexArray;
    private int _srgbResolveSampleCountLocation;

    private long _nextDrawListId = 1;
    private DrawListState? _activeDrawList;

    public OpenGL33RenderingDeviceBackend(GL gl, GraphicsOptions options, int screenWidth, int screenHeight)
    {
        _gl = gl;
        int version = gl.GetInteger(GLEnum.MajorVersion) * 10 + gl.GetInteger(GLEnum.MinorVersion);
        _hasInternalFormatQuery2 = version >= 43 || gl.IsExtensionPresent("GL_ARB_internalformat_query2");
        Capabilities = GetCapabilities(version);
        _screenWidth = screenWidth;
        _screenHeight = screenHeight;
        ScreenFormat = new FramebufferFormat(
            new AttachmentFormat(options.UseSrgbBackbuffer ? DataFormat.R8G8B8A8Srgb : DataFormat.R8G8B8A8Unorm),
            new AttachmentFormat(DataFormat.Depth24Stencil8));

        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        _gl.Disable(EnableCap.ScissorTest);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Less);
        _gl.FrontFace(FrontFaceDirection.Ccw);
        // Filter across adjacent cube faces, as D3D11 does for linear cube sampling.
        _gl.Enable(EnableCap.TextureCubeMapSeamless);

        if (options.UseSrgbBackbuffer)
        {
            _gl.Enable(EnableCap.FramebufferSrgb);
        }
        else
        {
            _gl.Disable(EnableCap.FramebufferSrgb);
        }

        _framebufferSrgbEnabled = options.UseSrgbBackbuffer;
        _multisampleEnabled = _gl.IsEnabled(EnableCap.Multisample);
    }

    public string BackendName => "OpenGL33";

    public GraphicsCapabilities Capabilities { get; }

    public FramebufferFormat ScreenFormat { get; }

    /// <summary>Updates the default framebuffer size baseline when the client area changes.</summary>
    public void SetScreenSize(int width, int height)
    {
        _screenWidth = width;
        _screenHeight = height;
    }


    public void Dispose()
    {
        if (_emptyVertexArray != 0)
        {
            _gl.DeleteVertexArray(_emptyVertexArray);
        }

        foreach (OpenGLResource resource in _resources.Drain())
        {
            resource.Destroy(_gl);
        }

        foreach (uint cachedSampler in _nonMipmapSamplers.Values)
        {
            var handle = cachedSampler;
            _gl.DeleteSamplers(1, &handle);
        }

        _nonMipmapSamplers.Clear();
        _activeDrawList = null;
    }

    private T Get<T>(ResourceId resourceId)
        where T : OpenGLResource
    {
        if (_resources.TryGet(resourceId, out OpenGLResource? resource) && resource is T typed)
        {
            return typed;
        }

        throw new InvalidOperationException(SR.ResourceTypeMismatch(resourceId, typeof(T).Name));
    }

    private sealed class DrawListState
    {
        public long Id;
        public int Width;
        public int Height;
        public required FramebufferFormat FramebufferFormat;
        public int SampleCount = 1;
        public bool HasStencil;
        public byte StencilReference;
        public ResourceId Pipeline = ResourceId.Invalid;
        public ResourceId VertexArray = ResourceId.Invalid;
        public ResourceId IndexArray = ResourceId.Invalid;
        public readonly SortedList<uint, ResourceId> UniformSets = [];
    }
}

