namespace Salix.AssetPipeline;

internal static class Program
{
    private const string Usage = "Usage: Salix.AssetPipeline build [project ...] [--output directory] [--profile name] [--output-list file] [--shader-targets \"Hlsl50;Glsl330;GlslEs300\"]";

    public static int Main(string[] args)
    {
        if (args is ["--help" or "-h"] or ["build", "--help" or "-h"])
        {
            Console.WriteLine(Usage);
            return 0;
        }
        if (args.Length == 0 || args[0] != "build")
        {
            Console.Error.WriteLine(Usage);
            return 1;
        }
        int i = 1;
        while (i < args.Length && !args[i].StartsWith('-'))
        {
            i++;
        }
        string[] projects = i == 1 ? [Path.Combine("Assets", "assets.salix.json")] : args[1..i];
        string output = "Content";
        string? profile = null;
        string? outputList = null;
        string? shaderTargets = null;
        for (; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length || args[i + 1].StartsWith('-'))
            {
                Console.Error.WriteLine(Usage);
                return 1;
            }
            string value = args[i + 1];
            switch (args[i])
            {
                case "--output": output = value; break;
                case "--output-list": outputList = value; break;
                case "--profile": profile = value; break;
                case "--shader-targets" when shaderTargets is null: shaderTargets = value; break;
                default:
                    Console.Error.WriteLine(Usage);
                    return 1;
            }
        }
        try
        {
            ShaderTarget[] targets = ShaderProgramBuilder.ParseTargets(shaderTargets);
            IReadOnlyCollection<string> files = new AssetProject(output, targets).Build(projects, profile);
            if (outputList is not null)
            {
                string[] paths = files.Order(StringComparer.Ordinal).ToArray();
                if (!File.Exists(outputList) || !File.ReadLines(outputList).SequenceEqual(paths))
                {
                    File.WriteAllLines(outputList, paths);
                }
            }
            return 0;
        }
        catch (Exception exception)
        {
            string source = projects.Length == 1 ? projects[0] : "Salix.AssetPipeline";
            Console.Error.WriteLine($"{source}: error SALIX001: {exception.Message}");
            return 1;
        }
    }
}
