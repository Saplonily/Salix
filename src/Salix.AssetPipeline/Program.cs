namespace Salix.AssetPipeline;

internal static class Program
{
    private const string Usage = "Usage: Salix.AssetPipeline build [project] [--output directory] [--profile name] [--output-list file]";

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
        string project = Path.Combine("Assets", "assets.salix.json");
        string output = "Content";
        string? profile = null;
        string? outputList = null;
        int i = 1;
        if (args.Length > 1 && !args[i].StartsWith('-'))
        {
            project = args[i++];
        }
        for (; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length || args[i + 1].StartsWith('-') || args[i] is not ("--output" or "--profile" or "--output-list"))
            {
                Console.Error.WriteLine(Usage);
                return 1;
            }
            if (args[i] == "--output")
            {
                output = args[i + 1];
            }
            else if (args[i] == "--output-list")
            {
                outputList = args[i + 1];
            }
            else
            {
                profile = args[i + 1];
            }
        }
        try
        {
            IReadOnlyCollection<string> files = new AssetProject(output).Build(project, profile);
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
            Console.Error.WriteLine($"{project}: error SALIX001: {exception.Message}");
            return 1;
        }
    }
}
