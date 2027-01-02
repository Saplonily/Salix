namespace Salix.Graphics.OpenGL;

internal enum GLEnum : uint
{
    NoError = 0,
    InvalidEnum = 0x0500,
    InvalidValue = 0x0501,
    InvalidOperation = 0x0502,
    InvalidFramebufferOperation = 0x0506,
    OutOfMemory = 0x0505,
    ContextLost = 0x0507,
    MajorVersion = 0x821B,
    MinorVersion = 0x821C,
    NumExtensions = 0x821D,
    Extensions = 0x1F03,
    MaxTextureMaxAnisotropy = 0x84FF,
    MaxTextureSize = 0x0D33,
    Max3DTextureSize = 0x8073,
    MaxCubeMapTextureSize = 0x851C,
    MaxArrayTextureLayers = 0x88FF,
    MaxVertexAttribs = 0x8869,
    MaxUniformBlockSize = 0x8A30,
    MaxUniformBufferBindings = 0x8A2F,
    MaxTextureImageUnits = 0x8872,
    MaxColorAttachments = 0x8CDF,
    MaxDrawBuffers = 0x8824,
    MaxRenderbufferSize = 0x84E8,
    MaxSamples = 0x8D57,
    MaxColorTextureSamples = 0x910E,
    MaxDepthTextureSamples = 0x910F,
    DrawBuffer0 = 0x8825,
    ReadBuffer = 0x0C02,
    Back = 0x0405,
    Linear = 0x2601,
    Srgb = 0x8C40,
    FramebufferAttachmentColorEncoding = 0x8210,
    TextureSamples = 0x9106,
    RenderbufferSamples = 0x8CAB,
    SampleBuffers = 0x80A8,
    NumSampleCounts = 0x9380,
    Samples = 0x80A9,
    Renderbuffer = 0x8D41,
    InternalformatSupported = 0x826F,
    FramebufferRenderable = 0x8289,
    Filter = 0x829A,
    FramebufferBlend = 0x828B,
    DepthStencil = 0x84F9,
    FramebufferComplete = 0x8CD5,
}

internal enum EnableCap : uint
{
    Blend = 0x0BE2, CullFace = 0x0B44, DepthClamp = 0x864F, DepthTest = 0x0B71,
    FramebufferSrgb = 0x8DB9, Multisample = 0x809D, ScissorTest = 0x0C11,
    StencilTest = 0x0B90, TextureCubeMapSeamless = 0x884F
}

internal enum BufferTarget : uint
{
    ArrayBuffer = 0x8892, ElementArrayBuffer = 0x8893, UniformBuffer = 0x8A11,
    CopyWriteBuffer = 0x8F37
}

