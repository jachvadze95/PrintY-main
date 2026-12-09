using System.Text.Json;
using System.Text.Json.Serialization;

namespace BuildingBlocks.Infrastructure.Serialization;

/// <summary>
/// Keeps every instant on the integration wire in UTC (ADR 0018). Writes the value converted to UTC, in the same
/// ISO-8601 format System.Text.Json uses (<c>2026-12-08T12:00:00+00:00</c>). Reads any value with an explicit offset
/// (<c>Z</c> or <c>±hh:mm</c>) and returns the same instant with a zero offset. A value without an offset is rejected:
/// the default reader would take it as the consumer machine's local time.
/// </summary>
/// <remarks>Registered only in <see cref="IntegrationJson.Options"/>, never in the HTTP JSON options.</remarks>
internal sealed class UtcDateTimeOffsetJsonConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // The reader reports the kind of the parsed text: Utc for "Z", Local for "±hh:mm", Unspecified without an offset.
        if (reader.TokenType != JsonTokenType.String
            || !reader.TryGetDateTime(out var parsed)
            || !reader.TryGetDateTimeOffset(out var value))
        {
            throw new JsonException("Expected an ISO-8601 timestamp with an offset, e.g. \"2026-12-08T12:00:00+00:00\".");
        }

        return parsed.Kind == DateTimeKind.Unspecified
            ? throw new JsonException("A timestamp on the integration wire must carry an offset (\"Z\" or \"±hh:mm\") (ADR 0018).")
            : value.ToUniversalTime();
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.ToUniversalTime());
    }
}
