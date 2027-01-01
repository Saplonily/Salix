using System.Text;

namespace Salix.AssetPipeline;

internal enum ShaderTarget
{
    Hlsl50 = 1,
    Glsl330 = 2,
    GlslEs300 = 3
}

internal static class ShaderProgramBuilder
{
    internal static ShaderTarget[] ParseTargets(string? value)
    {
        if (value is null) return [ShaderTarget.Hlsl50, ShaderTarget.Glsl330];
        SortedSet<ShaderTarget> targets = [];
        foreach (string name in value.Split(';', StringSplitOptions.TrimEntries))
        {
            targets.Add(name switch
            {
                nameof(ShaderTarget.Hlsl50) => ShaderTarget.Hlsl50,
                nameof(ShaderTarget.Glsl330) => ShaderTarget.Glsl330,
                nameof(ShaderTarget.GlslEs300) => ShaderTarget.GlslEs300,
                _ => throw new InvalidDataException(SR.ShaderTargetInvalid(name))
            });
        }
        return [.. targets];
    }

    internal static void Plan(AssetBuild build, string key, (string Source, string Entry) vertex,
        (string Source, string Entry) fragment, bool canvasShader, ShaderTarget[] targets)
    {
        const string vertexProfile = "vs_6_0";
        const string fragmentProfile = "ps_6_0";
        string output = key + (canvasShader ? ".canvasshader" : ".shader");
        string options = $"program:{vertex.Entry}:{fragment.Entry}:{string.Join(';', targets)}";
        build.Add([output], [vertex.Source, fragment.Source], options, Write, Dependencies);

        string[] Dependencies() => ShaderCompiler.Includes(vertex.Source, vertexProfile, vertex.Entry, canvasShader)
            .Union(ShaderCompiler.Includes(fragment.Source, fragmentProfile, fragment.Entry, canvasShader), AssetFiles.PathComparer).ToArray();

        void Write(string directory)
        {
            // Reuse the job's staging path so no stage files enter the published content.
            string path = Path.Combine(directory, Path.GetFileName(output));
            byte[] vs = ShaderCompiler.Compile(vertex.Source, vertexProfile, vertex.Entry, path, canvasShader);
            byte[] ps = ShaderCompiler.Compile(fragment.Source, fragmentProfile, fragment.Entry, path, canvasShader);
            using BinaryWriter writer = new(File.Create(path));
            using SpirvModule vertexModule = new(vs);
            using SpirvModule fragmentModule = new(ps);
            if (canvasShader) WriteLayout(writer, CanvasShaderReflection.Reflect(vertexModule, fragmentModule));
            WriteVariants(writer, vertexModule, fragmentModule, targets);
        }
    }

    private static void WriteLayout(BinaryWriter writer, CanvasParameterLayout layout)
    {
        writer.Write("S2D2"u8);
        writer.Write(layout.BlockSize);
        writer.Write(layout.Parameters.Count);
        foreach ((string name, string type, int offset) in layout.Parameters)
        {
            writer.Write(name);
            writer.Write(type);
            writer.Write(offset);
        }
        writer.Write(layout.Textures.Count);
        foreach (string name in layout.Textures)
        {
            writer.Write(name);
        }
    }

    private static void WriteVariants(BinaryWriter writer, SpirvModule vertex, SpirvModule fragment, ShaderTarget[] targets)
    {
        writer.Write("SSP2"u8);
        writer.Write(targets.Length);
        foreach (ShaderTarget target in targets)
        {
            var variant = ShaderTranspiler.Translate(vertex, fragment, target);
            writer.Write((int)target);
            // A loader can skip unselected variants without decoding their code or bindings.
            long lengthOffset = writer.BaseStream.Position;
            writer.Write(0);
            WriteText(writer, variant.Vertex);
            WriteText(writer, variant.Fragment);
            writer.Write(variant.Bindings.Blocks.Count);
            foreach ((string name, uint slot) in variant.Bindings.Blocks)
            {
                WriteText(writer, name);
                writer.Write(slot);
            }
            writer.Write(variant.Bindings.Samplers.Count);
            foreach ((string name, var pair) in variant.Bindings.Samplers)
            {
                WriteText(writer, name);
                writer.Write(pair.Texture);
                writer.Write(pair.Sampler);
            }
            long end = writer.BaseStream.Position;
            writer.BaseStream.Position = lengthOffset;
            writer.Write(checked((int)(end - lengthOffset - sizeof(int))));
            writer.BaseStream.Position = end;
        }
    }

    private static void WriteText(BinaryWriter writer, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }
}
