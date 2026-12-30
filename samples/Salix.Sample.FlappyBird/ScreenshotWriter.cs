using System.Buffers.Binary;
using System.IO.Compression;

namespace Salix.Sample.FlappyBird;

/// <summary>Writes RGBA8 pixels as a PNG file for screenshots.</summary>
internal static class ScreenshotWriter
{
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];

    private static readonly uint[] CrcTable = BuildCrcTable();

    public static void WritePng(string path, int width, int height, ReadOnlySpan<byte> rgbaPixels)
    {
        using FileStream stream = File.Create(path);

        stream.Write(Signature);

        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0), width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;  // bit depth
        header[9] = 6;  // color type: RGBA
        header[10] = 0; // compression method
        header[11] = 0; // filter method
        header[12] = 0; // non-interlaced
        WriteChunk(stream, "IHDR", header);

        byte[] raw = new byte[height * (width * 4 + 1)];
        for (int y = 0; y < height; y++)
        {
            int destination = y * (width * 4 + 1);
            raw[destination] = 0; // filter: None
            rgbaPixels.Slice(y * width * 4, width * 4).CopyTo(raw.AsSpan(destination + 1));
        }

        using MemoryStream compressed = new();
        using (ZLibStream deflate = new(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            deflate.Write(raw);
        }

        WriteChunk(stream, "IDAT", compressed.ToArray());
        WriteChunk(stream, "IEND", []);
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(buffer, data.Length);
        stream.Write(buffer);

        byte[] typeBytes = new byte[4];
        for (int index = 0; index < 4; index++)
        {
            typeBytes[index] = (byte)type[index];
        }

        stream.Write(typeBytes);
        stream.Write(data);

        uint crc = ComputeCrc(typeBytes, data);
        BinaryPrimitives.WriteUInt32BigEndian(buffer, crc);
        stream.Write(buffer);
    }

    private static uint ComputeCrc(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFF_FFFFu;

        foreach (byte value in type)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        foreach (byte value in data)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFF_FFFFu;
    }

    private static uint[] BuildCrcTable()
    {
        uint[] table = new uint[256];

        for (uint index = 0; index < table.Length; index++)
        {
            uint value = index;

            for (var bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? 0xEDB8_8320u ^ (value >> 1) : value >> 1;
            }

            table[index] = value;
        }

        return table;
    }
}
