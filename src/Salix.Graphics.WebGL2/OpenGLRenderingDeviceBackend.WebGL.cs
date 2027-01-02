namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    private ResourceId _screenColor;
    private ResourceId _screenDepth;
    private ResourceId _screenFramebuffer;
    private uint _presentationProgram;

    public string BackendName => "WebGL2";

    private GraphicsCapabilities InitializeDevice() => GetESLimits();

    partial void InitializeBuffer(BufferTarget target, uint handle)
    {
        if (target != BufferTarget.CopyWriteBuffer) return;
        // WebGL classifies a buffer on first bind. Establish the index type without changing a game VAO.
        BindVertexArray(0);
        _gl.BindBuffer(BufferTarget.ElementArrayBuffer, handle);
        _gl.BindBuffer(BufferTarget.ElementArrayBuffer, 0);
    }

    internal void CreatePresentationProgram()
    {
        OpenGLShaderProgramResource program = LinkProgram("""
            #version 300 es
            void main() {
                vec2 p = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
                gl_Position = vec4(p * 2.0 - 1.0, 0.0, 1.0);
            }
            """u8, """
            #version 300 es
            precision highp float;
            uniform highp sampler2D screen;
            uniform bool encodeSrgb;
            out vec4 color;
            void main() {
                vec4 pixel = texelFetch(screen, ivec2(gl_FragCoord.xy), 0);
                if (encodeSrgb) {
                    vec3 rgb = pixel.rgb;
                    pixel.rgb = mix(1.055 * pow(rgb, vec3(1.0 / 2.4)) - 0.055, 12.92 * rgb,
                                    lessThanEqual(rgb, vec3(0.0031308)));
                }
                color = pixel;
            }
            """u8);
        _resources.Add(program);
        _presentationProgram = program.Handle;
        _gl.UseProgram(_presentationProgram);
        _boundProgram = _presentationProgram;
        _gl.Uniform1(_gl.GetUniformLocation(_presentationProgram, "encodeSrgb"), _screen.Srgb ? 1 : 0);
    }

    internal void ResizeDrawingBuffer(int width, int height)
    {
        if (_gl.IsContextLost()) throw new SalixBackendException(SR.WebGLContextLost);
        if (_boundFramebuffer != 0) _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, 0);
        bool matches = _gl.MatchesSurface(width, height);
        if (_boundFramebuffer != 0) _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _boundFramebuffer);
        if (!matches) throw new SalixBackendException(SR.WebGLDrawingBufferMismatch(width, height));

        if (_screenFramebuffer.IsValid)
        {
            FreeResource(_screenFramebuffer);
            FreeResource(_screenDepth);
            FreeResource(_screenColor);
        }

        TextureFormat color = new(_screen.Format.Attachments[0].Format, width, height,
            Usage: TextureUsageBits.ColorAttachment | TextureUsageBits.Sampling);
        _screenColor = TextureCreate(color, default);
        _screenDepth = TextureCreate(TextureFormat.DepthStencil(width, height), default);
        _screenFramebuffer = FramebufferCreate([_screenColor, _screenDepth], _screen.Format);
        // Only borrow the FBO binding: screen coordinates and readback retain their native orientation.
        _screen.Handle = Get<OpenGLFramebufferResource>(_screenFramebuffer).Handle;
        SetScreenSize(width, height);
    }

    internal void Present(bool debug)
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _boundFramebuffer = 0;
        _gl.Viewport(0, 0, _screen.Width, _screen.Height);
        if (_scissorEnabled) _gl.Disable(EnableCap.ScissorTest);
        _scissorEnabled = false;
        _gl.Disable(EnableCap.CullFace);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.StencilTest);
        _gl.Disable(EnableCap.Blend);
        _boundPipeline = ResourceId.Invalid;
        _gl.UseProgram(_presentationProgram);
        _boundProgram = _presentationProgram;
        BindVertexArray(GetEmptyVertexArray());
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindSampler(0, 0);
        _gl.BindTexture(TextureTarget.Texture2D, Get<OpenGLTextureResource>(_screenColor).Handle);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        if (debug) CheckError("Present");
    }
}
