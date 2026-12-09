using System.Text.Json;
using System.Text.Json.Serialization;

namespace BuildingBlocks.Infrastructure.Serialization;

/// <summary>
/// The one wire format for events in <c>src/Contracts</c> (ADR 0016, ADR 0018), used by both PrintX and PrintY:
/// camelCase names, enums as strings, ISO-8601 dates in UTC, nulls written, unknown fields ignored on read.
/// An explicit <c>null</c> in a non-nullable property is rejected on read and refused on write; a timestamp without
/// an offset is rejected on read.
/// </summary>
public static class IntegrationJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
            RespectNullableAnnotations = true,
        };
        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new UtcDateTimeOffsetJsonConverter());
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
