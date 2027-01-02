using System.Runtime.InteropServices.JavaScript;

namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class GL
{
    internal uint GenBuffer()
        => CheckHandle(JSGenBuffer(_context), "createBuffer");
    [JSImport("createBuffer", Module)]
    private static partial int JSGenBuffer(JSObject context);

    internal void DeleteBuffer(uint id)
        => JSDeleteBuffer(_context, (int)id);
    [JSImport("deleteBuffer", Module)]
    private static partial void JSDeleteBuffer(JSObject context, int id);

    internal uint GenVertexArray()
        => CheckHandle(JSGenVertexArray(_context), "createVertexArray");
    [JSImport("createVertexArray", Module)]
    private static partial int JSGenVertexArray(JSObject context);

    internal void DeleteVertexArray(uint id)
        => JSDeleteVertexArray(_context, (int)id);
    [JSImport("deleteVertexArray", Module)]
    private static partial void JSDeleteVertexArray(JSObject context, int id);

    internal uint GenTexture()
        => CheckHandle(JSGenTexture(_context), "createTexture");
    [JSImport("createTexture", Module)]
    private static partial int JSGenTexture(JSObject context);

    internal void DeleteTexture(uint id)
        => JSDeleteTexture(_context, (int)id);
    [JSImport("deleteTexture", Module)]
    private static partial void JSDeleteTexture(JSObject context, int id);

    internal uint GenSampler()
        => CheckHandle(JSGenSampler(_context), "createSampler");
    [JSImport("createSampler", Module)]
    private static partial int JSGenSampler(JSObject context);

    internal void DeleteSampler(uint id)
        => JSDeleteSampler(_context, (int)id);
    [JSImport("deleteSampler", Module)]
    private static partial void JSDeleteSampler(JSObject context, int id);

    internal uint GenFramebuffer()
        => CheckHandle(JSGenFramebuffer(_context), "createFramebuffer");
    [JSImport("createFramebuffer", Module)]
    private static partial int JSGenFramebuffer(JSObject context);

    internal void DeleteFramebuffer(uint id)
        => JSDeleteFramebuffer(_context, (int)id);
    [JSImport("deleteFramebuffer", Module)]
    private static partial void JSDeleteFramebuffer(JSObject context, int id);

    internal uint GenRenderbuffer()
        => CheckHandle(JSGenRenderbuffer(_context), "createRenderbuffer");
    [JSImport("createRenderbuffer", Module)]
    private static partial int JSGenRenderbuffer(JSObject context);

    internal void DeleteRenderbuffer(uint id)
        => JSDeleteRenderbuffer(_context, (int)id);
    [JSImport("deleteRenderbuffer", Module)]
    private static partial void JSDeleteRenderbuffer(JSObject context, int id);

    internal uint CreateProgram()
        => CheckHandle(JSCreateProgram(_context), "createProgram");
    [JSImport("createProgram", Module)]
    private static partial int JSCreateProgram(JSObject context);

    internal void DeleteProgram(uint id)
        => JSDeleteProgram(_context, (int)id);
    [JSImport("deleteProgram", Module)]
    private static partial void JSDeleteProgram(JSObject context, int id);

    internal uint CreateShader(ShaderType type)
        => CheckHandle(JSCreateShader(_context, (int)type), "createShader");
    [JSImport("createShader", Module)]
    private static partial int JSCreateShader(JSObject context, int type);

    internal void DeleteShader(uint id)
        => JSDeleteShader(_context, (int)id);
    [JSImport("deleteShader", Module)]
    private static partial void JSDeleteShader(JSObject context, int id);

    internal void BindBuffer(BufferTarget target, uint buffer)
        => JSBindBuffer(_context, (int)target, (int)buffer);
    [JSImport("bindBuffer", Module)]
    private static partial void JSBindBuffer(JSObject context, int target, int buffer);

    internal void BindBufferBase(BufferTarget target, uint index, uint buffer)
        => JSBindBufferBase(_context, (int)target, (int)index, (int)buffer);
    [JSImport("bindBufferBase", Module)]
    private static partial void JSBindBufferBase(JSObject context, int target, int index, int buffer);

    internal void BindVertexArray(uint array)
        => JSBindVertexArray(_context, (int)array);
    [JSImport("bindVertexArray", Module)]
    private static partial void JSBindVertexArray(JSObject context, int array);

    internal void EnableVertexAttribArray(uint index)
        => JSEnableVertexAttribArray(_context, (int)index);
    [JSImport("enableVertexAttribArray", Module)]
    private static partial void JSEnableVertexAttribArray(JSObject context, int index);

    internal void VertexAttribDivisor(uint index, uint divisor)
        => JSVertexAttribDivisor(_context, (int)index, (int)divisor);
    [JSImport("vertexAttribDivisor", Module)]
    private static partial void JSVertexAttribDivisor(JSObject context, int index, int divisor);

    internal void VertexAttribPointer(uint index, int size, PixelType type, bool normalized, int stride, void* offset)
        => JSVertexAttribPointer(_context, (int)index, size, (int)type, normalized, stride, (int)offset);
    [JSImport("vertexAttribPointer", Module)]
    private static partial void JSVertexAttribPointer(JSObject context, int index, int size, int type, bool normalized, int stride, int offset);

    internal void BindTexture(TextureTarget target, uint texture)
        => JSBindTexture(_context, (int)target, (int)texture);
    [JSImport("bindTexture", Module)]
    private static partial void JSBindTexture(JSObject context, int target, int texture);

    internal void BindSampler(uint unit, uint sampler)
        => JSBindSampler(_context, (int)unit, (int)sampler);
    [JSImport("bindSampler", Module)]
    private static partial void JSBindSampler(JSObject context, int unit, int sampler);

    internal void BindFramebuffer(FramebufferTarget target, uint framebuffer)
        => JSBindFramebuffer(_context, (int)target, (int)framebuffer);
    [JSImport("bindFramebuffer", Module)]
    private static partial void JSBindFramebuffer(JSObject context, int target, int framebuffer);

    internal void FramebufferTexture2D(FramebufferTarget target, FramebufferAttachment attachment, TextureTarget textureTarget, uint texture, int level)
        => JSFramebufferTexture2D(_context, (int)target, (int)attachment, (int)textureTarget, (int)texture, level);
    [JSImport("framebufferTexture2D", Module)]
    private static partial void JSFramebufferTexture2D(JSObject context, int target, int attachment, int textureTarget, int texture, int level);

    internal GLEnum CheckFramebufferStatus(FramebufferTarget target)
        => (GLEnum)JSCheckFramebufferStatus(_context, (int)target);
    [JSImport("checkFramebufferStatus", Module)]
    private static partial int JSCheckFramebufferStatus(JSObject context, int target);

    internal void BindRenderbuffer(RenderbufferTarget target, uint renderbuffer)
        => JSBindRenderbuffer(_context, (int)target, (int)renderbuffer);
    [JSImport("bindRenderbuffer", Module)]
    private static partial void JSBindRenderbuffer(JSObject context, int target, int renderbuffer);

    internal void FramebufferRenderbuffer(FramebufferTarget target, FramebufferAttachment attachment, RenderbufferTarget renderbufferTarget, uint renderbuffer)
        => JSFramebufferRenderbuffer(_context, (int)target, (int)attachment, (int)renderbufferTarget, (int)renderbuffer);
    [JSImport("framebufferRenderbuffer", Module)]
    private static partial void JSFramebufferRenderbuffer(JSObject context, int target, int attachment, int renderbufferTarget, int renderbuffer);

    internal void RenderbufferStorageMultisample(RenderbufferTarget target, int samples, InternalFormat format, int width, int height)
        => JSRenderbufferStorageMultisample(_context, (int)target, samples, (int)format, width, height);
    [JSImport("renderbufferStorageMultisample", Module)]
    private static partial void JSRenderbufferStorageMultisample(JSObject context, int target, int samples, int format, int width, int height);

    internal int GetRenderbufferParameter(RenderbufferTarget target, GLEnum property)
        => JSGetRenderbufferParameter(_context, (int)target, (int)property);
    [JSImport("getRenderbufferParameter", Module)]
    private static partial int JSGetRenderbufferParameter(JSObject context, int target, int property);

    internal void ReadBuffer(ReadBufferMode buffer)
        => JSReadBuffer(_context, (int)buffer);
    [JSImport("readBuffer", Module)]
    private static partial void JSReadBuffer(JSObject context, int buffer);

    internal void BlitFramebuffer(int srcX0, int srcY0, int srcX1, int srcY1, int dstX0, int dstY0, int dstX1, int dstY1, ClearBufferMask mask, BlitFramebufferFilter filter)
        => JSBlitFramebuffer(_context, srcX0, srcY0, srcX1, srcY1, dstX0, dstY0, dstX1, dstY1, (int)mask, (int)filter);
    [JSImport("blitFramebuffer", Module)]
    private static partial void JSBlitFramebuffer(JSObject context, int srcX0, int srcY0, int srcX1, int srcY1, int dstX0, int dstY0, int dstX1, int dstY1, int mask, int filter);

    internal void DrawArrays(PrimitiveType mode, int first, int count)
        => JSDrawArrays(_context, (int)mode, first, count);
    [JSImport("drawArrays", Module)]
    private static partial void JSDrawArrays(JSObject context, int mode, int first, int count);

    internal void DrawArraysInstanced(PrimitiveType mode, int first, int count, int instances)
        => JSDrawArraysInstanced(_context, (int)mode, first, count, instances);
    [JSImport("drawArraysInstanced", Module)]
    private static partial void JSDrawArraysInstanced(JSObject context, int mode, int first, int count, int instances);

    internal void DrawElements(PrimitiveType mode, int count, DrawElementsType type, void* offset)
        => JSDrawElements(_context, (int)mode, count, (int)type, (int)offset);
    [JSImport("drawElements", Module)]
    private static partial void JSDrawElements(JSObject context, int mode, int count, int type, int offset);

    internal void DrawElementsInstanced(PrimitiveType mode, int count, DrawElementsType type, void* offset, int instances)
        => JSDrawElementsInstanced(_context, (int)mode, count, (int)type, (int)offset, instances);
    [JSImport("drawElementsInstanced", Module)]
    private static partial void JSDrawElementsInstanced(JSObject context, int mode, int count, int type, int offset, int instances);

    internal void BufferData(BufferTarget target, nint size, void* pointer, BufferUsage usage)
        => JSBufferData(_context, (int)target, (int)size, (int)pointer, (int)usage);
    [JSImport("bufferData", Module)]
    private static partial void JSBufferData(JSObject context, int target, int size, int pointer, int usage);

    internal void BufferSubData(BufferTarget target, nint offset, nint size, void* pointer)
        => JSBufferSubData(_context, (int)target, (int)offset, (int)size, (int)pointer);
    [JSImport("bufferSubData", Module)]
    private static partial void JSBufferSubData(JSObject context, int target, int offset, int size, int pointer);

    internal void TexImage2D(TextureTarget target, int level, InternalFormat format, int width, int height, int border, PixelFormat pixels, PixelType type, void* pointer)
        => JSTexImage2D(_context, (int)target, level, (int)format, width, height, border, (int)pixels, (int)type, (int)pointer);
    [JSImport("texImage2D", Module)]
    private static partial void JSTexImage2D(JSObject context, int target, int level, int format, int width, int height, int border, int pixels, int type, int pointer);

    internal void TexImage3D(TextureTarget target, int level, InternalFormat format, int width, int height, int depth, int border, PixelFormat pixels, PixelType type, void* pointer)
        => JSTexImage3D(_context, (int)target, level, (int)format, width, height, depth, border, (int)pixels, (int)type, (int)pointer);
    [JSImport("texImage3D", Module)]
    private static partial void JSTexImage3D(JSObject context, int target, int level, int format, int width, int height, int depth, int border, int pixels, int type, int pointer);

    internal void TexSubImage2D(TextureTarget target, int level, int x, int y, int width, int height, PixelFormat pixels, PixelType type, void* pointer)
        => JSTexSubImage2D(_context, (int)target, level, x, y, width, height, (int)pixels, (int)type, (int)pointer);
    [JSImport("texSubImage2D", Module)]
    private static partial void JSTexSubImage2D(JSObject context, int target, int level, int x, int y, int width, int height, int pixels, int type, int pointer);

    internal void TexSubImage3D(TextureTarget target, int level, int x, int y, int z, int width, int height, int depth, PixelFormat pixels, PixelType type, void* pointer)
        => JSTexSubImage3D(_context, (int)target, level, x, y, z, width, height, depth, (int)pixels, (int)type, (int)pointer);
    [JSImport("texSubImage3D", Module)]
    private static partial void JSTexSubImage3D(JSObject context, int target, int level, int x, int y, int z, int width, int height, int depth, int pixels, int type, int pointer);

    internal void ReadPixels(int x, int y, int width, int height, PixelFormat format, PixelType type, void* pointer)
        => JSReadPixels(_context, x, y, width, height, (int)format, (int)type, (int)pointer);
    [JSImport("readPixels", Module)]
    private static partial void JSReadPixels(JSObject context, int x, int y, int width, int height, int format, int type, int pointer);

    internal void CompileShader(uint shader)
        => JSCompileShader(_context, (int)shader);
    [JSImport("compileShader", Module)]
    private static partial void JSCompileShader(JSObject context, int shader);

    internal void AttachShader(uint program, uint shader)
        => JSAttachShader(_context, (int)program, (int)shader);
    [JSImport("attachShader", Module)]
    private static partial void JSAttachShader(JSObject context, int program, int shader);

    internal void DetachShader(uint program, uint shader)
        => JSDetachShader(_context, (int)program, (int)shader);
    [JSImport("detachShader", Module)]
    private static partial void JSDetachShader(JSObject context, int program, int shader);

    internal void LinkProgram(uint program)
        => JSLinkProgram(_context, (int)program);
    [JSImport("linkProgram", Module)]
    private static partial void JSLinkProgram(JSObject context, int program);

    internal void UseProgram(uint program)
        => JSUseProgram(_context, (int)program);
    [JSImport("useProgram", Module)]
    private static partial void JSUseProgram(JSObject context, int program);

    internal void UniformBlockBinding(uint program, uint block, uint binding)
        => JSUniformBlockBinding(_context, (int)program, (int)block, (int)binding);
    [JSImport("uniformBlockBinding", Module)]
    private static partial void JSUniformBlockBinding(JSObject context, int program, int block, int binding);

    internal uint GetUniformBlockIndex(uint program, string name)
        => (uint)JSGetUniformBlockIndex(_context, (int)program, name);
    [JSImport("getUniformBlockIndex", Module)]
    private static partial int JSGetUniformBlockIndex(JSObject context, int program, string name);

    internal string GetShaderInfoLog(uint shader)
        => JSGetShaderInfoLog(_context, (int)shader);
    [JSImport("getShaderInfoLog", Module)]
    private static partial string JSGetShaderInfoLog(JSObject context, int shader);

    internal string GetProgramInfoLog(uint program)
        => JSGetProgramInfoLog(_context, (int)program);
    [JSImport("getProgramInfoLog", Module)]
    private static partial string JSGetProgramInfoLog(JSObject context, int program);

    internal int GetUniformLocation(uint program, string name)
        => JSGetUniformLocation(_context, (int)program, name);
    [JSImport("getUniformLocation", Module)]
    private static partial int JSGetUniformLocation(JSObject context, int program, string name);

    internal void Uniform1(int location, int value)
        => JSUniform1i(_context, location, value);
    [JSImport("uniform1i", Module)]
    private static partial void JSUniform1i(JSObject context, int location, int value);

    internal void Uniform1(int location, float value)
        => JSUniform1f(_context, location, value);
    [JSImport("uniform1f", Module)]
    private static partial void JSUniform1f(JSObject context, int location, float value);

    internal int GetShader(uint shader, ShaderParameterName property)
        => JSGetShader(_context, (int)shader, (int)property);
    [JSImport("getShaderParameter", Module)]
    private static partial int JSGetShader(JSObject context, int shader, int property);

    internal int GetProgram(uint program, ProgramParameter property)
        => JSGetProgram(_context, (int)program, (int)property);
    [JSImport("getProgramParameter", Module)]
    private static partial int JSGetProgram(JSObject context, int program, int property);

    internal void ClearColor(float red, float green, float blue, float alpha)
        => JSClearColor(_context, red, green, blue, alpha);
    [JSImport("clearColor", Module)]
    private static partial void JSClearColor(JSObject context, float red, float green, float blue, float alpha);

    internal void Clear(ClearBufferMask mask)
        => JSClear(_context, (int)mask);
    [JSImport("clear", Module)]
    private static partial void JSClear(JSObject context, int mask);

    internal void Viewport(int x, int y, int width, int height)
        => JSViewport(_context, x, y, width, height);
    [JSImport("viewport", Module)]
    private static partial void JSViewport(JSObject context, int x, int y, int width, int height);

    internal void Scissor(int x, int y, int width, int height)
        => JSScissor(_context, x, y, width, height);
    [JSImport("scissor", Module)]
    private static partial void JSScissor(JSObject context, int x, int y, int width, int height);

    internal void ActiveTexture(TextureUnit unit)
        => JSActiveTexture(_context, (int)unit);
    [JSImport("activeTexture", Module)]
    private static partial void JSActiveTexture(JSObject context, int unit);

    internal void DepthFunc(DepthFunction func)
        => JSDepthFunc(_context, (int)func);
    [JSImport("depthFunc", Module)]
    private static partial void JSDepthFunc(JSObject context, int func);

    internal void DepthMask(bool enabled)
        => JSDepthMask(_context, enabled);
    [JSImport("depthMask", Module)]
    private static partial void JSDepthMask(JSObject context, bool enabled);

    internal void CullFace(TriangleFace face)
        => JSCullFace(_context, (int)face);
    [JSImport("cullFace", Module)]
    private static partial void JSCullFace(JSObject context, int face);

    internal void FrontFace(FrontFaceDirection direction)
        => JSFrontFace(_context, (int)direction);
    [JSImport("frontFace", Module)]
    private static partial void JSFrontFace(JSObject context, int direction);

    internal void StencilFuncSeparate(TriangleFace face, StencilFunction func, int reference, uint mask)
        => JSStencilFuncSeparate(_context, (int)face, (int)func, reference, (int)mask);
    [JSImport("stencilFuncSeparate", Module)]
    private static partial void JSStencilFuncSeparate(JSObject context, int face, int func, int reference, int mask);

    internal void StencilOpSeparate(TriangleFace face, StencilOp fail, StencilOp depthFail, StencilOp pass)
        => JSStencilOpSeparate(_context, (int)face, (int)fail, (int)depthFail, (int)pass);
    [JSImport("stencilOpSeparate", Module)]
    private static partial void JSStencilOpSeparate(JSObject context, int face, int fail, int depthFail, int pass);

    internal void StencilMaskSeparate(TriangleFace face, uint mask)
        => JSStencilMaskSeparate(_context, (int)face, (int)mask);
    [JSImport("stencilMaskSeparate", Module)]
    private static partial void JSStencilMaskSeparate(JSObject context, int face, int mask);

    internal void StencilMask(uint mask)
        => JSStencilMask(_context, (int)mask);
    [JSImport("stencilMask", Module)]
    private static partial void JSStencilMask(JSObject context, int mask);

    internal void Enable(EnableCap cap)
        => JSEnable(_context, (int)cap);
    [JSImport("enable", Module)]
    private static partial void JSEnable(JSObject context, int cap);

    internal void Disable(EnableCap cap)
        => JSDisable(_context, (int)cap);
    [JSImport("disable", Module)]
    private static partial void JSDisable(JSObject context, int cap);

    internal void BlendFuncSeparate(BlendingFactor srcRgb, BlendingFactor dstRgb, BlendingFactor srcAlpha, BlendingFactor dstAlpha)
        => JSBlendFuncSeparate(_context, (int)srcRgb, (int)dstRgb, (int)srcAlpha, (int)dstAlpha);
    [JSImport("blendFuncSeparate", Module)]
    private static partial void JSBlendFuncSeparate(JSObject context, int srcRgb, int dstRgb, int srcAlpha, int dstAlpha);

    internal void BlendEquationSeparate(BlendEquation rgb, BlendEquation alpha)
        => JSBlendEquationSeparate(_context, (int)rgb, (int)alpha);
    [JSImport("blendEquationSeparate", Module)]
    private static partial void JSBlendEquationSeparate(JSObject context, int rgb, int alpha);

    internal GLEnum GetError()
        => (GLEnum)JSGetError(_context);
    [JSImport("getError", Module)]
    private static partial int JSGetError(JSObject context);

    internal bool IsContextLost()
        => JSIsContextLost(_context);
    [JSImport("isContextLost", Module)]
    private static partial bool JSIsContextLost(JSObject context);

    internal void PixelStore(PixelStoreParameter parameter, int value)
        => JSPixelStorei(_context, (int)parameter, value);
    [JSImport("pixelStorei", Module)]
    private static partial void JSPixelStorei(JSObject context, int parameter, int value);

    internal void TexParameter(TextureTarget target, TextureParameterName name, int value)
        => JSTexParameteri(_context, (int)target, (int)name, value);
    [JSImport("texParameteri", Module)]
    private static partial void JSTexParameteri(JSObject context, int target, int name, int value);

    internal void SamplerParameter(uint sampler, SamplerParameterName name, int value)
        => JSSamplerParameteri(_context, (int)sampler, (int)name, value);
    [JSImport("samplerParameteri", Module)]
    private static partial void JSSamplerParameteri(JSObject context, int sampler, int name, int value);

    internal void SamplerParameter(uint sampler, SamplerParameterName name, float value)
        => JSSamplerParameterf(_context, (int)sampler, (int)name, value);
    [JSImport("samplerParameterf", Module)]
    private static partial void JSSamplerParameterf(JSObject context, int sampler, int name, float value);

    internal void ClearBuffer(GLEnum buffer, int index, float depth, byte stencil)
        => JSClearBufferfi(_context, (int)buffer, index, depth, (int)stencil);
    [JSImport("clearBufferfi", Module)]
    private static partial void JSClearBufferfi(JSObject context, int buffer, int index, float depth, int stencil);

    internal void ClearBuffer(BufferKind buffer, int index, float* values)
        => JSClearBufferfv(_context, (int)buffer, index, (int)values);
    [JSImport("clearBufferfv", Module)]
    private static partial void JSClearBufferfv(JSObject context, int buffer, int index, int values);

    internal int GetInteger(GLEnum name)
        => JSGetInteger(_context, (int)name);
    [JSImport("getParameter", Module)]
    private static partial int JSGetInteger(JSObject context, int name);

    internal bool SupportsSampleCount(GLEnum target, InternalFormat format, int samples)
        => JSSupportsSampleCount(_context, (int)target, (int)format, samples);
    [JSImport("supportsSampleCount", Module)]
    private static partial bool JSSupportsSampleCount(JSObject context, int target, int format, int samples);

    internal void Enable(EnableCap cap, uint index)
        => JSEnablei(_context, (int)cap, (int)index);
    [JSImport("enableiOES", Module)]
    private static partial void JSEnablei(JSObject context, int cap, int index);

    internal void Disable(EnableCap cap, uint index)
        => JSDisablei(_context, (int)cap, (int)index);
    [JSImport("disableiOES", Module)]
    private static partial void JSDisablei(JSObject context, int cap, int index);

    internal void BlendFuncSeparate(uint index, BlendingFactor srcRgb, BlendingFactor dstRgb, BlendingFactor srcAlpha, BlendingFactor dstAlpha)
        => JSBlendFuncSeparatei(_context, (int)index, (int)srcRgb, (int)dstRgb, (int)srcAlpha, (int)dstAlpha);
    [JSImport("blendFuncSeparateiOES", Module)]
    private static partial void JSBlendFuncSeparatei(JSObject context, int index, int srcRgb, int dstRgb, int srcAlpha, int dstAlpha);

    internal void BlendEquationSeparate(uint index, BlendEquation rgb, BlendEquation alpha)
        => JSBlendEquationSeparatei(_context, (int)index, (int)rgb, (int)alpha);
    [JSImport("blendEquationSeparateiOES", Module)]
    private static partial void JSBlendEquationSeparatei(JSObject context, int index, int rgb, int alpha);
}
