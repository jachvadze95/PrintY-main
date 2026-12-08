using System.Text.Json;
using System.Text.Json.Serialization;
using BuildingBlocks.Domain.Identifiers;

namespace BuildingBlocks.Infrastructure.Serialization;

/// <summary>Serializes a strongly typed ID as its bare GUID string, e.g. <c>"0193a1b2-..."</c>.</summary>
public sealed class StronglyTypedIdJsonConverter<TId> : JsonConverter<TId>
    where TId : struct, IStronglyTypedId<TId>
{
    public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        TId.From(reader.GetGuid());

    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStringValue(value.Value);
    }
}
