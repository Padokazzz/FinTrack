using System.Text.Json;
using FinTrack.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;

namespace FinTrack.Tests.Messaging;

public sealed class MessageIntegrityTests
{
    [Fact]
    public void SignatureSurvivesJsonbNormalizationAndDetectsTampering()
    {
        var key = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["MessagingIntegrity:Key"] = key }).Build();
        var signer = new MessageIntegrity(config);
        var id = Guid.NewGuid();
        var signature = signer.SignMessage(id, "event.v1", "trace", """{"amount":42.50,"name":"Jo\u00E3o"}"""u8);

        Assert.True(MessageIntegrity.Matches(signature,
            signer.SignMessage(id, "event.v1", "trace", """{"name":"João","amount":42.5}"""u8)));
        Assert.False(MessageIntegrity.Matches(signature,
            signer.SignMessage(id, "event.v1", "trace", """{"name":"João","amount":420}"""u8)));
        Assert.False(MessageIntegrity.Matches(signature,
            signer.SignMessage(id, "other.v1", "trace", """{"name":"João","amount":42.5}"""u8)));
        Assert.False(MessageIntegrity.Matches(null, signature));
        Assert.Throws<JsonException>(() =>
            signer.SignMessage(id, "event.v1", "trace", """{"name":"João","amount":42.5}"""u8, Guid.NewGuid()));
        Assert.Throws<JsonException>(() =>
            signer.SignMessage(id, "event.v1", "trace", "[]"u8, Guid.NewGuid()));
    }
}
