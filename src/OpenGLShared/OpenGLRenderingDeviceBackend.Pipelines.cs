namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    public ResourceId RenderPipelineCreate(
        ResourceId shaderProgram,
        FramebufferFormat framebufferFormat,
        VertexFormat vertexFormat,
        RenderPrimitive primitive,
        in PipelineRasterizationState rasterizationState,
        in PipelineMultisampleState multisampleState,
        in PipelineDepthStencilState depthStencilState,
        PipelineColorBlendState colorBlendState)
    {
        Get<OpenGLShaderProgramResource>(shaderProgram);
        if (rasterizationState.Wireframe && !Capabilities.SupportsWireframe)
            throw new SalixBackendException(SR.WireframeUnsupported);
        if (rasterizationState.DepthClampEnabled && !Capabilities.SupportsDepthClamp)
            throw new SalixBackendException(SR.DepthClampUnsupported);

        PipelineColorBlendAttachment[] blends = colorBlendState.Attachments.Length > 0
            ? [.. colorBlendState.Attachments]
            : [new PipelineColorBlendAttachment()];

        ReadOnlySpan<AttachmentFormat> targetFormats = framebufferFormat.Attachments;
        TextureSamples samples = OpenGLConversions.NormalizeSamples(multisampleState.SampleCount);
        int pipelineSampleCount = OpenGLConversions.GetSampleCount(samples);
        int targetSampleCount = GetFormatSampleCount(targetFormats);

        if (pipelineSampleCount != targetSampleCount)
        {
            throw new SalixBackendException(SR.PipelineSampleCountMismatch(pipelineSampleCount, targetSampleCount));
        }

        if (depthStencilState.EnableStencilTest && !HasStencilAttachment(targetFormats))
        {
            throw new SalixBackendException(SR.PipelineStencilRequiresStencilAttachment);
        }

        ValidateBlending(targetFormats, blends);
        return _resources.Add(new OpenGLRenderPipelineResource
        {
            Program = shaderProgram,
            Primitive = OpenGLConversions.ToPrimitive(primitive),
            Wireframe = rasterizationState.Wireframe,
            CullMode = rasterizationState.CullMode,
            FrontFace = rasterizationState.FrontFace,
            DepthClampEnabled = rasterizationState.DepthClampEnabled,
            DepthTest = depthStencilState.EnableDepthTest,
            DepthWrite = depthStencilState.EnableDepthWrite,
            DepthCompareOperator = depthStencilState.DepthCompareOperator,
            Blends = blends,
            FramebufferFormat = framebufferFormat,
            Samples = samples,
            StencilTest = depthStencilState.EnableStencilTest,
            FrontStencil = depthStencilState.FrontStencil,
            BackStencil = depthStencilState.BackStencil,
            StencilReadMask = depthStencilState.StencilReadMask,
            StencilWriteMask = depthStencilState.StencilWriteMask
        });
    }

    partial void ValidateBlending(ReadOnlySpan<AttachmentFormat> attachments, ReadOnlySpan<PipelineColorBlendAttachment> blends);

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

        bool flipY = drawList.Target.TopRowFirst;
        _gl.Uniform1(program.TargetYSignLocation, flipY ? -1.0f : 1.0f);
        bool clockwise = (pipeline.FrontFace == PolygonFrontFace.Clockwise) ^ flipY;
        _gl.FrontFace(clockwise ? FrontFaceDirection.CW : FrontFaceDirection.Ccw);
        ApplyRasterizationState(pipeline);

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

    private static int GetFormatSampleCount(ReadOnlySpan<AttachmentFormat> formats)
    {
        int sampleCount = OpenGLConversions.GetSampleCount(formats[0].Samples);

        for (int index = 1; index < formats.Length; index++)
        {
            if (OpenGLConversions.GetSampleCount(formats[index].Samples) != sampleCount)
            {
                throw new SalixBackendException(SR.FramebufferFormatSampleCountMismatch);
            }
        }

        return sampleCount;
    }

    private static bool HasStencilAttachment(ReadOnlySpan<AttachmentFormat> formats)
    {
        foreach (AttachmentFormat attachment in formats)
        {
            if (attachment.Format == DataFormat.Depth24Stencil8)
            {
                return true;
            }
        }

        return false;
    }
}
