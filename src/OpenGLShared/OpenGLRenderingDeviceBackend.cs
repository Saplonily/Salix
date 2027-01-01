namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    private readonly GL _gl;
    private readonly OpenGLFramebufferResource _screen;
    private readonly ResourceTable<OpenGLResource> _resources = new();
    private readonly Dictionary<SamplerState, uint> _nonMipmapSamplers = [];
    private readonly List<OpenGLTextureResource> _textureSlots = [];
    private readonly List<OpenGLSamplerResource> _samplerSlots = [];

    private uint _boundProgram;
    private uint _boundVertexArray;
    private uint _boundFramebuffer;
    private ResourceId _boundPipeline = ResourceId.Invalid;
    private bool _scissorEnabled;
    private uint _emptyVertexArray;

    private long _nextDrawListId = 1;
    private DrawListState? _activeDrawList;

    public OpenGLRenderingDeviceBackend(GL gl, GraphicsOptions options, int screenWidth, int screenHeight)
    {
        _gl = gl;
        _screen = new OpenGLFramebufferResource
        {
            Handle = 0,
            Width = screenWidth,
            Height = screenHeight,
            TopRowFirst = false,
            Srgb = options.UseSrgbBackbuffer,
            Format = new FramebufferFormat(
                new AttachmentFormat(options.UseSrgbBackbuffer ? DataFormat.R8G8B8A8Srgb : DataFormat.R8G8B8A8Unorm),
                new AttachmentFormat(DataFormat.Depth24Stencil8))
        };

        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        _gl.Disable(EnableCap.ScissorTest);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Less);
        _gl.FrontFace(FrontFaceDirection.Ccw);
        Capabilities = InitializeDevice();
    }

    private GraphicsCapabilities GetLimits(ShaderFormat shaderFormat, float maximumAnisotropy,
        bool supportsWireframe, bool supportsDepthClamp, bool supportsIndependentBlend, bool supportsClampToBorder)
    {
        int colorTargets = Math.Min(_gl.GetInteger(GLEnum.MaxColorAttachments), _gl.GetInteger(GLEnum.MaxDrawBuffers));
        return new GraphicsCapabilities(
            shaderFormat: shaderFormat,
            maximumTexture2DSize: _gl.GetInteger(GLEnum.MaxTextureSize),
            maximumTexture3DSize: _gl.GetInteger(GLEnum.Max3DTextureSize),
            maximumTextureCubeSize: _gl.GetInteger(GLEnum.MaxCubeMapTextureSize),
            maximumTextureArrayLayers: _gl.GetInteger(GLEnum.MaxArrayTextureLayers),
            maximumColorAttachments: Math.Min(8, colorTargets),
            maximumVertexAttributes: _gl.GetInteger(GLEnum.MaxVertexAttribs),
            maximumUniformBufferSize: _gl.GetInteger(GLEnum.MaxUniformBlockSize),
            maximumFragmentTextureUnits: _gl.GetInteger(GLEnum.MaxTextureImageUnits),
            maximumAnisotropy: maximumAnisotropy,
            supportsWireframe: supportsWireframe,
            supportsDepthClamp: supportsDepthClamp,
            supportsIndependentBlend: supportsIndependentBlend,
            supportsClampToBorder: supportsClampToBorder);
    }

    partial void ApplyFramebufferState(OpenGLFramebufferResource target);

    public GraphicsCapabilities Capabilities { get; }

    public FramebufferFormat ScreenFormat => _screen.Format;

    public void SetScreenSize(int width, int height)
    {
        _screen.Width = width;
        _screen.Height = height;
    }

    public void FreeResource(ResourceId resourceId)
    {
        OpenGLResource resource = _resources.Remove(resourceId);
        if (resource is OpenGLFramebufferResource framebuffer && framebuffer.Handle == _boundFramebuffer)
        {
            // Deleting the bound framebuffer resets its binding to the default framebuffer.
            _boundFramebuffer = 0;
        }

        resource.Destroy(_gl);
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
        public required OpenGLFramebufferResource Target;
        public byte StencilReference;
        public ResourceId Pipeline = ResourceId.Invalid;
        public ResourceId VertexArray = ResourceId.Invalid;
        public ResourceId IndexArray = ResourceId.Invalid;
        public readonly SortedList<uint, ResourceId> UniformSets = [];
    }
}
