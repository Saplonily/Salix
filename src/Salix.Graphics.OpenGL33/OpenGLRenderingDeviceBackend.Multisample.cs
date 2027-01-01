namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    private ResourceId _srgbResolveProgram = ResourceId.Invalid;
    private int _srgbResolveSampleCountLocation;

    private ResourceId AllocateMultisampleTexture(in TextureFormat format, int sampleCount)
    {
        OpenGLFormatDescription description = OpenGLConversions.GetFormat(format.Format);
        var handle = 0u;

        _gl.GenTextures(1, &handle);
        _gl.BindTexture(TextureTarget.Texture2DMultisample, handle);
        _gl.TexImage2DMultisample(
            TextureTarget.Texture2DMultisample,
            (uint)sampleCount,
            description.InternalFormat,
            (uint)format.Width,
            (uint)format.Height,
            true);

        _gl.GetTexLevelParameter(
            TextureTarget.Texture2DMultisample,
            0,
            GLEnum.TextureSamples,
            out int actualSamples);

        if (actualSamples != sampleCount)
        {
            var failedHandle = handle;
            _gl.BindTexture(TextureTarget.Texture2DMultisample, 0);
            _gl.DeleteTextures(1, &failedHandle);

            throw new SalixBackendException(SR.MultisampleSampleCountUnavailable(sampleCount, actualSamples));
        }

        return _resources.Add(new OpenGLTextureResource
        {
            Handle = handle,
            Format = format,
            Target = TextureTarget.Texture2DMultisample
        });
    }

    private void ResolveColor(
        OpenGLFramebufferResource sourceFramebuffer,
        int sourceColorAttachmentIndex,
        OpenGLTextureResource sourceAttachment,
        OpenGLFramebufferResource destinationFramebuffer,
        int destinationColorAttachmentIndex)
    {
        uint previousFramebuffer = _boundFramebuffer;

        bool srgb = OpenGLConversions.IsSrgbFormat(sourceAttachment.Format.Format);
        OpenGLShaderProgramResource? resolveProgram = srgb ? GetSrgbResolveProgram() : null;
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, destinationFramebuffer.Handle);
        DrawBufferMode[] previousDrawBuffers = new DrawBufferMode[destinationFramebuffer.DrawBuffers.Length];

        for (int index = 0; index < previousDrawBuffers.Length; index++)
        {
            previousDrawBuffers[index] = (DrawBufferMode)_gl.GetInteger((GLEnum)((int)GLEnum.DrawBuffer0 + index));
        }

        bool scissorWasEnabled = _scissorEnabled;
        if (scissorWasEnabled)
        {
            _gl.Disable(EnableCap.ScissorTest);
            _scissorEnabled = false;
        }

        bool srgbWasEnabled = _framebufferSrgbEnabled;
        ApplyFramebufferSrgb(srgb);
        _gl.DrawBuffer(ToDrawBufferMode(destinationColorAttachmentIndex));

        if (resolveProgram is not null)
        {
            ResolveSrgbSamples(resolveProgram, sourceAttachment);
        }
        else
        {
            _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, sourceFramebuffer.Handle);
            var previousReadBuffer = (ReadBufferMode)_gl.GetInteger(GLEnum.ReadBuffer);
            _gl.ReadBuffer(ToReadBufferMode(sourceColorAttachmentIndex));
            _gl.BlitFramebuffer(
                0, 0, sourceFramebuffer.Width, sourceFramebuffer.Height,
                0, 0, destinationFramebuffer.Width, destinationFramebuffer.Height,
                ClearBufferMask.ColorBufferBit,
                BlitFramebufferFilter.Nearest);
            _gl.ReadBuffer(previousReadBuffer);
        }

        _gl.DrawBuffers(previousDrawBuffers);

        if (scissorWasEnabled)
        {
            _gl.Enable(EnableCap.ScissorTest);
            _scissorEnabled = true;
        }

        ApplyFramebufferSrgb(srgbWasEnabled);

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, previousFramebuffer);
        _boundFramebuffer = previousFramebuffer;
    }

    private OpenGLShaderProgramResource GetSrgbResolveProgram()
    {
        if (!_srgbResolveProgram.IsValid)
        {
            OpenGLShaderProgramResource program = LinkProgram("""
                #version 330 core
                void main()
                {
                    vec2 corner = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
                    gl_Position = vec4(corner * 2.0 - 1.0, 0.0, 1.0);
                }
                """u8, """
                #version 330 core
                uniform sampler2DMS sourceSamples;
                uniform int sampleCount;
                layout(location = 0) out vec4 color;
                void main()
                {
                    ivec2 pixel = ivec2(gl_FragCoord.xy);
                    vec4 sum = vec4(0.0);
                    for (int i = 0; i < sampleCount; ++i)
                        sum += texelFetch(sourceSamples, pixel, i);
                    color = sum / float(sampleCount);
                }
                """u8);
            _srgbResolveProgram = _resources.Add(program);
            _srgbResolveSampleCountLocation = _gl.GetUniformLocation(program.Handle, "sampleCount");
        }

        return Get<OpenGLShaderProgramResource>(_srgbResolveProgram);
    }

    private void ResolveSrgbSamples(OpenGLShaderProgramResource program, OpenGLTextureResource source)
    {
        // OpenGL 3.3 does not guarantee a linear-space framebuffer blit. Fetch decoded samples explicitly
        // and let GL_FRAMEBUFFER_SRGB encode the average when the shader writes to the sRGB attachment.
        _gl.UseProgram(program.Handle);
        _gl.Uniform1(_srgbResolveSampleCountLocation, source.SampleCount);
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(source.Target, source.Handle);
        _gl.BindSampler(0, 0);
        BindVertexArray(GetEmptyVertexArray());
        _gl.Viewport(0, 0, (uint)source.Format.Width, (uint)source.Format.Height);
        _gl.Disable(EnableCap.CullFace);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.StencilTest);
        _gl.Disable(EnableCap.Blend);
        _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);

        // Subsequent draw lists set the viewport and reapply pipeline and uniform state.
        _boundProgram = program.Handle;
        _boundPipeline = ResourceId.Invalid;
    }
}
