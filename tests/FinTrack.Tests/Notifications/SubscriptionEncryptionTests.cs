using System.Security.Cryptography;
using FinTrack.Infrastructure.Notifications;
using Xunit;

namespace FinTrack.Tests.Notifications;

public sealed class SubscriptionEncryptionTests
{
    [Fact]
    public void EncryptsWithDifferentNoncesAndAuthenticatesContext()
    {
        var encryption = new SubscriptionEncryption(RandomNumberGenerator.GetBytes(32));
        var first = encryption.Encrypt("dummy subscription"u8, "record:field"u8);
        var second = encryption.Encrypt("dummy subscription"u8, "record:field"u8);

        Assert.False(first.AsSpan().SequenceEqual(second));
        Assert.Equal("dummy subscription"u8.ToArray(), encryption.Decrypt(first, "record:field"u8));
        Assert.ThrowsAny<CryptographicException>(() => encryption.Decrypt(first, "other-record:field"u8));

        first[^1] ^= 1;
        Assert.ThrowsAny<CryptographicException>(() => encryption.Decrypt(first, "record:field"u8));
    }
}
