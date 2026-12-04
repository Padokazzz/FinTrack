using System.Buffers.Binary;
using System.IO.Compression;
using FinTrack.Infrastructure.Social;

namespace FinTrack.Tests.Social;

public sealed class AvatarImageTests
{
    [Fact]
    public void EncodesOnlyPngHeaderPixelsAndEndWithoutMetadata()
    {
        var pixels = new byte[AvatarImage.PixelBytes];
        pixels[0] = 125;
        pixels[1] = 50;
        pixels[3] = 255;
        var png = AvatarImage.Encode(Convert.ToBase64String(pixels));
        Assert.NotNull(png);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png[..8]);
        Assert.True(png.AsSpan(12, 4).SequenceEqual("IHDR"u8));
        Assert.Equal(AvatarImage.Size, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)));
        Assert.Equal(AvatarImage.Size, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));
        Assert.True(png.AsSpan(37, 4).SequenceEqual("IDAT"u8));
        var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(33, 4));
        using var compressed = new MemoryStream(png, 41, length);
        using var zlib = new ZLibStream(compressed, CompressionMode.Decompress);
        using var raw = new MemoryStream();
        zlib.CopyTo(raw);
        var decoded = raw.ToArray();
        Assert.Equal(AvatarImage.PixelBytes + AvatarImage.Size, decoded.Length);
        Assert.Equal(new byte[] { 0, 125, 50, 0, 255 }, decoded[..5]);
        Assert.True(png.AsSpan(49 + length, 4).SequenceEqual("IEND"u8));
        Assert.Equal(57 + length, png.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not an image")]
    public void RejectsMalformedOrIncompletePixels(string pixels) => Assert.Null(AvatarImage.Encode(pixels));
}
