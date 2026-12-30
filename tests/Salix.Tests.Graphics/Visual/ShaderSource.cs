namespace Salix.Tests.Graphics;

/// <summary>HLSL source of one shader stage; compiled to SPIR-V by <see cref="SpirvCompiler"/> at test time.</summary>
internal readonly record struct ShaderSource(string Hlsl);

