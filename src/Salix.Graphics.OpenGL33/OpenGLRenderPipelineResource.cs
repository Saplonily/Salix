using Silk.NET.OpenGL;

namespace Salix.Graphics.OpenGL33;

internal sealed class OpenGLRenderPipelineResource : OpenGLResource
{
    public ResourceId Program;
    public PrimitiveType Primitive;
    public bool Wireframe;
    public PolygonCullMode CullMode;
    public PolygonFrontFace FrontFace;
    public bool DepthClampEnabled;
    public bool DepthTest;
    public bool DepthWrite;
    public CompareOperator DepthCompareOperator;
    public required PipelineColorBlendAttachment[] Blends;
    public required FramebufferFormat FramebufferFormat;
    public TextureSamples Samples = TextureSamples.Samples1;
    public bool StencilTest;
    public StencilFaceState FrontStencil;
    public StencilFaceState BackStencil;
    public byte StencilReadMask;
    public byte StencilWriteMask;

    public override void Destroy(GL gl)
    {
    }
}

