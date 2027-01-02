using System.Text;
using StbImageWriteSharp;
using ImageWriteComponents = StbImageWriteSharp.ColorComponents;

namespace Salix.AssetPipeline;

/// <summary>One named rectangle placed on an atlas, plus its source pixels.</summary>
internal readonly record struct AtlasEntry(string Name, int Width, int Height, byte[] Rgba);

