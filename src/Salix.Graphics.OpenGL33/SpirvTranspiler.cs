using System.Runtime.InteropServices;
using Silk.NET.SPIRV;
using Silk.NET.SPIRV.Cross;

namespace Salix.Graphics.OpenGL33;

/// <summary>
/// Transpiles a SPIR-V module to GLSL 330 through SPIRV-Cross. Depth fixup and Y flipping stay disabled here:
/// the backend applies both itself in <see cref="OpenGL33RenderingDeviceBackend.PostProcessVertexShaderSource"/>,
/// so the clip-space conventions have a single owner.
/// </summary>
internal static unsafe class SpirvTranspiler
{
    private static readonly Cross Cross = Cross.GetApi();

    public static string TranspileToGlsl(ReadOnlySpan<byte> spirv, ShaderStage stage, string entryPoint,
        out (string Name, int TextureSlot, int SamplerSlot)[] samplers)
    {
        if (spirv.Length % 4 != 0)
        {
            throw new SalixBackendException(SR.SpirvTranspilationFailed("The SPIR-V module length is not a multiple of 4 bytes."));
        }

        Context* context = null;
        Result result = Cross.ContextCreate(&context);
        if (result != Result.Success)
        {
            throw new SalixBackendException(SR.SpirvTranspilationFailed(result.ToString()));
        }

        try
        {
            fixed (byte* bytes = spirv)
            {
                ParsedIr* ir = null;
                result = Cross.ContextParseSpirv(context, (uint*)bytes, (UIntPtr)(spirv.Length / 4), &ir);
                ThrowIfFailed(context, result);

                Compiler* compiler = null;
                result = Cross.ContextCreateCompiler(context, Backend.Glsl, ir, CaptureMode.Copy, &compiler);
                ThrowIfFailed(context, result);

                ExecutionModel expectedModel = stage == ShaderStage.Vertex ? ExecutionModel.Vertex : ExecutionModel.Fragment;
                if (!HasEntryPoint(compiler, entryPoint, expectedModel))
                {
                    throw new SalixBackendException(SR.SpirvEntryPointNotFound(entryPoint, stage));
                }

                result = Cross.CompilerSetEntryPoint(compiler, entryPoint, expectedModel);
                ThrowIfFailed(context, result);

                CompilerOptions* options = null;
                result = Cross.CompilerCreateCompilerOptions(compiler, &options);
                ThrowIfFailed(context, result);

                Cross.CompilerOptionsSetUint(options, CompilerOption.GlslVersion, 330);
                Cross.CompilerOptionsSetBool(options, CompilerOption.FixupDepthConvention, 0);
                Cross.CompilerOptionsSetBool(options, CompilerOption.FlipVertexY, 0);
                Cross.CompilerOptionsSetBool(options, CompilerOption.EmitLineDirectives, 0);
                // Separate shader objects make SPIRV-Cross emit explicit locations for stage varyings, which is
                // how the vertex output and fragment input of independently compiled stages link together.
                Cross.CompilerOptionsSetBool(options, CompilerOption.GlslSeparateShaderObjects, 1);

                result = Cross.CompilerInstallCompilerOptions(compiler, options);
                ThrowIfFailed(context, result);

                samplers = CombineSamplers(context, compiler);

                byte* source = null;
                result = Cross.CompilerCompile(compiler, &source);
                ThrowIfFailed(context, result);

                return Marshal.PtrToStringAnsi((nint)source) ?? string.Empty;
            }
        }
        finally
        {
            Cross.ContextDestroy(context);
        }
    }

    private static (string Name, int TextureSlot, int SamplerSlot)[] CombineSamplers(Context* context, Compiler* compiler)
    {
        // GLSL 330 combines texture and sampler registers. Preserve both original slots across linking.
        Resources* resources;
        ReflectedResource* sampled;
        CombinedImageSampler* pairs;
        nuint sampledCount, pairCount;
        ThrowIfFailed(context, Cross.CompilerCreateShaderResources(compiler, &resources));
        ThrowIfFailed(context, Cross.ResourcesGetResourceListForType(resources, ResourceType.SampledImage, &sampled, &sampledCount));
        ThrowIfFailed(context, Cross.CompilerBuildCombinedImageSamplers(compiler));
        ThrowIfFailed(context, Cross.CompilerGetCombinedImageSamplers(compiler, &pairs, &pairCount));

        var samplers = new (string, int, int)[sampledCount + pairCount];
        for (int i = 0; i < (int)sampledCount; i++)
        {
            uint id = sampled[i].Id;
            samplers[i] = Bind(id, id, id);
        }
        for (int i = 0; i < (int)pairCount; i++)
        {
            CombinedImageSampler pair = pairs[i];
            samplers[(int)sampledCount + i] = Bind(pair.CombinedId, pair.ImageId, pair.SamplerId);
        }
        return samplers;

        (string, int, int) Bind(uint id, uint imageId, uint samplerId)
        {
            int texture = (int)Cross.CompilerGetDecoration(compiler, imageId, Decoration.Binding);
            int sampler = (int)Cross.CompilerGetDecoration(compiler, samplerId, Decoration.Binding);
            string name = $"salix_InternalTexture{texture}Sampler{sampler}";
            Cross.CompilerSetName(compiler, id, name);
            return (name, texture, sampler);
        }
    }

    private static bool HasEntryPoint(Compiler* compiler, string entryPoint, ExecutionModel expectedModel)
    {
        EntryPoint* entryPoints = null;
        UIntPtr count = UIntPtr.Zero;
        Result result = Cross.CompilerGetEntryPoints(compiler, &entryPoints, &count);
        if (result != Result.Success)
        {
            return false;
        }

        for (int index = 0; index < (int)count; index++)
        {
            EntryPoint candidate = entryPoints[index];
            string name = Marshal.PtrToStringAnsi((nint)candidate.Name) ?? string.Empty;
            if (candidate.ExecutionModel == expectedModel && name == entryPoint)
            {
                return true;
            }
        }

        return false;
    }

    private static void ThrowIfFailed(Context* context, Result result)
    {
        if (result != Result.Success)
        {
            throw new SalixBackendException(SR.SpirvTranspilationFailed($"{result}: {Cross.ContextGetLastErrorStringS(context)}"));
        }
    }
}
