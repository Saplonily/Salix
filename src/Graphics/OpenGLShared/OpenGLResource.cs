namespace Salix.Graphics.OpenGL;

/// <summary>Base class for OpenGL objects managed by <see cref="ResourceTable{T}"/>.</summary>
internal abstract class OpenGLResource
{
    public abstract void Destroy(GL gl);
}
