using Silk.NET.OpenGL;
using GLUniformType = Silk.NET.OpenGL.UniformType;

namespace Salix.Graphics.OpenGL33;

/// <summary>Mapping from Salix data formats to OpenGL pixel formats.</summary>
internal readonly record struct OpenGLFormatDescription(
    InternalFormat InternalFormat,
    PixelFormat PixelFormat,
    PixelType PixelType,
    int ComponentCount,
    bool Normalized)
{
    public int BytesPerPixel => PixelType == PixelType.UnsignedByte ? ComponentCount : 4 * ComponentCount;
}

