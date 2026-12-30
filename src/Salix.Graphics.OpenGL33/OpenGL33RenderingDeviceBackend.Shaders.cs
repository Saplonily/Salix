using System.Text.RegularExpressions;
using Silk.NET.OpenGL;

namespace Salix.Graphics.OpenGL33;

internal sealed unsafe partial class OpenGL33RenderingDeviceBackend : IRenderingDeviceBackend, IDisposable
{
    public ResourceId SamplerCreate(in SamplerState state)
    {
        uint handle = CreateSamplerObject(state, useMipmaps: true);
        return _resources.Add(new OpenGLSamplerResource { Handle = handle, State = state });
    }

    public ResourceId ShaderCreateFromSpirv(ShaderStage stage, ReadOnlySpan<byte> spirv, string entryPoint)
    {
        string source = SpirvTranspiler.TranspileToGlsl(spirv, stage, entryPoint, out var samplers);
        return CompileShader(stage, stage == ShaderStage.Vertex ? PostProcessVertexShaderSource(source) : source, samplers);
    }

    private ResourceId CompileShader(ShaderStage stage, string source, (string Name, int TextureSlot, int SamplerSlot)[]? samplers = null)
    {
        ShaderType type = stage == ShaderStage.Vertex ? ShaderType.VertexShader : ShaderType.FragmentShader;
        uint handle = _gl.CreateShader(type);

        _gl.ShaderSource(handle, source);
        _gl.CompileShader(handle);

        if (_gl.GetShader(handle, ShaderParameterName.CompileStatus) == 0)
        {
            string log = _gl.GetShaderInfoLog(handle);
            _gl.DeleteShader(handle);

            throw new SalixBackendException(stage == ShaderStage.Vertex
                ? SR.VertexShaderCompilationFailed(log)
                : SR.FragmentShaderCompilationFailed(log));
        }

        return _resources.Add(new OpenGLShaderResource { Handle = handle, Stage = stage, Samplers = samplers ?? [] });
    }

    // Salix fixes two clip-space conventions that GL 3.3 cannot express natively:
    // - NDC depth is [0, 1] (near 0, far 1), while GL clips at z = -w and stores (z / w + 1) / 2 as window depth.
    // - Texture row zero is the top row, while GL rasterizes with the origin at the bottom left. An offscreen target
    //   therefore flips Y so its rows match a CPU upload; screen rendering stays native.
    private const string TargetYSign = "salix_InternalTargetYSign";

    private static string PostProcessVertexShaderSource(string source)
    {
        // A GLSL version directive may follow whitespace and comments, but must precede the injected macro.
        Match version = Regex.Match(source, @"\A(?:\s|//[^\r\n]*|/\*[\s\S]*?\*/)*\#[ \t]*version\b[^\r\n]*");
        int insertion = version.Length;

        return string.Concat(
            source.AsSpan(0, insertion),
            "\n#define main salix_InternalVertexMain\n",
            source.AsSpan(insertion),
            $$"""

            #undef main
            uniform float {{TargetYSign}};
            void main()
            {
                salix_InternalVertexMain();
                gl_Position.y *= {{TargetYSign}};
                // [0, 1] NDC depth to GL's [-1, 1] clip range; the divide by w is unchanged.
                gl_Position.z = 2.0 * gl_Position.z - gl_Position.w;
            }

            """);
    }

