namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    public long DrawListBeginForScreen(int screenIndex, ClearColor? clearColor, float clearDepth, uint clearStencil)
    {
        long drawListId = BeginDrawList(_screen);

        if (clearColor.HasValue)
        {
            ClearColor color = clearColor.Value;
            _gl.ClearColor(color.Red, color.Green, color.Blue, color.Alpha);
            _gl.Clear(ClearBufferMask.ColorBufferBit);
        }

        _gl.ClearBuffer(GLEnum.DepthStencil, 0, clearDepth, (byte)clearStencil);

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
        long drawListId = BeginDrawList(resource);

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
            _gl.ClearBuffer(GLEnum.DepthStencil, 0, clearDepth, (byte)clearStencil);
        }

        return drawListId;
    }

    public void DrawListBindRenderPipeline(long drawListId, ResourceId renderPipeline)
    {
        DrawListState drawList = GetDrawList(drawListId);
        OpenGLRenderPipelineResource pipeline = Get<OpenGLRenderPipelineResource>(renderPipeline);

        if (pipeline.FramebufferFormat != drawList.Target.Format)
        {
            throw new InvalidOperationException(
                SR.PipelineFramebufferFormatMismatch(pipeline.FramebufferFormat, drawList.Target.Format));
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
        OpenGLFramebufferResource target = GetDrawList(drawListId).Target;
        int openGlY = target.TopRowFirst ? (int)y : (int)(target.Height - (y + height));
        _gl.Viewport((int)x, openGlY, (uint)width, (uint)height);
    }

    public void DrawListSetScissor(long drawListId, int x, int y, int width, int height)
    {
        OpenGLFramebufferResource target = GetDrawList(drawListId).Target;
        int openGlY = target.TopRowFirst ? y : target.Height - (y + height);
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

    private long BeginDrawList(OpenGLFramebufferResource target)
    {
        if (_activeDrawList is not null)
        {
            throw new InvalidOperationException(SR.DrawListAlreadyActive);
        }

        if (_boundFramebuffer != target.Handle)
        {
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, target.Handle);
            _boundFramebuffer = target.Handle;
        }

        _gl.Viewport(0, 0, (uint)target.Width, (uint)target.Height);
        _gl.ActiveTexture(TextureUnit.Texture0);

        // A clear must not be restricted by state left over from an earlier draw list.
        _gl.Disable(EnableCap.ScissorTest);
        _scissorEnabled = false;
        _gl.DepthMask(true);
        _gl.StencilMask(0xFF);

        ApplyFramebufferState(target);

        // Clearing overwrites the depth and stencil write masks, so binding a pipeline again must reapply its state.
        _boundPipeline = ResourceId.Invalid;

        _activeDrawList = new DrawListState
        {
            Id = _nextDrawListId++,
            Target = target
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

    partial void ValidateFiltering(in TextureFormat format, OpenGLSamplerResource? sampler);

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
            OpenGLSamplerResource? sampler = (uint)pair.SamplerSlot < _samplerSlots.Count ? _samplerSlots[pair.SamplerSlot] : null;
            ValidateFiltering(texture.Format, sampler);
            _gl.ActiveTexture((TextureUnit)((int)TextureUnit.Texture0 + unit));
            _gl.BindTexture(texture.Target, texture.Handle);
            _gl.BindSampler((uint)unit, sampler is null ? 0 : ResolveSamplerHandle(sampler, texture.Format.Mipmaps > 1));
        }

        // An unbound uniform block makes the shader read zeros and the draw silently disappears, so fail loudly with a locatable error.
        if (blockBinding < (uint)program.RequiredBufferCount)
        {
            throw new InvalidOperationException(SR.UniformBlockCountMismatch(program.RequiredBufferCount, blockBinding));
        }
    }
}
