using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Silk.NET.OpenGL;
using GLUniformType = Silk.NET.OpenGL.UniformType;

namespace Salix.Graphics.OpenGL33;

internal sealed unsafe partial class OpenGL33RenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    public long DrawListBeginForScreen(int screenIndex, ClearColor? clearColor, float clearDepth, uint clearStencil)
    {
        long drawListId = BeginDrawList(
            0,
            _screenWidth,
            _screenHeight,
            ScreenFormat,
            1,
            hasStencil: true,
            srgb: OpenGLConversions.IsSrgbFormat(ScreenFormat.Attachments[0].Format));

        if (clearColor.HasValue)
        {
            ClearColor color = clearColor.Value;
            _gl.ClearColor(color.Red, color.Green, color.Blue, color.Alpha);
            _gl.Clear(ClearBufferMask.ColorBufferBit);
        }

        _gl.ClearDepth(clearDepth);
        _gl.ClearStencil((byte)clearStencil);
        _gl.Clear(ClearBufferMask.DepthBufferBit | ClearBufferMask.StencilBufferBit);

        return drawListId;
    }

    public long DrawListBegin(
        ResourceId framebuffer,
        InitialAction initialColorAction,
        FinalAction finalColorAction,
        InitialAction initialDepthAction,
        FinalAction finalDepthAction,
        ReadOnlySpan<ClearColor> clearColors,
        float clearDepth,
        uint clearStencil)
    {
        OpenGLFramebufferResource resource = Get<OpenGLFramebufferResource>(framebuffer);
        long drawListId = BeginDrawList(
            resource.Handle,
            resource.Width,
            resource.Height,
            resource.Format,
            resource.SampleCount,
            resource.HasStencil,
            resource.Srgb);

        if (initialColorAction == InitialAction.Clear && !clearColors.IsEmpty)
        {
            float* values = stackalloc float[4];

            for (int index = 0; index < resource.ColorAttachmentIds.Length && index < clearColors.Length; index++)
            {
                ClearColor color = clearColors[index];
                values[0] = color.Red;
                values[1] = color.Green;
                values[2] = color.Blue;
                values[3] = color.Alpha;
                _gl.ClearBuffer(BufferKind.Color, index, values);
            }
        }

        if (initialDepthAction == InitialAction.Clear)
        {
            _gl.ClearDepth(clearDepth);
            _gl.ClearStencil((byte)clearStencil);
            _gl.Clear(ClearBufferMask.DepthBufferBit | ClearBufferMask.StencilBufferBit);
        }

        return drawListId;
    }

    public void DrawListBindRenderPipeline(long drawListId, ResourceId renderPipeline)
    {
        DrawListState drawList = GetDrawList(drawListId);
        OpenGLRenderPipelineResource pipeline = Get<OpenGLRenderPipelineResource>(renderPipeline);

        if (pipeline.FramebufferFormat != drawList.FramebufferFormat)
        {
            throw new InvalidOperationException(
                SR.PipelineFramebufferFormatMismatch(pipeline.FramebufferFormat, drawList.FramebufferFormat));
        }

        drawList.Pipeline = renderPipeline;
        ApplyPipeline(drawList, renderPipeline);
    }

    public void DrawListBindVertexArray(long drawListId, ResourceId vertexArray)
    {
        DrawListState drawList = GetDrawList(drawListId);
        OpenGLVertexArrayResource resource = Get<OpenGLVertexArrayResource>(vertexArray);

        drawList.VertexArray = vertexArray;

        BindVertexArray(resource.Handle);
    }

    private void BindVertexArray(uint handle)
    {
        if (_boundVertexArray != handle)
        {
            _gl.BindVertexArray(handle);
            _boundVertexArray = handle;
        }
    }

    private uint GetEmptyVertexArray()
    {
        // Core profile requires a VAO even when the shader fetches no vertex attributes.
        return _emptyVertexArray != 0 ? _emptyVertexArray : _emptyVertexArray = _gl.GenVertexArray();
    }

    public void DrawListBindIndexArray(long drawListId, ResourceId indexArray)
    {
        DrawListState drawList = GetDrawList(drawListId);
        Get<OpenGLIndexArrayResource>(indexArray);
        drawList.IndexArray = indexArray;
    }

    public void DrawListBindUniformSet(long drawListId, ResourceId uniformSet, uint setIndex)
    {
        DrawListState drawList = GetDrawList(drawListId);
        OpenGLUniformSetResource resource = Get<OpenGLUniformSetResource>(uniformSet);

        if (resource.SetIndex != setIndex)
        {
            throw new InvalidOperationException(SR.UniformSetIndexMismatch(resource.SetIndex, setIndex));
        }

        drawList.UniformSets[setIndex] = uniformSet;
    }

    public void DrawListSetViewport(long drawListId, float x, float y, float width, float height)
    {
        DrawListState drawList = GetDrawList(drawListId);

        int openGlY = _boundFramebuffer == 0 ? (int)(drawList.Height - (y + height)) : (int)y;
        _gl.Viewport((int)x, openGlY, (uint)width, (uint)height);
    }

    public void DrawListSetScissor(long drawListId, int x, int y, int width, int height)
    {
        DrawListState drawList = GetDrawList(drawListId);

        int openGlY = _boundFramebuffer == 0 ? drawList.Height - (y + height) : y;
        _gl.Scissor(x, openGlY, (uint)width, (uint)height);

        if (!_scissorEnabled)
        {
            _gl.Enable(EnableCap.ScissorTest);
            _scissorEnabled = true;
        }
    }

    public void DrawListSetStencilReference(long drawListId, byte reference)
    {
        DrawListState drawList = GetDrawList(drawListId);
        drawList.StencilReference = reference;

        if (drawList.Pipeline != ResourceId.Invalid)
        {
            OpenGLRenderPipelineResource pipeline = Get<OpenGLRenderPipelineResource>(drawList.Pipeline);

            if (pipeline.StencilTest)
            {
                ApplyStencilState(pipeline, reference);
            }
        }
    }

    public void DrawListDraw(long drawListId, uint instances, uint proceduralVertexCount)
    {
        DrawListState drawList = GetDrawList(drawListId);
        uint vertexCount = proceduralVertexCount > 0
            ? proceduralVertexCount
            : Get<OpenGLVertexArrayResource>(drawList.VertexArray).VertexCount;

        GLEnum primitive = PrepareDraw(drawList);
        if (instances > 1)
        {
            _gl.DrawArraysInstanced(primitive, 0, vertexCount, instances);
        }
        else
        {
            _gl.DrawArrays(primitive, 0, vertexCount);
        }
    }

    public void DrawListDrawIndexed(long drawListId, uint indexCount, uint firstIndex, uint instances)
    {
        DrawListState drawList = GetDrawList(drawListId);
        if (!drawList.IndexArray.IsValid)
        {
            throw new InvalidOperationException(SR.IndexArrayRequired);
        }

        OpenGLIndexArrayResource indexArray = Get<OpenGLIndexArrayResource>(drawList.IndexArray);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstIndex, indexArray.Count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(indexCount, indexArray.Count - firstIndex);

        GLEnum primitive = PrepareDraw(drawList);
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, indexArray.Handle);
        int indexSize = indexArray.Type == DrawElementsType.UnsignedShort ? sizeof(ushort) : sizeof(uint);
        void* offset = (void*)(indexArray.OffsetInBytes + (long)firstIndex * indexSize);
        if (instances > 1)
        {
            _gl.DrawElementsInstanced(primitive, indexCount, (GLEnum)indexArray.Type, offset, instances);
        }
        else
        {
            _gl.DrawElements(primitive, indexCount, (GLEnum)indexArray.Type, offset);
        }
    }

    private GLEnum PrepareDraw(DrawListState drawList)
    {
        OpenGLRenderPipelineResource pipeline = Get<OpenGLRenderPipelineResource>(drawList.Pipeline);
        OpenGLShaderProgramResource program = Get<OpenGLShaderProgramResource>(pipeline.Program);
        BindVertexArray(drawList.VertexArray.IsValid
            ? Get<OpenGLVertexArrayResource>(drawList.VertexArray).Handle
            : GetEmptyVertexArray());
        BindUniformSets(drawList, program);
        return (GLEnum)pipeline.Primitive;
    }

    public void DrawListEnd() => _activeDrawList = null;

    public byte[] CaptureBackbuffer(int width, int height)
    {
        byte[] pixels = new byte[width * height * 4];

        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, 0);
        fixed (byte* pointer = pixels)
        {
            _gl.ReadPixels(0, 0, (uint)width, (uint)height, (GLEnum)PixelFormat.Rgba, (GLEnum)PixelType.UnsignedByte, pointer);
        }
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _boundFramebuffer);

        FlipRows(pixels, width, height);
        return pixels;
    }

    public byte[] FramebufferReadColor(ResourceId framebuffer, int colorAttachmentIndex)
    {
        if (_activeDrawList is not null)
        {
            throw new InvalidOperationException(SR.FramebufferAccessWhileDrawListActive);
        }

        OpenGLFramebufferResource resource = Get<OpenGLFramebufferResource>(framebuffer);
        OpenGLTextureResource attachment = GetColorAttachment(resource, colorAttachmentIndex);

        if (attachment.IsMultisample)
        {
            throw new SalixBackendException(SR.FramebufferColorAttachmentNotSingleSampled);
        }

        if (!OpenGLConversions.IsColorReadbackFormat(attachment.Format.Format))
        {
            throw new SalixBackendException(SR.FramebufferColorAttachmentFormatUnsupported(attachment.Format.Format));
        }

        int width = resource.Width;
        int height = resource.Height;
        byte[] pixels = new byte[width * height * 4];

        uint previousFramebuffer = _boundFramebuffer;
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, resource.Handle);
        _boundFramebuffer = resource.Handle;

        var previousReadBuffer = (ReadBufferMode)_gl.GetInteger(GLEnum.ReadBuffer);
        _gl.ReadBuffer(ToReadBufferMode(colorAttachmentIndex));
        _gl.PixelStore(PixelStoreParameter.PackAlignment, 1);

        fixed (byte* pointer = pixels)
        {
            _gl.ReadPixels(0, 0, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, pointer);
        }

        _gl.ReadBuffer(previousReadBuffer);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, previousFramebuffer);
        _boundFramebuffer = previousFramebuffer;

        return pixels;
    }

    public void FramebufferResolveColor(
        ResourceId source,
        int sourceColorAttachmentIndex,
        ResourceId destination,
        int destinationColorAttachmentIndex)
    {
        if (_activeDrawList is not null)
        {
            throw new InvalidOperationException(SR.FramebufferAccessWhileDrawListActive);
        }

        OpenGLFramebufferResource sourceFramebuffer = Get<OpenGLFramebufferResource>(source);
        OpenGLFramebufferResource destinationFramebuffer = Get<OpenGLFramebufferResource>(destination);
        OpenGLTextureResource sourceAttachment = GetColorAttachment(sourceFramebuffer, sourceColorAttachmentIndex);
        OpenGLTextureResource destinationAttachment = GetColorAttachment(destinationFramebuffer, destinationColorAttachmentIndex);

        if (sourceFramebuffer.Handle == destinationFramebuffer.Handle)
        {
            throw new SalixBackendException(SR.FramebufferResolveSameFramebuffer);
        }

        if (!sourceAttachment.IsMultisample)
        {
            throw new SalixBackendException(SR.FramebufferResolveSourceNotMultisampled);
        }

        if (destinationAttachment.IsMultisample)
        {
            throw new SalixBackendException(SR.FramebufferResolveDestinationMultisampled);
        }

        if (sourceFramebuffer.Width != destinationFramebuffer.Width || sourceFramebuffer.Height != destinationFramebuffer.Height)
        {
            throw new SalixBackendException(SR.FramebufferResolveSizeMismatch(
                sourceFramebuffer.Width, sourceFramebuffer.Height, destinationFramebuffer.Width, destinationFramebuffer.Height));
        }

        if (sourceAttachment.Format.Format != destinationAttachment.Format.Format)
        {
            throw new SalixBackendException(SR.FramebufferResolveFormatMismatch(
                sourceAttachment.Format.Format, destinationAttachment.Format.Format));
        }

        if (!OpenGLConversions.IsColorReadbackFormat(sourceAttachment.Format.Format))
        {
            throw new SalixBackendException(SR.FramebufferColorAttachmentFormatUnsupported(sourceAttachment.Format.Format));
        }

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
            ResourceId vertex = CompileShader(ShaderStage.Vertex, PostProcessVertexShaderSource("""
                #version 330 core
                void main()
                {
                    vec2 corner = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
                    gl_Position = vec4(corner * 2.0 - 1.0, 0.0, 1.0);
                }
                """));
            try
            {
                ResourceId fragment = CompileShader(ShaderStage.Fragment, """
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
                    """);
                try
                {
                    _srgbResolveProgram = ShaderProgramCreate(vertex, fragment);
                }
                finally
                {
                    FreeResource(fragment);
                }
            }
            finally
            {
                FreeResource(vertex);
            }

            OpenGLShaderProgramResource program = Get<OpenGLShaderProgramResource>(_srgbResolveProgram);
            _srgbResolveSampleCountLocation = _gl.GetUniformLocation(program.Handle, "sampleCount");
        }

        return Get<OpenGLShaderProgramResource>(_srgbResolveProgram);
    }

    private void ResolveSrgbSamples(OpenGLShaderProgramResource program, OpenGLTextureResource source)
    {
        // OpenGL 3.3 does not guarantee a linear-space framebuffer blit. Fetch decoded samples explicitly
        // and let GL_FRAMEBUFFER_SRGB encode the average when the shader writes to the sRGB attachment.
        _gl.UseProgram(program.Handle);
        _gl.Uniform1(program.TargetYSignLocation, 1.0f);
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

    private long BeginDrawList(
        uint framebuffer,
        int width,
        int height,
        FramebufferFormat framebufferFormat,
        int sampleCount,
        bool hasStencil,
        bool srgb)
    {
        if (_activeDrawList is not null)
        {
            throw new InvalidOperationException(SR.DrawListAlreadyActive);
        }

        if (_boundFramebuffer != framebuffer)
        {
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, framebuffer);
            _boundFramebuffer = framebuffer;
        }

        _gl.Viewport(0, 0, (uint)width, (uint)height);
        _gl.ActiveTexture(TextureUnit.Texture0);

        // A clear must not be restricted by state left over from an earlier draw list.
        _gl.Disable(EnableCap.ScissorTest);
        _scissorEnabled = false;
        _gl.DepthMask(true);
        _gl.StencilMask(0xFF);

        ApplyFramebufferSrgb(srgb);
        ApplyMultisample(sampleCount > 1);

        // Clearing overwrites the depth and stencil write masks, so binding a pipeline again must reapply its state.
        _boundPipeline = ResourceId.Invalid;

        _activeDrawList = new DrawListState
        {
            Id = _nextDrawListId++,
            Width = width,
            Height = height,
            FramebufferFormat = framebufferFormat,
            SampleCount = sampleCount,
            HasStencil = hasStencil
        };

        return _activeDrawList.Id;
    }

    private DrawListState GetDrawList(long drawListId)
    {
        DrawListState? drawList = _activeDrawList;

        if (drawList is null || drawList.Id != drawListId)
        {
            throw new InvalidOperationException(SR.DrawListNotRecording(drawListId));
        }

        return drawList;
    }

    private void ApplyPipeline(DrawListState drawList, ResourceId pipelineId)
    {
        if (_boundPipeline == pipelineId)
        {
            return;
        }

        OpenGLRenderPipelineResource pipeline = Get<OpenGLRenderPipelineResource>(pipelineId);
        OpenGLShaderProgramResource program = Get<OpenGLShaderProgramResource>(pipeline.Program);

        if (_boundProgram != program.Handle)
        {
            _gl.UseProgram(program.Handle);
            _boundProgram = program.Handle;
            for (int unit = 0; unit < program.Samplers.Length; unit++)
            {
                _gl.Uniform1(program.Samplers[unit].Location, unit);
            }
        }

        if (pipeline.CullMode == PolygonCullMode.Disabled)
        {
            _gl.Disable(EnableCap.CullFace);
        }
        else
        {
            _gl.Enable(EnableCap.CullFace);
            _gl.CullFace(pipeline.CullMode == PolygonCullMode.Front ? TriangleFace.Front : TriangleFace.Back);
        }

        bool offscreen = _boundFramebuffer != 0;
        _gl.Uniform1(program.TargetYSignLocation, offscreen ? -1.0f : 1.0f);
        bool clockwise = (pipeline.FrontFace == PolygonFrontFace.Clockwise) ^ offscreen;
        _gl.FrontFace(clockwise ? FrontFaceDirection.CW : FrontFaceDirection.Ccw);
        _gl.PolygonMode(
            (GLEnum)TriangleFace.FrontAndBack,
            pipeline.Wireframe ? PolygonMode.Line : PolygonMode.Fill);

        if (pipeline.DepthClampEnabled)
        {
            _gl.Enable(EnableCap.DepthClamp);
        }
        else
        {
            _gl.Disable(EnableCap.DepthClamp);
        }

        if (pipeline.DepthTest)
        {
            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthFunc(OpenGLConversions.ToCompareOperator(pipeline.DepthCompareOperator));
        }
        else
        {
            _gl.Disable(EnableCap.DepthTest);
        }

        _gl.DepthMask(pipeline.DepthWrite);

        if (pipeline.StencilTest)
        {
            _gl.Enable(EnableCap.StencilTest);
            ApplyStencilState(pipeline, drawList.StencilReference);
        }
        else
        {
            _gl.Disable(EnableCap.StencilTest);
        }

        bool shared = pipeline.Blends.Length == 1;
        for (uint attachment = 0; attachment < pipeline.Blends.Length; attachment++)
        {
            PipelineColorBlendAttachment blend = pipeline.Blends[attachment];
            if (!blend.EnableBlend)
            {
                if (shared) _gl.Disable(EnableCap.Blend);
                else _gl.Disable(EnableCap.Blend, attachment);
                continue;
            }

            BlendingFactor sourceColor = OpenGLConversions.ToBlendFactor(blend.SourceColorBlendFactor);
            BlendingFactor destinationColor = OpenGLConversions.ToBlendFactor(blend.DestinationColorBlendFactor);
            BlendingFactor sourceAlpha = OpenGLConversions.ToBlendFactor(blend.SourceAlphaBlendFactor);
            BlendingFactor destinationAlpha = OpenGLConversions.ToBlendFactor(blend.DestinationAlphaBlendFactor);
            BlendEquationModeEXT colorOperation = OpenGLConversions.ToBlendOperation(blend.ColorBlendOperation);
            BlendEquationModeEXT alphaOperation = OpenGLConversions.ToBlendOperation(blend.AlphaBlendOperation);
            if (shared)
            {
                _gl.Enable(EnableCap.Blend);
                _gl.BlendFuncSeparate(sourceColor, destinationColor, sourceAlpha, destinationAlpha);
                _gl.BlendEquationSeparate(colorOperation, alphaOperation);
            }
            else
            {
                _gl.Enable(EnableCap.Blend, attachment);
                _gl.BlendFuncSeparate(attachment, sourceColor, destinationColor, sourceAlpha, destinationAlpha);
                _gl.BlendEquationSeparate(attachment, colorOperation, alphaOperation);
            }
        }

        _boundPipeline = pipelineId;
    }

    /// <summary>Applies both face states, the shared masks, and the draw list's current stencil reference.</summary>
    private void ApplyStencilState(OpenGLRenderPipelineResource pipeline, byte reference)
    {
        int stencilReference = reference;

        _gl.StencilFuncSeparate(
            TriangleFace.Front,
            OpenGLConversions.ToStencilFunction(pipeline.FrontStencil.CompareOperator),
            stencilReference,
            pipeline.StencilReadMask);
        _gl.StencilFuncSeparate(
            TriangleFace.Back,
            OpenGLConversions.ToStencilFunction(pipeline.BackStencil.CompareOperator),
            stencilReference,
            pipeline.StencilReadMask);

        _gl.StencilOpSeparate(
            TriangleFace.Front,
            OpenGLConversions.ToStencilOperation(pipeline.FrontStencil.FailOperation),
            OpenGLConversions.ToStencilOperation(pipeline.FrontStencil.DepthFailOperation),
            OpenGLConversions.ToStencilOperation(pipeline.FrontStencil.PassOperation));
        _gl.StencilOpSeparate(
            TriangleFace.Back,
            OpenGLConversions.ToStencilOperation(pipeline.BackStencil.FailOperation),
            OpenGLConversions.ToStencilOperation(pipeline.BackStencil.DepthFailOperation),
            OpenGLConversions.ToStencilOperation(pipeline.BackStencil.PassOperation));

        _gl.StencilMaskSeparate(TriangleFace.Front, pipeline.StencilWriteMask);
        _gl.StencilMaskSeparate(TriangleFace.Back, pipeline.StencilWriteMask);
    }

    /// <summary>
    /// Maps uniform sets, in ascending setIndex order, to texture units and uniform block binding points:
    /// samplers take increasing texture units in order of appearance, and uniform buffers take increasing binding points in order of appearance.
    /// </summary>
    private void BindUniformSets(DrawListState drawList, OpenGLShaderProgramResource program)
    {
        _textureSlots.Clear();
        _samplerSlots.Clear();
        var blockBinding = 0u;

        for (int i = 0; i < drawList.UniformSets.Count; i++)
        {
            ResourceId uniformSetId = drawList.UniformSets.GetValueAtIndex(i);
            OpenGLUniformSetResource uniformSet = Get<OpenGLUniformSetResource>(uniformSetId);

            foreach (BackendUniform uniform in uniformSet.Uniforms)
            {
                switch (uniform.Type)
                {
                case UniformType.SamplerWithTexture:
                    _samplerSlots.Add(Get<OpenGLSamplerResource>(uniform.SecondaryResourceId));
                    goto case UniformType.Texture;

                case UniformType.Texture:
                {
                    OpenGLTextureResource texture = Get<OpenGLTextureResource>(uniform.ResourceId);
                    if (texture.IsMultisample)
                    {
                        throw new SalixBackendException(SR.MultisampleTextureCannotSample);
                    }
                    _textureSlots.Add(texture);
                    break;
                }

                case UniformType.Sampler:
                    _samplerSlots.Add(Get<OpenGLSamplerResource>(uniform.ResourceId));
                    break;

                case UniformType.UniformBuffer:
                {
                    OpenGLBufferResource buffer = Get<OpenGLBufferResource>(uniform.ResourceId);

                    _gl.BindBufferBase((GLEnum)BufferTargetARB.UniformBuffer, blockBinding, buffer.Handle);
                    blockBinding++;
                    break;
                }
                }
            }
        }

        // A single texture can be sampled with different samplers, each requiring a distinct GL texture unit.
        for (int unit = 0; unit < program.Samplers.Length; unit++)
        {
            var pair = program.Samplers[unit];
            if ((uint)pair.TextureSlot >= _textureSlots.Count)
            {
                throw new InvalidOperationException(SR.TextureSlotNotBound(pair.TextureSlot));
            }
            OpenGLTextureResource texture = _textureSlots[pair.TextureSlot];
            uint sampler = (uint)pair.SamplerSlot < _samplerSlots.Count
                ? ResolveSamplerHandle(_samplerSlots[pair.SamplerSlot], texture.Format.Mipmaps > 1)
                : 0;
            _gl.ActiveTexture((TextureUnit)((int)TextureUnit.Texture0 + unit));
            _gl.BindTexture(texture.Target, texture.Handle);
            _gl.BindSampler((uint)unit, sampler);
        }

        // An unbound uniform block makes the shader read zeros and the draw silently disappears, so fail loudly with a locatable error.
        if (blockBinding < (uint)program.UniformBlockCount)
        {
            throw new InvalidOperationException(SR.UniformBlockCountMismatch(program.UniformBlockCount, blockBinding));
        }
    }

}
