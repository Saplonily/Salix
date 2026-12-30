namespace Salix.Resource;

/// <summary>
/// Decoded image pixels in a layout ready to upload: rows run from the top row down, matching the Salix texture upload
/// convention, and every pixel is stored densely in <paramref name="Format"/>.
/// </summary>
/// <param name="Width">Pixel width.</param>
/// <param name="Height">Pixel height.</param>
/// <param name="Format">Element format of <paramref name="Pixels"/>.</param>
/// <param name="Pixels">Packed pixel bytes, top row first.</param>
public readonly record struct RawImageData(
    int Width,
    int Height,
    DataFormat Format,
    byte[] Pixels);