    public ResourceId ShaderProgramCreate(ResourceId vertexShader, ResourceId fragmentShader)
    {
        OpenGLShaderResource vertex = Get<OpenGLShaderResource>(vertexShader);
        OpenGLShaderResource fragment = Get<OpenGLShaderResource>(fragmentShader);

        if (vertex.Stage != ShaderStage.Vertex)
        {
            throw new SalixBackendException(SR.ShaderStageMismatch(vertexShader, ShaderStage.Vertex, vertex.Stage));
        }

        if (fragment.Stage != ShaderStage.Fragment)
        {
            throw new SalixBackendException(SR.ShaderStageMismatch(fragmentShader, ShaderStage.Fragment, fragment.Stage));
        }

        uint handle = _gl.CreateProgram();
        _gl.AttachShader(handle, vertex.Handle);
        _gl.AttachShader(handle, fragment.Handle);
        _gl.LinkProgram(handle);

        if (_gl.GetProgram(handle, ProgramPropertyARB.LinkStatus) == 0)
        {
            string log = _gl.GetProgramInfoLog(handle);
            _gl.DeleteProgram(handle);
            throw new SalixBackendException(SR.ProgramLinkFailed(log));
        }

        int targetYSignLocation = _gl.GetUniformLocation(handle, TargetYSign);
        if (targetYSignLocation < 0)
        {
            _gl.DeleteProgram(handle);
            throw new SalixBackendException(SR.TargetYSignUniformMissing);
        }

        var samplers = vertex.Samplers.Union(fragment.Samplers)
            .Select(pair => (Location: _gl.GetUniformLocation(handle, pair.Name), pair.TextureSlot, pair.SamplerSlot))
            .Where(pair => pair.Location >= 0).ToArray();
        int blockCount = _gl.GetProgram(handle, ProgramPropertyARB.ActiveUniformBlocks);

        for (uint blockIndex = 0; blockIndex < (uint)blockCount; blockIndex++)
        {
            _gl.UniformBlockBinding(handle, blockIndex, blockIndex);
        }

        // The linked executable no longer needs the shader objects; their resources can be linked again.
        _gl.DetachShader(handle, vertex.Handle);
        _gl.DetachShader(handle, fragment.Handle);

        return _resources.Add(new OpenGLShaderProgramResource
        {
            Handle = handle,
            Samplers = samplers,
            UniformBlockCount = blockCount,
            TargetYSignLocation = targetYSignLocation
        });
    }

    public ResourceId UniformSetCreate(ReadOnlySpan<BackendUniform> uniforms, ResourceId shaderProgram, uint setIndex)
    {
        Get<OpenGLShaderProgramResource>(shaderProgram);

        return _resources.Add(new OpenGLUniformSetResource { Uniforms = uniforms.ToArray(), SetIndex = setIndex });
    }

    private uint CreateSamplerObject(in SamplerState state, bool useMipmaps)
    {
        var handle = 0u;
        _gl.GenSamplers(1, &handle);

        int minFilter = (int)(useMipmaps
            ? OpenGLConversions.ToMinFilter(state)
            : OpenGLConversions.ToMinFilterWithoutMipmaps(state));

        int magFilter = (int)OpenGLConversions.ToFilter(state.MagnificationFilter);

        _gl.SamplerParameter(handle, SamplerParameterI.MinFilter, minFilter);
        _gl.SamplerParameter(handle, SamplerParameterI.MagFilter, magFilter);
        _gl.SamplerParameter(handle, SamplerParameterI.WrapS, (int)OpenGLConversions.ToWrapMode(state.RepeatU));
        _gl.SamplerParameter(handle, SamplerParameterI.WrapT, (int)OpenGLConversions.ToWrapMode(state.RepeatV));
        _gl.SamplerParameter(handle, SamplerParameterI.WrapR, (int)OpenGLConversions.ToWrapMode(state.RepeatW));

        if (state.AnisotropyMaximum > 1.0f)
        {
            _gl.SamplerParameter(handle, SamplerParameterF.MaxAnisotropy, state.AnisotropyMaximum);
        }

        return handle;
    }

    /// <summary>A single-mipmap texture combined with a mipmap-stage sampler yields an incomplete texture, so the sampler follows the texture's actual mip levels.</summary>
    private uint ResolveSamplerHandle(OpenGLSamplerResource sampler, bool textureHasMipmaps)
        => textureHasMipmaps ? sampler.Handle : GetOrCreateSamplerWithoutMipmaps(sampler.State);

    private uint GetOrCreateSamplerWithoutMipmaps(in SamplerState state)
    {
        if (!_nonMipmapSamplers.TryGetValue(state, out uint handle))
        {
            handle = CreateSamplerObject(state, useMipmaps: false);
            _nonMipmapSamplers[state] = handle;
        }

        return handle;
    }
}
