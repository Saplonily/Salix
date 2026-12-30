using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace Salix.Tests.Graphics;

/// <summary>
/// Compiles HLSL test shaders to SPIR-V with dxc at test time. The graphics tests exercise the same
/// SPIR-V entry point as production code; dxc must be on PATH (the Vulkan SDK provides it).
/// </summary>
internal static class SpirvCompiler
{
    private static readonly ConcurrentDictionary<string, byte[]> Cache = new();

    public static byte[] Compile(string hlsl, ShaderStage stage)
    {
        string key = stage + ":" + hlsl;
        return Cache.GetOrAdd(key, _ => CompileUncached(hlsl, stage));
    }

    private static byte[] CompileUncached(string hlsl, ShaderStage stage)
    {
        string directory = Directory.CreateTempSubdirectory("salix-shader-").FullName;
        try
        {
            string sourcePath = Path.Combine(directory, "shader.hlsl");
            string outputPath = Path.Combine(directory, "shader.spv");
            File.WriteAllText(sourcePath, hlsl, Encoding.UTF8);

            string profile = stage == ShaderStage.Vertex ? "vs_6_0" : "ps_6_0";
            var startInfo = new ProcessStartInfo("dxc")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            startInfo.ArgumentList.Add("-T");
            startInfo.ArgumentList.Add(profile);
            startInfo.ArgumentList.Add("-E");
            startInfo.ArgumentList.Add("main");
            startInfo.ArgumentList.Add("-spirv");
            startInfo.ArgumentList.Add("-fvk-use-gl-layout");
            startInfo.ArgumentList.Add("-Zi");
            startInfo.ArgumentList.Add(sourcePath);
            startInfo.ArgumentList.Add("-Fo");
            startInfo.ArgumentList.Add(outputPath);

            using Process process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Failed to start dxc; it must be on PATH.");
            string stdout = process.StandardOutput.ReadToEnd();
            string stderr = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"dxc failed for a {stage} test shader: {(stderr + stdout).Trim()}");
            }

            return File.ReadAllBytes(outputPath);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
