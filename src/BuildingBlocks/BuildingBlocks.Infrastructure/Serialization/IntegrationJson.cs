using System.Text.Json;
using System.Text.Json.Serialization;

namespace BuildingBlocks.Infrastructure.Serialization;

/// <summary>
/// The one wire format for events in <c>src/Contracts</c> (ADR 0016), used by both PrintX and PrintY:
/// camelCase names, enums as strings, ISO-8601 dates, nulls written, unknown fields ignored on read.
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
        };
        options.Converters.Add(new JsonStringEnumConverter());
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
