namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class OpenGLRenderingDeviceBackend
{
    public ResourceId SamplerCreate(in SamplerState state)
    {
        if (!Capabilities.SupportsClampToBorder && (state.RepeatU == SamplerRepeatMode.ClampToBorder
            || state.RepeatV == SamplerRepeatMode.ClampToBorder || state.RepeatW == SamplerRepeatMode.ClampToBorder))
            throw new SalixBackendException(SR.ClampToBorderUnsupported);
        ValidateAnisotropy(state.AnisotropyMaximum);
        uint handle = CreateSamplerObject(state, useMipmaps: true);
        return _resources.Add(new OpenGLSamplerResource { Handle = handle, State = state });
    }

    public ResourceId ShaderProgramCreate(in ShaderProgramCode code)
    {
        OpenGLShaderProgramResource program = LinkProgram(code.Vertex, code.Fragment);
        try
        {
            uint handle = program.Handle;
            program.TargetYSignLocation = _gl.GetUniformLocation(handle, "salix_InternalTargetYSign");
            if (program.TargetYSignLocation < 0) throw new SalixBackendException(SR.TargetYSignUniformMissing);

            int mappedBlocks = 0;
            int maxBindings = _gl.GetInteger(GLEnum.MaxUniformBufferBindings);
            foreach (ShaderUniformBlockBinding block in code.UniformBlocks)
            {
                uint index = _gl.GetUniformBlockIndex(handle, block.Name);
                if (index == uint.MaxValue) continue;
                if (block.BufferSlot >= maxBindings) throw new SalixBackendException(SR.UniformBlockSlotUnsupported(block.BufferSlot));
                _gl.UniformBlockBinding(handle, index, (uint)block.BufferSlot);
                // Different stages may share a slot, and unused lower slots still count in the bound array.
                program.RequiredBufferCount = Math.Max(program.RequiredBufferCount, block.BufferSlot + 1);
                mappedBlocks++;
            }
            if (mappedBlocks != _gl.GetProgram(handle, ProgramPropertyARB.ActiveUniformBlocks))
                throw new SalixBackendException(SR.UniformBlockBindingMissing);

            List<(int Location, int TextureSlot, int SamplerSlot)> samplers = [];
            foreach (ShaderSamplerBinding sampler in code.Samplers)
            {
                int location = _gl.GetUniformLocation(handle, sampler.Name);
                if (location >= 0) samplers.Add((location, sampler.TextureSlot, sampler.SamplerSlot));
            }
            program.Samplers = samplers.ToArray();
            return _resources.Add(program);
        }
        catch
        {
            program.Destroy(_gl);
            throw;
        }
    }

    private uint CompileAndAttach(uint program, ShaderType type, ReadOnlySpan<byte> source)
    {
        uint shader = _gl.CreateShader(type);
        try
        {
            int length = source.Length;
            fixed (byte* bytes = source)
            {
                byte* pointer = bytes;
                _gl.ShaderSource(shader, 1, &pointer, &length);
            }
            _gl.CompileShader(shader);
            if (_gl.GetShader(shader, ShaderParameterName.CompileStatus) == 0)
            {
                string log = _gl.GetShaderInfoLog(shader);
                throw new SalixBackendException(type == ShaderType.VertexShader
                    ? SR.VertexShaderCompilationFailed(log)
                    : SR.FragmentShaderCompilationFailed(log));
            }
            _gl.AttachShader(program, shader);
            return shader;
        }
        finally
        {
            // GL defers deletion of an attached shader until detach or program deletion.
            _gl.DeleteShader(shader);
        }
    }

    private OpenGLShaderProgramResource LinkProgram(ReadOnlySpan<byte> vertexSource, ReadOnlySpan<byte> fragmentSource)
    {
        uint handle = _gl.CreateProgram();
        try
        {
            uint vertex = CompileAndAttach(handle, ShaderType.VertexShader, vertexSource);
            uint fragment = CompileAndAttach(handle, ShaderType.FragmentShader, fragmentSource);
            _gl.LinkProgram(handle);
            if (_gl.GetProgram(handle, ProgramPropertyARB.LinkStatus) == 0)
            {
                throw new SalixBackendException(SR.ProgramLinkFailed(_gl.GetProgramInfoLog(handle)));
            }
            _gl.DetachShader(handle, vertex);
            _gl.DetachShader(handle, fragment);

            return new OpenGLShaderProgramResource { Handle = handle };
        }
        catch
        {
            _gl.DeleteProgram(handle);
            throw;
        }
    }

    public ResourceId UniformSetCreate(ReadOnlySpan<BackendUniform> uniforms, ResourceId shaderProgram, uint setIndex)
    {
        Get<OpenGLShaderProgramResource>(shaderProgram);

        return _resources.Add(new OpenGLUniformSetResource { Uniforms = uniforms.ToArray(), SetIndex = setIndex });
    }

    partial void ValidateAnisotropy(float maximum);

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