internal enum BufferUsage : uint { StaticDraw = 0x88E4, DynamicDraw = 0x88E8 }
internal enum BlendEquation : uint { FuncAdd = 0x8006, FuncSubtract = 0x800A, FuncReverseSubtract = 0x800B, Min = 0x8007, Max = 0x8008 }
internal enum ProgramParameter : uint { LinkStatus = 0x8B82, ActiveUniformBlocks = 0x8A36, InfoLogLength = 0x8B84 }
internal enum ShaderType : uint { VertexShader = 0x8B31, FragmentShader = 0x8B30 }
internal enum ShaderParameterName : uint { CompileStatus = 0x8B81, InfoLogLength = 0x8B84 }
internal enum SamplerParameterName : uint { MinFilter = 0x2801, MagFilter = 0x2800, WrapS = 0x2802, WrapT = 0x2803, WrapR = 0x8072, MaxAnisotropy = 0x84FE }
internal enum StringName : uint { Version = 0x1F02 }
internal enum InternalFormat : uint
{
    R8 = 0x8229, RG8 = 0x822B, Rgba8 = 0x8058, Srgb8Alpha8 = 0x8C43,
    R32f = 0x822E, RG32f = 0x8230, Rgb32f = 0x8815, Rgba32f = 0x8814,
    Depth24Stencil8 = 0x88F0, DepthComponent32f = 0x8CAC
}
internal enum PixelFormat : uint { Red = 0x1903, RG = 0x8227, Rgb = 0x1907, Rgba = 0x1908, Bgra = 0x80E1, DepthComponent = 0x1902, DepthStencil = 0x84F9 }
internal enum PixelType : uint { UnsignedByte = 0x1401, Float = 0x1406, UnsignedInt248 = 0x84FA }
internal enum TextureTarget : uint
{
    Texture2D = 0x0DE1, Texture3D = 0x806F, TextureCubeMap = 0x8513, TextureCubeMapPositiveX = 0x8515,
    Texture2DArray = 0x8C1A, Texture2DMultisample = 0x9100, ProxyTexture2DMultisample = 0x9101
}
internal enum PrimitiveType : uint { Points = 0x0000, Lines = 0x0001, LineStrip = 0x0003, Triangles = 0x0004, TriangleStrip = 0x0005 }
internal enum DrawElementsType : uint { UnsignedShort = 0x1403, UnsignedInt = 0x1405 }
internal enum BlendingFactor : uint
{
    Zero = 0, One = 1, SrcColor = 0x0300, OneMinusSrcColor = 0x0301, SrcAlpha = 0x0302,
    OneMinusSrcAlpha = 0x0303, DstAlpha = 0x0304, OneMinusDstAlpha = 0x0305,
    DstColor = 0x0306, OneMinusDstColor = 0x0307
}
internal enum FramebufferTarget : uint { Framebuffer = 0x8D40, ReadFramebuffer = 0x8CA8, DrawFramebuffer = 0x8CA9 }
internal enum FramebufferAttachment : uint { DepthAttachment = 0x8D00, DepthStencilAttachment = 0x821A, ColorAttachment0 = 0x8CE0 }
internal enum DrawBufferMode : uint { None = 0, ColorAttachment0 = 0x8CE0 }
internal enum ReadBufferMode : uint { None = 0, ColorAttachment0 = 0x8CE0 }
internal enum ClearBufferMask : uint { ColorBufferBit = 0x00004000 }
internal enum BlitFramebufferFilter : uint { Nearest = 0x2600 }
internal enum TextureParameterName : uint
{
    TextureMagFilter = 0x2800, TextureMinFilter = 0x2801, TextureWrapS = 0x2802, TextureWrapT = 0x2803,
    TextureWrapR = 0x8072, TextureMaxLevel = 0x813D
}
internal enum TextureMinFilter : uint
{
    Nearest = 0x2600, Linear = 0x2601, NearestMipmapNearest = 0x2700, LinearMipmapNearest = 0x2701,
    NearestMipmapLinear = 0x2702, LinearMipmapLinear = 0x2703
}
internal enum TextureMagFilter : uint { Nearest = 0x2600, Linear = 0x2601 }
internal enum TextureWrapMode : uint { Repeat = 0x2901, ClampToEdge = 0x812F, MirroredRepeat = 0x8370, ClampToBorder = 0x812D }
internal enum PixelStoreParameter : uint { PackAlignment = 0x0D05, UnpackAlignment = 0x0CF5 }
internal enum DepthFunction : uint { Never = 0x0200, Less = 0x0201, Equal = 0x0202, Lequal = 0x0203, Greater = 0x0204, Notequal = 0x0205, Gequal = 0x0206, Always = 0x0207 }
internal enum StencilFunction : uint { Never = 0x0200, Less = 0x0201, Equal = 0x0202, Lequal = 0x0203, Greater = 0x0204, Notequal = 0x0205, Gequal = 0x0206, Always = 0x0207 }
internal enum StencilOp : uint { Zero = 0, Keep = 0x1E00, Replace = 0x1E01, Incr = 0x1E02, Decr = 0x1E03, Invert = 0x150A, IncrWrap = 0x8507, DecrWrap = 0x8508 }
internal enum TriangleFace : uint { Front = 0x0404, Back = 0x0405, FrontAndBack = 0x0408 }
internal enum FrontFaceDirection : uint { CW = 0x0900, Ccw = 0x0901 }
internal enum PolygonMode : uint { Line = 0x1B01, Fill = 0x1B02 }
internal enum BufferKind : uint { Color = 0x1800 }
internal enum RenderbufferTarget : uint { Renderbuffer = 0x8D41 }
internal enum TextureUnit : uint { Texture0 = 0x84C0 }
