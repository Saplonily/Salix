using System.Text;

namespace Salix.AssetPipeline;

internal static class ShaderProgramBuilder
{
    internal static void Plan(AssetBuild build, string key, (string Source, string Entry) vertex,
        (string Source, string Entry) fragment, bool canvasShader)
    {
        const string vertexProfile = "vs_6_0";
        const string fragmentProfile = "ps_6_0";
        string output = key + (canvasShader ? ".canvasshader" : ".shader");
        build.Add([output], [vertex.Source, fragment.Source], $"program:{vertex.Entry}:{fragment.Entry}", Write, Dependencies);

        string[] Dependencies() => ShaderCompiler.Includes(vertex.Source, vertexProfile, vertex.Entry, canvasShader)
            .Union(ShaderCompiler.Includes(fragment.Source, fragmentProfile, fragment.Entry, canvasShader), AssetFiles.PathComparer).ToArray();

        void Write(string directory)
        {
            // Reuse the job's staging path so no stage files enter the published content.
            string path = Path.Combine(directory, Path.GetFileName(output));
            byte[] vs = ShaderCompiler.Compile(vertex.Source, vertexProfile, vertex.Entry, path, canvasShader);
            byte[] ps = ShaderCompiler.Compile(fragment.Source, fragmentProfile, fragment.Entry, path, canvasShader);
            using BinaryWriter writer = new(File.Create(path));
            if (canvasShader)
            {
                WriteLayout(writer, CanvasShaderReflection.Reflect(vs, ps));
            }
            writer.Write("SSP1"u8);
            WriteStage(writer, vertex.Entry, vs);
            WriteStage(writer, fragment.Entry, ps);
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

    private static void WriteStage(BinaryWriter writer, string entry, byte[] spirv)
    {
        byte[] name = Encoding.UTF8.GetBytes(entry);
        writer.Write(name.Length);
        writer.Write(name);
        writer.Write(spirv.Length);
        writer.Write(spirv);
    }
}
