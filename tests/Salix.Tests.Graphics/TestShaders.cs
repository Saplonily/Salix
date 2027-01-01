using System.Collections.Concurrent;
using System.Diagnostics;
using Salix.Resource;

namespace Salix.Tests.Graphics;

internal static class TestShaders
{
    private static readonly string Tool = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SalixAssetTool.txt")).TrimEnd();
    private static readonly ConcurrentDictionary<(ShaderSource Vertex, ShaderSource Fragment), Lazy<byte[]>> Packages = new();

    public static ShaderProgram Load(RenderingDevice device, ShaderSource vertex, ShaderSource fragment)
        => new ShaderProgramLoader(device).LoadFromBytes(Package(vertex, fragment));

    public static ReadOnlySpan<byte> Package(ShaderSource vertex, ShaderSource fragment)
        => Packages.GetOrAdd((vertex, fragment), static pair => new Lazy<byte[]>(() => Build(pair.Vertex, pair.Fragment))).Value;

    private static byte[] Build(ShaderSource vertex, ShaderSource fragment)
    {
        string directory = Directory.CreateTempSubdirectory("salix-shader-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "vertex.hlsl"), vertex.Hlsl);
            File.WriteAllText(Path.Combine(directory, "fragment.hlsl"), fragment.Hlsl);
            File.WriteAllText(Path.Combine(directory, "assets.salix.json"), $$"""
                { "version": 1, "resources": [
                  { "type": "shaderProgram", "key": "test",
                    "vertex": { "source": "vertex.hlsl", "entryPoint": "{{vertex.EntryPoint}}" },
                    "fragment": { "source": "fragment.hlsl", "entryPoint": "{{fragment.EntryPoint}}" } }
                ] }
                """);

            ProcessStartInfo command = new("dotnet")
            {
                ArgumentList = { Tool, "build", "assets.salix.json", "--output", "Content" },
                WorkingDirectory = directory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            using Process process = Process.Start(command) ?? throw new InvalidOperationException("Failed to start Salix.AssetPipeline.");
            Task<string> errors = process.StandardError.ReadToEndAsync();
            string stdout = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            string stderr = errors.GetAwaiter().GetResult();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"Salix.AssetPipeline failed to build a test shader: {(stderr + stdout).Trim()}");
            }

            return File.ReadAllBytes(Path.Combine(directory, "Content", "test.shader"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
