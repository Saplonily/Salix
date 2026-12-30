using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Silk.NET.OpenGL;
using GLUniformType = Silk.NET.OpenGL.UniformType;

namespace Salix.Graphics.OpenGL33;

internal sealed unsafe partial class OpenGL33RenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    public FramebufferFormat FramebufferGetFormat(ResourceId framebuffer) => Get<OpenGLFramebufferResource>(framebuffer).Format;

    public ResourceId FramebufferCreate(ReadOnlySpan<ResourceId> textures, FramebufferFormat? formatOverride)
    {
        if (textures.IsEmpty)
        {
            throw new SalixBackendException(SR.FramebufferAttachmentRequired);
        }

        OpenGLTextureResource[] attachedTextures = new OpenGLTextureResource[textures.Length];

        for (int index = 0; index < textures.Length; index++)
        {
            OpenGLTextureResource texture = Get<OpenGLTextureResource>(textures[index]);

            if (texture.Format.Type != TextureType.Texture2D)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentType(index, texture.Format.Type));
            }

            if (texture.Format.ArrayLayers != 1 || texture.Format.Depth != 1)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentLayer(index, texture.Format.ArrayLayers));
            }

            if (texture.Format.Width <= 0 || texture.Format.Height <= 0)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentSize(index, texture.Format.Width, texture.Format.Height));
            }

            bool depthStencil = OpenGLConversions.IsDepthStencil(texture.Format.Format);
            TextureUsageBits requiredUsage = depthStencil ? TextureUsageBits.DepthStencilAttachment : TextureUsageBits.ColorAttachment;

            if ((texture.Format.Usage & requiredUsage) == 0)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentUsage(
                    index, depthStencil ? "depth/stencil" : "color", requiredUsage));
            }

            for (int previous = 0; previous < index; previous++)
            {
                if (textures[previous] == textures[index])
                {
                    throw new SalixBackendException(SR.FramebufferDuplicateAttachment(textures[index]));
                }
            }

            attachedTextures[index] = texture;
        }

        int width = attachedTextures.Length > 0 ? attachedTextures[0].Format.Width : 0;
        int height = attachedTextures.Length > 0 ? attachedTextures[0].Format.Height : 0;
        int sampleCount = attachedTextures.Length > 0 ? attachedTextures[0].SampleCount : 1;
        var colorCount = 0;
        var depthCount = 0;

        for (int index = 0; index < attachedTextures.Length; index++)
        {
            OpenGLTextureResource texture = attachedTextures[index];

            if (texture.Format.Width != width || texture.Format.Height != height)
            {
                throw new SalixBackendException(
                    SR.FramebufferAttachmentSizeMismatch(index, texture.Format.Width, texture.Format.Height, width, height));
            }

            if (texture.SampleCount != sampleCount)
            {
                throw new SalixBackendException(SR.FramebufferAttachmentSamplesMismatch(index, texture.SampleCount, sampleCount));
            }

            if (OpenGLConversions.IsColorFormat(texture.Format.Format))
            {
                colorCount++;
            }
            else
            {
                depthCount++;
            }
        }

        if (depthCount > 1)
        {
            throw new SalixBackendException(SR.FramebufferDepthAttachmentLimit(depthCount));
        }

        if (colorCount > MaximumColorAttachments)
        {
            throw new SalixBackendException(SR.FramebufferColorAttachmentLimit(colorCount, MaximumColorAttachments));
        }

        if (colorCount > 0)
        {
            int hardwareLimit = _gl.GetInteger(GetPName.MaxColorAttachments);
            if (colorCount > hardwareLimit)
            {
                throw new SalixBackendException(SR.FramebufferColorAttachmentLimit(colorCount, hardwareLimit));
            }
        }

        FramebufferFormat format = GetFramebufferFormat(attachedTextures, formatOverride);

        var handle = 0u;
        _gl.GenFramebuffers(1, &handle);

        uint previousFramebuffer = _boundFramebuffer;
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, handle);
        _boundFramebuffer = handle;

        ResourceId[] colorAttachmentIds = new ResourceId[colorCount];
        DrawBufferMode[] drawBuffers = new DrawBufferMode[colorCount];
        var colorIndex = 0;
        var hasStencil = false;
        var srgb = false;

        for (int index = 0; index < attachedTextures.Length; index++)
        {
            OpenGLTextureResource texture = attachedTextures[index];

            if (OpenGLConversions.IsDepthStencil(texture.Format.Format))
            {
                FramebufferAttachment attachment = texture.Format.Format == DataFormat.Depth24Stencil8
                    ? FramebufferAttachment.DepthStencilAttachment
                    : FramebufferAttachment.DepthAttachment;

                hasStencil |= texture.Format.Format == DataFormat.Depth24Stencil8;
                _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, attachment, texture.Target, texture.Handle, 0);
            }
            else
            {
                FramebufferAttachment attachment = FramebufferAttachment.ColorAttachment0 + colorIndex;
                _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, attachment, texture.Target, texture.Handle, 0);
                colorAttachmentIds[colorIndex] = textures[index];
                drawBuffers[colorIndex] = ToDrawBufferMode(colorIndex);
                srgb |= OpenGLConversions.IsSrgbFormat(texture.Format.Format);
                colorIndex++;
            }
        }

        if (colorCount > 0)
        {
            _gl.DrawBuffers(drawBuffers);
        }
        else
        {
            // A depth-only framebuffer must select no color buffer; strict GL 3.3 drivers reject the default color attachment 0.
            _gl.DrawBuffer(DrawBufferMode.None);
            _gl.ReadBuffer(ReadBufferMode.None);
        }

        GLEnum status = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != (GLEnum)FramebufferStatus.Complete)
        {
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, previousFramebuffer);
            _boundFramebuffer = previousFramebuffer;

            var incompleteHandle = handle;
            _gl.DeleteFramebuffers(1, &incompleteHandle);

            throw new SalixBackendException(SR.FramebufferIncomplete(((uint)status).ToString("X4")));
        }

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, previousFramebuffer);
        _boundFramebuffer = previousFramebuffer;

        return _resources.Add(new OpenGLFramebufferResource
        {
            Handle = handle,
            Format = format,
            Width = width,
            Height = height,
            SampleCount = sampleCount,
            HasStencil = hasStencil,
            Srgb = srgb,
            ColorAttachmentIds = colorAttachmentIds,
            DrawBuffers = drawBuffers
        });
    }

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
}
