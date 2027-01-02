using System.ComponentModel;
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

    internal static void ValidateGlsl(ShaderTarget target, string vertex, string fragment)
    {
        string directory = Directory.CreateTempSubdirectory("salix-glsl-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "vertex.vert"), vertex);
            File.WriteAllText(Path.Combine(directory, "fragment.frag"), fragment);
            ProcessStartInfo command = new("glslangValidator")
            {
                WorkingDirectory = directory,
                ArgumentList = { "-l", "vertex.vert", "fragment.frag" }
            };
            Execute(command, error => SR.GlslValidationFailed(target, error));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string Run(string source, string profile, string entryPoint, bool canvasShader, string[] options)
    {
        ProcessStartInfo startInfo = new("dxc")
        {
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

        return Execute(startInfo, error => SR.DxcCompilationFailed(source, profile, entryPoint, error));
    }

    private static string Execute(ProcessStartInfo startInfo, Func<string, string> diagnostic)
    {
        startInfo.UseShellExecute = false;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        using Process process = new() { StartInfo = startInfo };
        try
        {
            process.Start();
        }
        catch (Win32Exception error)
        {
            throw new InvalidOperationException(diagnostic(SR.ShaderToolStartFailed(startInfo.FileName, error.Message)), error);
        }
        Task<string> errors = process.StandardError.ReadToEndAsync();
        string stdout = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        string stderr = errors.GetAwaiter().GetResult();
        if (process.ExitCode != 0)
        {
            throw new InvalidDataException(diagnostic((stderr + "\n" + stdout).Trim()));
        }
        return stdout;
    }
}
