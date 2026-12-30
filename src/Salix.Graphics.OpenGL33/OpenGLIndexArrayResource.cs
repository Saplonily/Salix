using Silk.NET.OpenGL;

namespace Salix.Graphics.OpenGL33;

internal sealed class OpenGLIndexArrayResource : OpenGLResource
{
    public uint Handle;
    public uint Count;
    public uint OffsetInBytes;
    public DrawElementsType Type;

    public override void Destroy(GL gl)
    {
        // The index buffer is owned by its IndexBuffer resource; nothing is allocated here.
        Handle = 0;
    }
}

