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

    public static ShaderCode Vertex(string hlsl) => Compile(hlsl, "vs_6_0");
    public static ShaderCode Fragment(string hlsl) => Compile(hlsl, "ps_6_0");

    private static ShaderCode Compile(string hlsl, string profile)
        => ShaderCode.FromSpirv(Cache.GetOrAdd(profile + ":" + hlsl, _ => CompileUncached(hlsl, profile)));

    private static byte[] CompileUncached(string hlsl, string profile)
    {
        string directory = Directory.CreateTempSubdirectory("salix-shader-").FullName;
        try
        {
            string sourcePath = Path.Combine(directory, "shader.hlsl");
            string outputPath = Path.Combine(directory, "shader.spv");
            File.WriteAllText(sourcePath, hlsl, Encoding.UTF8);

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
                throw new InvalidOperationException($"dxc failed for a {profile} test shader: {(stderr + stdout).Trim()}");
            }

            return File.ReadAllBytes(outputPath);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
