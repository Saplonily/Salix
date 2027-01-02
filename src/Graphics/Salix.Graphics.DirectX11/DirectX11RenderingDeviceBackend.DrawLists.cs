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
    public long DrawListBeginForScreen(int screenIndex, ClearColor? clearColor, float clearDepth, uint clearStencil)
    {
        ID3D11RenderTargetView* renderTargetView = _swapChain.RenderTargetView;
        long drawListId = BeginDrawList(
            &renderTargetView,
            1,
            _swapChain.DepthStencilView,
            _screenWidth,
            _screenHeight,
            ScreenFormat);

        if (clearColor.HasValue)
        {
            ClearRenderTargetView(renderTargetView, clearColor.Value);
        }

        _context->ClearDepthStencilView(
            _swapChain.DepthStencilView,
            (uint)(ClearFlag.Depth | ClearFlag.Stencil),
            clearDepth,
            (byte)clearStencil);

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
        DirectX11FramebufferResource resource = Get<DirectX11FramebufferResource>(framebuffer);
        ID3D11RenderTargetView*[] renderTargetViews = InterfaceHandles<ID3D11RenderTargetView>(resource.RenderTargetViews);
        long drawListId;

        fixed (ID3D11RenderTargetView** views = renderTargetViews)
        {
            drawListId = BeginDrawList(
                views,
                (uint)renderTargetViews.Length,
                resource.DepthStencilView.Handle,
                resource.Width,
                resource.Height,
                resource.Format);
        }

        if (initialColorAction == InitialAction.Clear)
        {
            for (int index = 0; index < renderTargetViews.Length && index < clearColors.Length; index++)
            {
                ClearRenderTargetView(renderTargetViews[index], clearColors[index]);
            }
        }

        if (initialDepthAction == InitialAction.Clear && resource.DepthStencilView.Handle is not null)
        {
            uint clearFlags = (uint)ClearFlag.Depth;

            if (resource.HasStencil)
            {
                clearFlags |= (uint)ClearFlag.Stencil;
            }

            _context->ClearDepthStencilView(
                resource.DepthStencilView.Handle,
                clearFlags,
                clearDepth,
                (byte)clearStencil);
        }

        return drawListId;
    }

    public void DrawListBindRenderPipeline(long drawListId, ResourceId renderPipeline)
    {
        DrawListState drawList = GetDrawList(drawListId);
        DirectX11RenderPipelineResource pipeline = Get<DirectX11RenderPipelineResource>(renderPipeline);

        if (pipeline.FramebufferFormat != drawList.FramebufferFormat)
        {
            throw new InvalidOperationException(
                SR.PipelineFramebufferFormatMismatch(pipeline.FramebufferFormat, drawList.FramebufferFormat));
        }

        drawList.Pipeline = renderPipeline;
        ApplyPipeline(drawList, pipeline);
    }

    public void DrawListBindVertexArray(long drawListId, ResourceId vertexArray)
    {
        DrawListState drawList = GetDrawList(drawListId);
        Get<DirectX11VertexArrayResource>(vertexArray);
        drawList.VertexArray = vertexArray;
    }

    public void DrawListBindIndexArray(long drawListId, ResourceId indexArray)
    {
        DrawListState drawList = GetDrawList(drawListId);
        Get<DirectX11IndexArrayResource>(indexArray);
        drawList.IndexArray = indexArray;
    }

    public void DrawListBindUniformSet(long drawListId, ResourceId uniformSet, uint setIndex)
    {
        DrawListState drawList = GetDrawList(drawListId);
        DirectX11UniformSetResource resource = Get<DirectX11UniformSetResource>(uniformSet);

        if (resource.SetIndex != setIndex)
        {
            throw new InvalidOperationException(SR.UniformSetIndexMismatch(resource.SetIndex, setIndex));
        }

        drawList.UniformSets[setIndex] = uniformSet;
    }

    public void DrawListSetViewport(long drawListId, float x, float y, float width, float height)
    {
        GetDrawList(drawListId);

        Viewport viewport = new()
        {
            TopLeftX = x,
            TopLeftY = y,
            Width = width,
            Height = height,
            MinDepth = 0.0f,
            MaxDepth = 1.0f
        };

        _context->RSSetViewports(1, &viewport);
    }

    public void DrawListSetScissor(long drawListId, int x, int y, int width, int height)
    {
        GetDrawList(drawListId);

        Box2D<int> scissorRect = new(x, y, x + width, y + height);
        _context->RSSetScissorRects(1, &scissorRect);
    }

    public void DrawListSetStencilReference(long drawListId, byte reference)
    {
        DrawListState drawList = GetDrawList(drawListId);
        drawList.StencilReference = reference;

        if (_boundPipeline == drawList.Pipeline && drawList.Pipeline.IsValid)
        {
            DirectX11RenderPipelineResource pipeline = Get<DirectX11RenderPipelineResource>(drawList.Pipeline);
            _context->OMSetDepthStencilState(pipeline.DepthStencilState.Handle, reference);
            _boundStencilReference = reference;
        }
    }

    public void DrawListDraw(long drawListId, uint instances, uint proceduralVertexCount)
    {
        DrawListState drawList = GetDrawList(drawListId);
        uint vertexCount = proceduralVertexCount > 0
            ? proceduralVertexCount
            : Get<DirectX11VertexArrayResource>(drawList.VertexArray).VertexCount;

        PrepareDraw(drawList);
        if (instances > 1)
        {
            _context->DrawInstanced(vertexCount, instances, 0, 0);
        }
        else
        {
            _context->Draw(vertexCount, 0);
        }
    }

    public void DrawListDrawIndexed(long drawListId, uint indexCount, uint firstIndex, uint instances)
    {
        DrawListState drawList = GetDrawList(drawListId);
        if (!drawList.IndexArray.IsValid)
        {
            throw new InvalidOperationException(SR.IndexArrayRequired);
        }

        DirectX11IndexArrayResource indexArray = Get<DirectX11IndexArrayResource>(drawList.IndexArray);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstIndex, indexArray.Count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(indexCount, indexArray.Count - firstIndex);

        PrepareDraw(drawList);
        _context->IASetIndexBuffer(indexArray.Buffer, indexArray.Format, indexArray.OffsetInBytes);
        if (instances > 1)
        {
            _context->DrawIndexedInstanced(indexCount, instances, firstIndex, 0, 0);
        }
        else
        {
            _context->DrawIndexed(indexCount, firstIndex, 0);
        }
    }

    private void PrepareDraw(DrawListState drawList)
    {
        DirectX11RenderPipelineResource pipeline = Get<DirectX11RenderPipelineResource>(drawList.Pipeline);
        if (_boundPipeline != drawList.Pipeline || _boundStencilReference != drawList.StencilReference)
        {
            ApplyPipeline(drawList, pipeline);
        }

        BindVertexArray(drawList);
        BindUniformSets(drawList);
    }

    public void DrawListEnd() => _activeDrawList = null;

    public byte[] CaptureBackbuffer(int width, int height) => _swapChain.Capture(width, height);

    private long BeginDrawList(
        ID3D11RenderTargetView** renderTargetViews,
        uint renderTargetCount,
        ID3D11DepthStencilView* depthStencilView,
        int width,
        int height,
        FramebufferFormat framebufferFormat)
    {
        if (_activeDrawList is not null)
        {
            throw new InvalidOperationException(SR.DrawListAlreadyActive);
        }

        _context->OMSetRenderTargets(renderTargetCount, renderTargetViews, depthStencilView);

        Viewport viewport = new()
        {
            TopLeftX = 0.0f,
            TopLeftY = 0.0f,
            Width = width,
            Height = height,
            MinDepth = 0.0f,
            MaxDepth = 1.0f
        };

        _context->RSSetViewports(1, &viewport);

        Box2D<int> scissorRect = new(0, 0, width, height);
        _context->RSSetScissorRects(1, &scissorRect);

        // Clearing overwrites bound state expectations, so binding a pipeline again must reapply its state.
        _boundPipeline = ResourceId.Invalid;
        _boundStencilReference = 0;

        _activeDrawList = new DrawListState
        {
            Id = _nextDrawListId++,
            FramebufferFormat = framebufferFormat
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

    private void BindVertexArray(DrawListState drawList)
    {
        if (!drawList.VertexArray.IsValid)
        {
            return;
        }

        DirectX11VertexArrayResource vertexArray = Get<DirectX11VertexArrayResource>(drawList.VertexArray);

        fixed (ID3D11Buffer** buffers = vertexArray.Buffers)
        fixed (uint* strides = vertexArray.Strides)
        fixed (uint* offsets = vertexArray.Offsets)
        {
            _context->IASetVertexBuffers(
                0,
                (uint)vertexArray.Buffers.Length,
                buffers,
                strides,
                offsets);
        }
    }

    private void ApplyPipeline(DrawListState drawList, DirectX11RenderPipelineResource pipeline)
    {
        DirectX11ShaderProgramResource program = Get<DirectX11ShaderProgramResource>(pipeline.Program);
        _context->IASetInputLayout(pipeline.InputLayout.Handle);
        _context->IASetPrimitiveTopology(pipeline.PrimitiveTopology);
        _context->VSSetShader(program.VertexShader.Handle, null, 0);
        _context->PSSetShader(program.PixelShader.Handle, null, 0);
        _context->RSSetState(pipeline.RasterizerState.Handle);
        _context->OMSetDepthStencilState(pipeline.DepthStencilState.Handle, drawList.StencilReference);

        Span<float> blendFactor = [0.0f, 0.0f, 0.0f, 0.0f];

        fixed (float* blendFactorPointer = blendFactor)
        {
            _context->OMSetBlendState(pipeline.BlendState.Handle, blendFactorPointer, uint.MaxValue);
        }

        _boundPipeline = drawList.Pipeline;
        _boundStencilReference = drawList.StencilReference;
    }

    /// <summary>
    /// Maps uniform sets, in ascending setIndex order, onto consecutive registers: uniform buffers take b0, b1, ...,
    /// shader resource views take t0, t1, ..., and samplers take s0, s1, ... in order of appearance. Both the vertex and
    /// the pixel stage see the same slots, so a shader in either stage can read them.
    /// </summary>
    private void BindUniformSets(DrawListState drawList)
    {
        // Borrow native pointers only for this draw, retaining the storage across draws.
        _constantBuffers.Clear();
        _shaderResources.Clear();
        _samplers.Clear();

        for (int i = 0; i < drawList.UniformSets.Count; i++)
        {
            ResourceId uniformSetId = drawList.UniformSets.GetValueAtIndex(i);
            DirectX11UniformSetResource uniformSet = Get<DirectX11UniformSetResource>(uniformSetId);

            foreach (BackendUniform uniform in uniformSet.Uniforms)
            {
                switch (uniform.Type)
                {
                case UniformType.SamplerWithTexture:
                {
                    DirectX11TextureResource texture = Get<DirectX11TextureResource>(uniform.ResourceId);
                    DirectX11SamplerResource sampler = Get<DirectX11SamplerResource>(uniform.SecondaryResourceId);

                    EnsureSamplable(texture, uniform.ResourceId);
                    _shaderResources.Add((nint)texture.ShaderResourceView.Handle);
                    _samplers.Add((nint)sampler.Sampler.Handle);
                    break;
                }

                case UniformType.Texture:
                {
                    DirectX11TextureResource texture = Get<DirectX11TextureResource>(uniform.ResourceId);

                    EnsureSamplable(texture, uniform.ResourceId);
                    _shaderResources.Add((nint)texture.ShaderResourceView.Handle);
                    break;
                }

                case UniformType.Sampler:
                    _samplers.Add((nint)Get<DirectX11SamplerResource>(uniform.ResourceId).Sampler.Handle);
                    break;

                case UniformType.UniformBuffer:
                    _constantBuffers.Add((nint)Get<DirectX11BufferResource>(uniform.ResourceId).Buffer.Handle);
                    break;
                }
            }
        }

        if (_constantBuffers.Count > 0)
        {
            fixed (nint* slots = CollectionsMarshal.AsSpan(_constantBuffers))
            {
                _context->VSSetConstantBuffers(0, (uint)_constantBuffers.Count, (ID3D11Buffer**)slots);
                _context->PSSetConstantBuffers(0, (uint)_constantBuffers.Count, (ID3D11Buffer**)slots);
            }
        }

        if (_shaderResources.Count > 0)
        {
            fixed (nint* slots = CollectionsMarshal.AsSpan(_shaderResources))
            {
                _context->VSSetShaderResources(0, (uint)_shaderResources.Count, (ID3D11ShaderResourceView**)slots);
                _context->PSSetShaderResources(0, (uint)_shaderResources.Count, (ID3D11ShaderResourceView**)slots);
            }
        }

        if (_samplers.Count > 0)
        {
            fixed (nint* slots = CollectionsMarshal.AsSpan(_samplers))
            {
                _context->VSSetSamplers(0, (uint)_samplers.Count, (ID3D11SamplerState**)slots);
                _context->PSSetSamplers(0, (uint)_samplers.Count, (ID3D11SamplerState**)slots);
            }
        }
    }

    /// <summary>Collects the interface handles of resource records into the plain handle array a Direct3D set call takes.</summary>
    private static T*[] InterfaceHandles<T>(ReadOnlySpan<ComPtr<T>> values)
        where T : unmanaged, IComVtbl<T>
    {
        T*[] handles = new T*[values.Length];

        for (int index = 0; index < handles.Length; index++)
        {
            handles[index] = values[index].Handle;
        }

        return handles;
    }

    private void ClearRenderTargetView(ID3D11RenderTargetView* renderTargetView, in ClearColor clearColor)
    {
        Span<float> color = [clearColor.Red, clearColor.Green, clearColor.Blue, clearColor.Alpha];

        fixed (float* colorPointer = color)
        {
            _context->ClearRenderTargetView(renderTargetView, colorPointer);
        }
    }

}
