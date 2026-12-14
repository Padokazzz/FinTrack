using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace FinTrack.Infrastructure.Messaging;

public sealed class MessageIntegrity
{
    public const string Header = "x-fintrack-signature-v1";
    private readonly byte[]? key;

    public MessageIntegrity(IConfiguration configuration)
    {
        var configured = configuration["MessagingIntegrity:Key"];
        if (string.IsNullOrWhiteSpace(configured))
            return;

        key = Convert.FromBase64String(configured);
        if (key.Length != 32)
            throw new InvalidOperationException("MessagingIntegrity:Key must be a base64-encoded 32-byte key.");
    }

    public bool Enabled => key is not null;

    public byte[] SignMessage(Guid id, string type, string correlation, ReadOnlySpan<byte> payload, Guid? owner = null)
    {
        using var document = JsonDocument.Parse(payload.ToArray());
        if (owner is { } expected && (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("userId", out var rawOwner)
            || rawOwner.ValueKind != JsonValueKind.String || !rawOwner.TryGetGuid(out var idByPayload) || idByPayload != expected))
            throw new JsonException("The event owner does not match the stored owner.");

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
            WriteCanonical(writer, document.RootElement);
        return Sign("message-v1", stream.ToArray(), id.ToString("D"), type, correlation);
    }

    public byte[] Sign(string purpose, ReadOnlySpan<byte> content, params string[] fields)
    {
        using var hash = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256,
            key ?? throw new InvalidOperationException("Configure MessagingIntegrity:Key before enabling messaging."));
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(new[] { purpose }.Concat(fields)));
        hash.AppendData(content);
        return hash.GetHashAndReset();
    }

    public static bool Matches(byte[]? stored, byte[] expected) =>
        stored is { Length: 32 } && CryptographicOperations.FixedTimeEquals(stored, expected);

    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().OrderBy(property => property.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    WriteCanonical(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    WriteCanonical(writer, item);
                writer.WriteEndArray();
                break;
            case JsonValueKind.Number:
                writer.WriteRawValue(element.GetDecimal().ToString("G29", CultureInfo.InvariantCulture));
                break;
            case JsonValueKind.String:
                writer.WriteStringValue(element.GetString());
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }
}
