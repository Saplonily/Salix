using System.Diagnostics;

namespace Salix.AssetPipeline;

internal static class ShaderCompiler
{
    internal static void Compile(string source, string stage, string entryPoint, string output, bool shader2D = false)
        => Run(source, stage, entryPoint, shader2D, ["-Fo", output]);

    internal static string[] Includes(string source, string stage, string entryPoint, bool shader2D = false)
    {
        // DXC's SPIR-V backend supports -M but not simultaneous -MD output. Continuations preserve spaces in paths.
        string dependencies = Run(source, stage, entryPoint, shader2D, ["-M"]);
        return dependencies.ReplaceLineEndings("\n").Split("\\\n", StringSplitOptions.TrimEntries)
            .Skip(1).Select(Path.GetFullPath).Distinct(AssetFiles.PathComparer).ToArray();
    }

    private static string Run(string source, string stage, string entryPoint, bool shader2D, string[] options)
    {
        string profile = stage switch
        {
            "Vertex" => "vs_6_0",
            "Fragment" => "ps_6_0",
            _ => throw new InvalidDataException(SR.ShaderStageUnknown(stage))
        };
        ProcessStartInfo startInfo = new("dxc")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            ArgumentList = { "-T", profile, "-E", entryPoint, "-spirv", "-fvk-use-gl-layout" }
        };
        if (shader2D)
        {
            startInfo.ArgumentList.Add("-I");
            startInfo.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Includes"));
            // OpTypeSampler alone cannot distinguish SamplerState from SamplerComparisonState.
            startInfo.ArgumentList.Add("-fspv-reflect");
        }
        foreach (string option in options)
        {
            startInfo.ArgumentList.Add(option);
        }
        startInfo.ArgumentList.Add(source);

        using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException(SR.DxcStartFailed);
        Task<string> errors = process.StandardError.ReadToEndAsync();
        string stdout = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        string stderr = errors.GetAwaiter().GetResult();
        if (process.ExitCode != 0)
        {
            throw new InvalidDataException(SR.DxcCompilationFailed(source, (stderr + stdout).Trim()));
        }
        return stdout;
    }
}
