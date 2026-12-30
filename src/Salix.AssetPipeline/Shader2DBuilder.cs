namespace Salix.AssetPipeline;

internal static class Shader2DBuilder
{
    internal static void Plan(AssetBuild build, string key, (string Source, string Entry)? vertex, (string Source, string Entry) fragment)
    {
        string output = key + ".shader2d";
        string[] inputs = vertex is null ? [fragment.Source] : [vertex.Value.Source, fragment.Source];
        build.Add([output], inputs, $"shader2D:{vertex?.Entry}:{fragment.Entry}", Write, Dependencies);

        string[] Dependencies()
        {
            string[] includes = ShaderCompiler.Includes(fragment.Source, "Fragment", fragment.Entry, shader2D: true);
            return vertex is null ? includes : includes.Union(
                ShaderCompiler.Includes(vertex.Value.Source, "Vertex", vertex.Value.Entry, shader2D: true), AssetFiles.PathComparer).ToArray();
        }

        void Write(string directory)
        {
            // Reuse the job's staging path so no stage files enter the published content.
            string path = Path.Combine(directory, Path.GetFileName(output));
            byte[] vs = vertex is null ? [] : Compile(vertex.Value, "Vertex", path);
            byte[] ps = Compile(fragment, "Fragment", path);
            Shader2DLayout layout = Shader2DReflection.Reflect(vs, ps);

            using BinaryWriter writer = new(File.Create(path));
            writer.Write("S2D1"u8);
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
            WriteStage(writer, vertex?.Entry ?? string.Empty, vs);
            WriteStage(writer, fragment.Entry, ps);
        }
    }

    private static byte[] Compile((string Source, string Entry) input, string stage, string path)
    {
        ShaderCompiler.Compile(input.Source, stage, input.Entry, path, shader2D: true);
        return File.ReadAllBytes(path);
    }

    private static void WriteStage(BinaryWriter writer, string entry, byte[] spirv)
    {
        writer.Write(entry);
        writer.Write(spirv.Length);
        writer.Write(spirv);
    }
}
