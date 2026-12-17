using System.Security.Cryptography;

namespace FinTrack.Infrastructure.Notifications;

public sealed class SubscriptionEncryption
{
    private const byte FormatVersion = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int HeaderSize = 1 + NonceSize + TagSize;
    private readonly byte[] key;

    public SubscriptionEncryption(ReadOnlySpan<byte> key)
    {
        if (key.Length != 32)
            throw new ArgumentException("Subscription encryption requires a 32-byte key.", nameof(key));

        this.key = key.ToArray();
    }

    public byte[] Encrypt(ReadOnlySpan<byte> value, ReadOnlySpan<byte> context)
    {
        var result = new byte[HeaderSize + value.Length];
        result[0] = FormatVersion;
        var nonce = result.AsSpan(1, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using var cipher = new AesGcm(key, TagSize);
        cipher.Encrypt(nonce, value, result.AsSpan(HeaderSize), result.AsSpan(1 + NonceSize, TagSize), context);
        return result;
    }

    public byte[] Decrypt(ReadOnlySpan<byte> value, ReadOnlySpan<byte> context)
    {
        if (value.Length < HeaderSize || value[0] != FormatVersion)
            throw new CryptographicException("Invalid subscription encryption format.");

        var result = new byte[value.Length - HeaderSize];
        using var cipher = new AesGcm(key, TagSize);
        cipher.Decrypt(value.Slice(1, NonceSize), value[HeaderSize..], value.Slice(1 + NonceSize, TagSize), result, context);
        return result;
    }
}
