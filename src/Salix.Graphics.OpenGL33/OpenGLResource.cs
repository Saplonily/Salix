using Silk.NET.OpenGL;

namespace Salix.Graphics.OpenGL33;

/// <summary>Base class for OpenGL objects managed by <see cref="ResourceTable{T}"/>.</summary>
internal abstract class OpenGLResource
{
    public abstract void Destroy(GL gl);
}
