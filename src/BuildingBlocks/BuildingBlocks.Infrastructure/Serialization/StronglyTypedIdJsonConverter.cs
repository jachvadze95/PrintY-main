using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuildingBlocks.Domain.Identifiers;

namespace BuildingBlocks.Infrastructure.Serialization;

/// <summary>
/// Serializes a strongly typed ID as its bare GUID string, e.g. <c>"0193a1b2-..."</c>, both as a value and as a
/// dictionary key (<c>Dictionary&lt;PrinterId, T&gt;</c> is a JSON object keyed by GUID strings).
/// </summary>
/// <remarks>
/// Reading follows the edge rule of <see cref="IStronglyTypedId{TSelf}"/>: a non-empty GUID in the <c>"D"</c> format.
/// Anything else throws <see cref="JsonException"/>, which Minimal API answers with 400.
/// </remarks>
public sealed class StronglyTypedIdJsonConverter<TId> : JsonConverter<TId>
    where TId : struct, IStronglyTypedId<TId>
{
    private const int GuidLength = 36;

    public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // GetGuid accepts only the "D" format, the same as route and query parsing.
        var value = reader.GetGuid();
        return value == Guid.Empty
            ? throw new JsonException($"A {typeof(TId).Name} cannot be the empty GUID.")
            : TId.From(value);
    }

    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.Value);
    }

    public override TId ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var key = reader.GetString();
        return IStronglyTypedId<TId>.TryParse(key, CultureInfo.InvariantCulture, out var id)
            ? id
            : throw new JsonException($"Dictionary key '{key}' is not a {typeof(TId).Name}: expected a non-empty GUID in the \"D\" format.");
    }

    public override void WriteAsPropertyName(Utf8JsonWriter writer, TId value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        Span<char> key = stackalloc char[GuidLength];
        value.Value.TryFormat(key, out var written, "D");
        writer.WritePropertyName(key[..written]);
    }
}
