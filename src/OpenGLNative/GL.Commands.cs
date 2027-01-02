namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class GL
{
    internal delegate* unmanaged<BufferTarget, uint, void> BindBuffer;
    internal delegate* unmanaged<BufferTarget, nint, void*, BufferUsage, void> BufferData;
    internal delegate* unmanaged<BufferTarget, nint, nint, void*, void> BufferSubData;
    internal delegate* unmanaged<BufferTarget, uint, uint, void> BindBufferBase;
    private delegate* unmanaged<int, uint*, void> _genBuffers;
    private delegate* unmanaged<int, uint*, void> _deleteBuffers;
    internal delegate* unmanaged<uint, void> BindVertexArray;
    internal delegate* unmanaged<uint, void> EnableVertexAttribArray;
    private delegate* unmanaged<uint, int, PixelType, byte, int, void*, void> _vertexAttribPointer;
    internal delegate* unmanaged<uint, uint, void> VertexAttribDivisor;
    private delegate* unmanaged<int, uint*, void> _genVertexArrays;
    private delegate* unmanaged<int, uint*, void> _deleteVertexArrays;
    internal delegate* unmanaged<TextureTarget, uint, void> BindTexture;
    internal delegate* unmanaged<TextureTarget, int, InternalFormat, int, int, int, PixelFormat, PixelType, void*, void> TexImage2D;
    internal delegate* unmanaged<TextureTarget, int, InternalFormat, int, int, int, int, PixelFormat, PixelType, void*, void> TexImage3D;
    internal delegate* unmanaged<TextureTarget, int, int, int, int, int, PixelFormat, PixelType, void*, void> TexSubImage2D;
    internal delegate* unmanaged<TextureTarget, int, int, int, int, int, int, int, PixelFormat, PixelType, void*, void> TexSubImage3D;
    internal delegate* unmanaged<TextureTarget, TextureParameterName, int, void> TexParameter;
    internal delegate* unmanaged<PixelStoreParameter, int, void> PixelStore;
    private delegate* unmanaged<int, uint*, void> _genTextures;
    private delegate* unmanaged<int, uint*, void> _deleteTextures;
    private delegate* unmanaged<int, uint*, void> _genSamplers;
    private delegate* unmanaged<int, uint*, void> _deleteSamplers;
    private delegate* unmanaged<uint, SamplerParameterName, int, void> _samplerParameteri;
    private delegate* unmanaged<uint, SamplerParameterName, float, void> _samplerParameterf;
    internal delegate* unmanaged<uint, uint, void> BindSampler;
    private delegate* unmanaged<int, uint*, void> _genFramebuffers;
    private delegate* unmanaged<int, uint*, void> _deleteFramebuffers;
    internal delegate* unmanaged<FramebufferTarget, uint, void> BindFramebuffer;
    internal delegate* unmanaged<FramebufferTarget, FramebufferAttachment, TextureTarget, uint, int, void> FramebufferTexture2D;
    internal delegate* unmanaged<FramebufferTarget, GLEnum> CheckFramebufferStatus;
    private delegate* unmanaged<int, DrawBufferMode*, void> _drawBuffers;
    internal delegate* unmanaged<ReadBufferMode, void> ReadBuffer;
    internal delegate* unmanaged<int, int, int, int, int, int, int, int, ClearBufferMask, BlitFramebufferFilter, void> BlitFramebuffer;
    private delegate* unmanaged<EnableCap, void> _enable;
    private delegate* unmanaged<EnableCap, void> _disable;
    internal delegate* unmanaged<PrimitiveType, int, int, void> DrawArrays;
    internal delegate* unmanaged<PrimitiveType, int, int, int, void> DrawArraysInstanced;
    internal delegate* unmanaged<PrimitiveType, int, DrawElementsType, void*, void> DrawElements;
    internal delegate* unmanaged<PrimitiveType, int, DrawElementsType, void*, int, void> DrawElementsInstanced;
    internal delegate* unmanaged<uint, void> UseProgram;
    internal delegate* unmanaged<float, float, float, float, void> ClearColor;
    internal delegate* unmanaged<ClearBufferMask, void> Clear;
    private delegate* unmanaged<BufferKind, int, float*, void> _clearBufferfv;
    private delegate* unmanaged<GLEnum, int, float, int, void> _clearBufferfi;
    internal delegate* unmanaged<int, int, int, int, void> Viewport;
    internal delegate* unmanaged<int, int, int, int, void> Scissor;
    internal delegate* unmanaged<TextureUnit, void> ActiveTexture;
    internal delegate* unmanaged<DepthFunction, void> DepthFunc;
    private delegate* unmanaged<byte, void> _depthMask;
    internal delegate* unmanaged<TriangleFace, void> CullFace;
    internal delegate* unmanaged<FrontFaceDirection, void> FrontFace;
    private delegate* unmanaged<BlendingFactor, BlendingFactor, BlendingFactor, BlendingFactor, void> _blendFuncSeparate;
    private delegate* unmanaged<BlendEquation, BlendEquation, void> _blendEquationSeparate;
    internal delegate* unmanaged<TriangleFace, StencilFunction, int, uint, void> StencilFuncSeparate;
    internal delegate* unmanaged<TriangleFace, StencilOp, StencilOp, StencilOp, void> StencilOpSeparate;
    internal delegate* unmanaged<TriangleFace, uint, void> StencilMaskSeparate;
    internal delegate* unmanaged<uint, void> StencilMask;
    internal delegate* unmanaged<int, int, int, int, PixelFormat, PixelType, void*, void> ReadPixels;

    private void LoadCommands(Func<string, nint> load)
    {
        BindBuffer = (delegate* unmanaged<BufferTarget, uint, void>)load("glBindBuffer");
        BufferData = (delegate* unmanaged<BufferTarget, nint, void*, BufferUsage, void>)load("glBufferData");
        BufferSubData = (delegate* unmanaged<BufferTarget, nint, nint, void*, void>)load("glBufferSubData");
        BindBufferBase = (delegate* unmanaged<BufferTarget, uint, uint, void>)load("glBindBufferBase");
        _genBuffers = (delegate* unmanaged<int, uint*, void>)load("glGenBuffers");
        _deleteBuffers = (delegate* unmanaged<int, uint*, void>)load("glDeleteBuffers");
        BindVertexArray = (delegate* unmanaged<uint, void>)load("glBindVertexArray");
        EnableVertexAttribArray = (delegate* unmanaged<uint, void>)load("glEnableVertexAttribArray");
        _vertexAttribPointer = (delegate* unmanaged<uint, int, PixelType, byte, int, void*, void>)load("glVertexAttribPointer");
        VertexAttribDivisor = (delegate* unmanaged<uint, uint, void>)load("glVertexAttribDivisor");
        _genVertexArrays = (delegate* unmanaged<int, uint*, void>)load("glGenVertexArrays");
        _deleteVertexArrays = (delegate* unmanaged<int, uint*, void>)load("glDeleteVertexArrays");
        BindTexture = (delegate* unmanaged<TextureTarget, uint, void>)load("glBindTexture");
        TexImage2D = (delegate* unmanaged<TextureTarget, int, InternalFormat, int, int, int, PixelFormat, PixelType, void*, void>)load("glTexImage2D");
        TexImage3D = (delegate* unmanaged<TextureTarget, int, InternalFormat, int, int, int, int, PixelFormat, PixelType, void*, void>)load("glTexImage3D");
        TexSubImage2D = (delegate* unmanaged<TextureTarget, int, int, int, int, int, PixelFormat, PixelType, void*, void>)load("glTexSubImage2D");
        TexSubImage3D = (delegate* unmanaged<TextureTarget, int, int, int, int, int, int, int, PixelFormat, PixelType, void*, void>)load("glTexSubImage3D");
        TexParameter = (delegate* unmanaged<TextureTarget, TextureParameterName, int, void>)load("glTexParameteri");
        PixelStore = (delegate* unmanaged<PixelStoreParameter, int, void>)load("glPixelStorei");
        _genTextures = (delegate* unmanaged<int, uint*, void>)load("glGenTextures");
        _deleteTextures = (delegate* unmanaged<int, uint*, void>)load("glDeleteTextures");
        _genSamplers = (delegate* unmanaged<int, uint*, void>)load("glGenSamplers");
        _deleteSamplers = (delegate* unmanaged<int, uint*, void>)load("glDeleteSamplers");
        _samplerParameteri = (delegate* unmanaged<uint, SamplerParameterName, int, void>)load("glSamplerParameteri");
        _samplerParameterf = (delegate* unmanaged<uint, SamplerParameterName, float, void>)load("glSamplerParameterf");
        BindSampler = (delegate* unmanaged<uint, uint, void>)load("glBindSampler");
        _genFramebuffers = (delegate* unmanaged<int, uint*, void>)load("glGenFramebuffers");
        _deleteFramebuffers = (delegate* unmanaged<int, uint*, void>)load("glDeleteFramebuffers");
        BindFramebuffer = (delegate* unmanaged<FramebufferTarget, uint, void>)load("glBindFramebuffer");
        FramebufferTexture2D = (delegate* unmanaged<FramebufferTarget, FramebufferAttachment, TextureTarget, uint, int, void>)load("glFramebufferTexture2D");
        CheckFramebufferStatus = (delegate* unmanaged<FramebufferTarget, GLEnum>)load("glCheckFramebufferStatus");
        _drawBuffers = (delegate* unmanaged<int, DrawBufferMode*, void>)load("glDrawBuffers");
        ReadBuffer = (delegate* unmanaged<ReadBufferMode, void>)load("glReadBuffer");
        BlitFramebuffer = (delegate* unmanaged<int, int, int, int, int, int, int, int, ClearBufferMask, BlitFramebufferFilter, void>)load("glBlitFramebuffer");
        _enable = (delegate* unmanaged<EnableCap, void>)load("glEnable");
        _disable = (delegate* unmanaged<EnableCap, void>)load("glDisable");
        DrawArrays = (delegate* unmanaged<PrimitiveType, int, int, void>)load("glDrawArrays");
        DrawArraysInstanced = (delegate* unmanaged<PrimitiveType, int, int, int, void>)load("glDrawArraysInstanced");
        DrawElements = (delegate* unmanaged<PrimitiveType, int, DrawElementsType, void*, void>)load("glDrawElements");
        DrawElementsInstanced = (delegate* unmanaged<PrimitiveType, int, DrawElementsType, void*, int, void>)load("glDrawElementsInstanced");
        UseProgram = (delegate* unmanaged<uint, void>)load("glUseProgram");
        ClearColor = (delegate* unmanaged<float, float, float, float, void>)load("glClearColor");
        Clear = (delegate* unmanaged<ClearBufferMask, void>)load("glClear");
        _clearBufferfv = (delegate* unmanaged<BufferKind, int, float*, void>)load("glClearBufferfv");
        _clearBufferfi = (delegate* unmanaged<GLEnum, int, float, int, void>)load("glClearBufferfi");
        Viewport = (delegate* unmanaged<int, int, int, int, void>)load("glViewport");
        Scissor = (delegate* unmanaged<int, int, int, int, void>)load("glScissor");
        ActiveTexture = (delegate* unmanaged<TextureUnit, void>)load("glActiveTexture");
        DepthFunc = (delegate* unmanaged<DepthFunction, void>)load("glDepthFunc");
        _depthMask = (delegate* unmanaged<byte, void>)load("glDepthMask");
        CullFace = (delegate* unmanaged<TriangleFace, void>)load("glCullFace");
        FrontFace = (delegate* unmanaged<FrontFaceDirection, void>)load("glFrontFace");
        _blendFuncSeparate = (delegate* unmanaged<BlendingFactor, BlendingFactor, BlendingFactor, BlendingFactor, void>)load("glBlendFuncSeparate");
        _blendEquationSeparate = (delegate* unmanaged<BlendEquation, BlendEquation, void>)load("glBlendEquationSeparate");
        StencilFuncSeparate = (delegate* unmanaged<TriangleFace, StencilFunction, int, uint, void>)load("glStencilFuncSeparate");
        StencilOpSeparate = (delegate* unmanaged<TriangleFace, StencilOp, StencilOp, StencilOp, void>)load("glStencilOpSeparate");
        StencilMaskSeparate = (delegate* unmanaged<TriangleFace, uint, void>)load("glStencilMaskSeparate");
        StencilMask = (delegate* unmanaged<uint, void>)load("glStencilMask");
        ReadPixels = (delegate* unmanaged<int, int, int, int, PixelFormat, PixelType, void*, void>)load("glReadPixels");
    }

    private static uint Generate(delegate* unmanaged<int, uint*, void> generate)
    {
        uint handle;
        generate(1, &handle);
        return handle;
    }

    internal uint GenBuffer() => Generate(_genBuffers);
    internal void DeleteBuffer(uint handle) => _deleteBuffers(1, &handle);
    internal uint GenVertexArray() => Generate(_genVertexArrays);
    internal void DeleteVertexArray(uint handle) => _deleteVertexArrays(1, &handle);
    internal uint GenTexture() => Generate(_genTextures);
    internal void DeleteTexture(uint handle) => _deleteTextures(1, &handle);
    internal uint GenSampler() => Generate(_genSamplers);
    internal void DeleteSampler(uint handle) => _deleteSamplers(1, &handle);
    internal uint GenFramebuffer() => Generate(_genFramebuffers);
    internal void DeleteFramebuffer(uint handle) => _deleteFramebuffers(1, &handle);

    internal void SamplerParameter(uint sampler, SamplerParameterName name, int value) => _samplerParameteri(sampler, name, value);
    internal void SamplerParameter(uint sampler, SamplerParameterName name, float value) => _samplerParameterf(sampler, name, value);
    internal void VertexAttribPointer(uint index, int size, PixelType type, bool normalized, int stride, void* pointer)
        => _vertexAttribPointer(index, size, type, normalized ? (byte)1 : (byte)0, stride, pointer);

    internal void DrawBuffers(ReadOnlySpan<DrawBufferMode> buffers)
    {
        fixed (DrawBufferMode* pointer = buffers) _drawBuffers(buffers.Length, pointer);
    }

    internal void Enable(EnableCap cap) => _enable(cap);
    internal void Disable(EnableCap cap) => _disable(cap);
    internal void BlendFuncSeparate(BlendingFactor srcRgb, BlendingFactor dstRgb, BlendingFactor srcAlpha, BlendingFactor dstAlpha)
        => _blendFuncSeparate(srcRgb, dstRgb, srcAlpha, dstAlpha);
    internal void BlendEquationSeparate(BlendEquation rgb, BlendEquation alpha) => _blendEquationSeparate(rgb, alpha);
    internal void ClearBuffer(BufferKind buffer, int index, float* values) => _clearBufferfv(buffer, index, values);
    internal void ClearBuffer(GLEnum buffer, int index, float depth, byte stencil) => _clearBufferfi(buffer, index, depth, stencil);
    internal void DepthMask(bool enabled) => _depthMask(enabled ? (byte)1 : (byte)0);
}
