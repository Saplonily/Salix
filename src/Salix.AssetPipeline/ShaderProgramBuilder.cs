using System.Text;

namespace Salix.AssetPipeline;

internal static class ShaderProgramBuilder
{
    internal static void Plan(AssetBuild build, string key, (string Source, string Entry) vertex,
        (string Source, string Entry) fragment, bool shader2D)
    {
        const string vertexProfile = "vs_6_0";
        const string fragmentProfile = "ps_6_0";
        string output = key + (shader2D ? ".shader2d" : ".shader");
        build.Add([output], [vertex.Source, fragment.Source], $"program:{vertex.Entry}:{fragment.Entry}", Write, Dependencies);

        string[] Dependencies() => ShaderCompiler.Includes(vertex.Source, vertexProfile, vertex.Entry, shader2D)
            .Union(ShaderCompiler.Includes(fragment.Source, fragmentProfile, fragment.Entry, shader2D), AssetFiles.PathComparer).ToArray();

        void Write(string directory)
        {
            // Reuse the job's staging path so no stage files enter the published content.
            string path = Path.Combine(directory, Path.GetFileName(output));
            byte[] vs = ShaderCompiler.Compile(vertex.Source, vertexProfile, vertex.Entry, path, shader2D);
            byte[] ps = ShaderCompiler.Compile(fragment.Source, fragmentProfile, fragment.Entry, path, shader2D);
            using BinaryWriter writer = new(File.Create(path));
            if (shader2D)
            {
                WriteLayout(writer, Shader2DReflection.Reflect(vs, ps));
            }
            writer.Write("SSP1"u8);
            WriteStage(writer, vertex.Entry, vs);
            WriteStage(writer, fragment.Entry, ps);
        }
    }

    private static void WriteLayout(BinaryWriter writer, Shader2DLayout layout)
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
