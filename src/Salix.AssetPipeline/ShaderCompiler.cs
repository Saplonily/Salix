using System.Diagnostics;

namespace Salix.AssetPipeline;

internal static class ShaderCompiler
{
    internal static byte[] Compile(string source, string profile, string entryPoint, string output, bool canvasShader)
    {
        Run(source, profile, entryPoint, canvasShader, ["-Fo", output]);
        return File.ReadAllBytes(output);
    }

    internal static string[] Includes(string source, string profile, string entryPoint, bool canvasShader)
    {
        // DXC's SPIR-V backend supports -M but not simultaneous -MD output. Continuations preserve spaces in paths.
        string dependencies = Run(source, profile, entryPoint, canvasShader, ["-M"]);
        return dependencies.ReplaceLineEndings("\n").Split("\\\n", StringSplitOptions.TrimEntries)
            .Skip(1).Select(Path.GetFullPath).Distinct(AssetFiles.PathComparer).ToArray();
    }

    private static string Run(string source, string profile, string entryPoint, bool canvasShader, string[] options)
    {
        ProcessStartInfo startInfo = new("dxc")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            ArgumentList = { "-T", profile, "-E", entryPoint, "-spirv", "-fvk-use-gl-layout" }
        };
        if (canvasShader)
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
            throw new InvalidDataException(SR.DxcCompilationFailed(source, profile, entryPoint, (stderr + stdout).Trim()));
        }
        return stdout;
    }
}
