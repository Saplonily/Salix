using System.Runtime.InteropServices;
using System.Text;
using Silk.NET.SPIRV;
using Silk.NET.SPIRV.Cross;

namespace Salix.Graphics.DirectX11;

/// <summary>
/// HLSL uses independent texture and sampler registers. Combining images and samplers for GLSL here would
/// discard their original SPIR-V bindings.
/// </summary>
internal static unsafe class SpirvTranspiler
{
    private static readonly Cross Cross = Cross.GetApi();

    public static string TranspileToHlsl(ReadOnlySpan<byte> spirv, ShaderStage stage, string entryPoint, ReadOnlySpan<VertexAttribute> vertexAttributes)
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
                result = Cross.ContextCreateCompiler(context, Backend.Hlsl, ir, CaptureMode.Copy, &compiler);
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

                Cross.CompilerOptionsSetUint(options, CompilerOption.HlslShaderModel, 50);
                Cross.CompilerOptionsSetBool(options, CompilerOption.FixupDepthConvention, 0);
                Cross.CompilerOptionsSetBool(options, CompilerOption.FlipVertexY, 0);
                Cross.CompilerOptionsSetBool(options, CompilerOption.EmitLineDirectives, 0);

                result = Cross.CompilerInstallCompilerOptions(compiler, options);
                ThrowIfFailed(context, result);

                if (stage == ShaderStage.Vertex)
                {
                    ApplyVertexAttributeRemap(context, compiler, vertexAttributes);
                }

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

    private static void ApplyVertexAttributeRemap(Context* context, Compiler* compiler, ReadOnlySpan<VertexAttribute> attributes)
    {
        if (attributes.IsEmpty)
        {
            return;
        }

        HlslVertexAttributeRemap[] remaps = new HlslVertexAttributeRemap[attributes.Length];
        byte[][] semanticBytes = new byte[attributes.Length][];

        for (int index = 0; index < attributes.Length; index++)
        {
            VertexAttribute attribute = attributes[index];
            semanticBytes[index] = Encoding.UTF8.GetBytes(attribute.SemanticName + attribute.SemanticIndex);
            remaps[index] = new HlslVertexAttributeRemap { Location = (uint)index };
        }

        fixed (HlslVertexAttributeRemap* remapPointer = remaps)
        {
            for (int index = 0; index < remaps.Length; index++)
            {
                fixed (byte* semantic = semanticBytes[index])
                {
                    remapPointer[index].Semantic = semantic;
                    Result result = Cross.CompilerHlslAddVertexAttributeRemap(compiler, &remapPointer[index], (UIntPtr)1);
                    ThrowIfFailed(context, result);
                }
            }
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
