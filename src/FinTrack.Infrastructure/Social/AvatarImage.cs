using System.Buffers.Binary;
using System.IO.Compression;

namespace FinTrack.Infrastructure.Social;

public static class AvatarImage
{
    public const int Size = 192;
    public const int PixelBytes = Size * Size * 4;
    public const int Base64Length = (PixelBytes + 2) / 3 * 4;

    public const int CoverWidth = 600;
    public const int CoverHeight = 200;
    public const int CoverBase64Length = (CoverWidth * CoverHeight * 4 + 2) / 3 * 4;

    public static byte[]? Encode(string pixels) => EncodePixels(pixels, Size, Size);
    public static byte[]? EncodeCover(string pixels) => EncodePixels(pixels, CoverWidth, CoverHeight);

    private static byte[]? EncodePixels(string pixels, int width, int height)
    {
        var pixelBytes = width * height * 4;
        if (pixels.Length != (pixelBytes + 2) / 3 * 4)
            return null;
        var rgba = new byte[pixelBytes];
        if (!Convert.TryFromBase64String(pixels, rgba, out var decoded) || decoded != pixelBytes)
            return null;

        using var png = new MemoryStream();
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        Span<byte> header = stackalloc byte[13];
        header.Clear();
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8;
        header[9] = 6;
        WriteChunk(png, "IHDR"u8, header);

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            for (var row = 0; row < height; row++)
            {
                zlib.WriteByte(0);
                zlib.Write(rgba.AsSpan(row * width * 4, width * 4));
            }
        }
        WriteChunk(png, "IDAT"u8, compressed.ToArray());
        WriteChunk(png, "IEND"u8, []);
        return png.ToArray();
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> field = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(field, data.Length);
        output.Write(field);
        output.Write(type);
        output.Write(data);
        var crc = UpdateCrc(UpdateCrc(uint.MaxValue, type), data);
        BinaryPrimitives.WriteUInt32BigEndian(field, ~crc);
        output.Write(field);
    }

    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xedb88320u);
        }
        return crc;
    }
}
