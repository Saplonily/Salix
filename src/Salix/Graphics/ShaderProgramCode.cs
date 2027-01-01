using System.Text.Unicode;

namespace Salix;

/// <summary>Target source language and profile of a complete shader program.</summary>
public enum ShaderFormat
{
    Hlsl50 = 1,
    Glsl330 = 2,
    GlslEs300 = 3
}

/// <summary>Maps a linked uniform block name to the buffer at bN.</summary>
public readonly record struct ShaderUniformBlockBinding
{
    public ShaderUniformBlockBinding(string name, int bufferSlot)
    {
        Name = name;
        BufferSlot = bufferSlot;
    }

    public string Name { get; }
    public int BufferSlot { get; }
}

/// <summary>Maps a combined sampler uniform to independent texture and sampler slots.</summary>
public readonly record struct ShaderSamplerBinding
{
    public ShaderSamplerBinding(string name, int textureSlot, int samplerSlot)
    {
        Name = name;
        TextureSlot = textureSlot;
        SamplerSlot = samplerSlot;
    }

    public string Name { get; }
    public int TextureSlot { get; }
    public int SamplerSlot { get; }
}

/// <summary>UTF-8 sources with entry point main and their linked bindings, borrowed through program creation.</summary>
public readonly ref struct ShaderProgramCode
{
    public ShaderProgramCode(ShaderFormat format, ReadOnlySpan<byte> vertex, ReadOnlySpan<byte> fragment,
        ReadOnlySpan<ShaderUniformBlockBinding> uniformBlocks = default, ReadOnlySpan<ShaderSamplerBinding> samplers = default)
    {
        if (!Enum.IsDefined(format)) throw new ArgumentOutOfRangeException(nameof(format));
        ValidateSource(vertex, nameof(vertex));
        ValidateSource(fragment, nameof(fragment));
        if (!uniformBlocks.IsEmpty || !samplers.IsEmpty)
        {
            if (format == ShaderFormat.Hlsl50) throw new ArgumentException(SR.ShaderBindingsInvalid);
            HashSet<string> names = new(StringComparer.Ordinal);
            foreach (ShaderUniformBlockBinding block in uniformBlocks)
            {
                if (block.BufferSlot < 0 || !AddName(block.Name)) throw new ArgumentException(SR.ShaderBindingsInvalid, nameof(uniformBlocks));
            }
            foreach (ShaderSamplerBinding sampler in samplers)
            {
                if (sampler.TextureSlot < 0 || sampler.SamplerSlot < 0 || !AddName(sampler.Name))
                    throw new ArgumentException(SR.ShaderBindingsInvalid, nameof(samplers));
            }

            bool AddName(string name) => !string.IsNullOrEmpty(name) && !name.Contains('\0') && names.Add(name);
        }
        Format = format;
        Vertex = vertex;
        Fragment = fragment;
        UniformBlocks = uniformBlocks;
        Samplers = samplers;
    }

    public ShaderFormat Format { get; }
    public ReadOnlySpan<byte> Vertex { get; }
    public ReadOnlySpan<byte> Fragment { get; }
    public ReadOnlySpan<ShaderUniformBlockBinding> UniformBlocks { get; }
    public ReadOnlySpan<ShaderSamplerBinding> Samplers { get; }

    private static void ValidateSource(ReadOnlySpan<byte> source, string parameter)
    {
        if (source.IsEmpty || source.Contains((byte)0) || !Utf8.IsValid(source))
            throw new ArgumentException(SR.ShaderCodeInvalid, parameter);
    }
}
