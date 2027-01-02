using System.Buffers;

namespace Salix.Rendering;

internal readonly record struct MaterialSnapshot(int DataOffset, int TextureOffset);

internal sealed class MaterialSnapshots
{
    private readonly Dictionary<CanvasParameters, (long Version, MaterialSnapshot Snapshot)> _latest = [];
    private readonly ArrayBufferWriter<byte> _data = new();
    private readonly ArrayBufferWriter<Texture2D> _textures = new();

    internal MaterialSnapshot Capture(CanvasParameters parameters, RenderTarget target)
    {
        CanvasParameterLayout layout = parameters.Shader.Layout;
        if (!layout.HasParameters) return default;
        int count = layout.Textures.Length;
        for (int i = 0; i < count; i++)
        {
            Texture2D texture = parameters.GetTexture(i);
            ObjectDisposedException.ThrowIf(texture.IsDisposed, texture);
            if (target.ContainsAttachment(texture))
            {
                throw new ArgumentException(SR.CannotSampleCurrentTarget, nameof(parameters));
            }
        }
        if (_latest.TryGetValue(parameters, out var last) && last.Version == parameters.Version)
        {
            return last.Snapshot;
        }

        // Keep offsets, not slices: later captures can grow either backing array.
        MaterialSnapshot snapshot = new(_data.WrittenCount, _textures.WrittenCount);
        if (count != 0)
        {
            Span<Texture2D> destination = _textures.GetSpan(count);
            for (int i = 0; i < count; i++) destination[i] = parameters.GetTexture(i);
            _textures.Advance(count);
        }
        if (parameters.Data.Length != 0) _data.Write(parameters.Data);
        _latest[parameters] = (parameters.Version, snapshot);
        return snapshot;
    }

    internal ReadOnlySpan<byte> Data(MaterialSnapshot snapshot, int size)
        => _data.WrittenSpan.Slice(snapshot.DataOffset, size);

    internal ReadOnlyMemory<Texture2D> Textures(MaterialSnapshot snapshot, int count)
        => _textures.WrittenMemory.Slice(snapshot.TextureOffset, count);

    internal void Clear()
    {
        _latest.Clear();
        _data.ResetWrittenCount();
        _textures.Clear();
    }
}
