using System.Text.Json;
using System.Text.Json.Nodes;
using BuildingBlocks.Infrastructure.Serialization;
using Contracts.PrintOrders.V1;

namespace Contracts.Tests.PrintOrders.V1;

/// <summary>
/// The reader and writer rules of ADR 0018 on the V1 events: explicit nulls only where the contract allows them,
/// instants in UTC, timestamps always with an offset, optional fields may be left out.
/// </summary>
public sealed class WireHardeningTests
{
    private static readonly DateTimeOffset _noonUtc = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    public static TheoryData<string> Events => IntegrationEvents.Names();

    [Theory]
    [InlineData(PrintOrderCancelRequested.MessageType, "reason")]
    [InlineData(PrintOrderSubmitted.MessageType, "customerSubject")]
    [InlineData(PrintOrderSubmitted.MessageType, "items")]
    [InlineData(PrintOrderSubmitted.MessageType, "items/0/modelFile")]
    [InlineData(PrintOrderSubmitted.MessageType, "items/0/modelFile/sha256")]
    [InlineData(PrintOrderSubmitted.MessageType, "items/0/modelFile/downloadUrl")]
    public void A_null_in_a_non_nullable_field_fails_to_deserialize(string messageType, string path)
    {
        var json = CanonicalJson(messageType);
        SetNull(json, path);

        Assert.Throws<JsonException>(() => json.Deserialize(IntegrationEvents.ByMessageType(messageType), IntegrationJson.Options));
    }

    [Fact]
    public void Writing_null_into_a_non_nullable_field_fails() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Serialize(CanonicalEvents.CancelRequested with { Reason = null! }, IntegrationJson.Options));

    [Fact]
    public void Non_utc_offsets_are_written_as_utc()
    {
        var plusFour = TimeSpan.FromHours(4);
        var accepted = CanonicalEvents.Accepted with
        {
            OccurredAt = _noonUtc.ToOffset(plusFour),
            EstimatedCompletion = _noonUtc.AddDays(2).ToOffset(plusFour),
        };

        var json = JsonSerializer.SerializeToElement(accepted, IntegrationJson.Options);

        Assert.Equal("2026-12-08T12:00:00+00:00", json.GetProperty("occurredAt").GetString());
        Assert.Equal("2026-12-10T12:00:00+00:00", json.GetProperty("estimatedCompletion").GetString());
    }

    [Theory]
    [InlineData("2026-12-08T16:00:00+04:00")]
    [InlineData("2026-12-08T12:00:00Z")]
    public void Readers_convert_offsets_to_utc(string timestamp)
    {
        var json = CanonicalJson(PrintOrderAccepted.MessageType);
        json["occurredAt"] = timestamp;
        json["estimatedCompletion"] = timestamp;

        var accepted = json.Deserialize<PrintOrderAccepted>(IntegrationJson.Options)!;

        Assert.Equal((_noonUtc, TimeSpan.Zero), (accepted.OccurredAt, accepted.OccurredAt.Offset));
        Assert.Equal((_noonUtc, TimeSpan.Zero), (accepted.EstimatedCompletion!.Value, accepted.EstimatedCompletion.Value.Offset));
    }

    [Theory]
    [InlineData("occurredAt")]
    [InlineData("estimatedCompletion")]
    public void A_timestamp_without_offset_fails_to_deserialize(string property)
    {
        var json = CanonicalJson(PrintOrderAccepted.MessageType);
        json[property] = "2026-12-08T12:00:00";

        Assert.Throws<JsonException>(() => json.Deserialize<PrintOrderAccepted>(IntegrationJson.Options));
    }

    [Theory]
    [MemberData(nameof(Events))]
    public void Optional_fields_may_be_omitted(string eventName)
    {
        var type = IntegrationEvents.ByName(eventName);
        var json = CanonicalJson(IntegrationEvents.MessageTypeOf(type)!);
        var requiredOnly = RemoveOptionalFields(json.DeepClone(), type);

        var message = requiredOnly.Deserialize(type, IntegrationJson.Options);

        Assert.Equal([], JsonSubset.Differences(requiredOnly, JsonSerializer.SerializeToNode(message, type, IntegrationJson.Options)));
    }

    private static JsonObject CanonicalJson(string messageType)
    {
        var message = CanonicalEvents.All.Single(e => IntegrationEvents.MessageTypeOf(e.GetType()) == messageType);
        return JsonSerializer.SerializeToNode(message, message.GetType(), IntegrationJson.Options)!.AsObject();
    }

    /// <summary>Sets the value at a slash-separated path of property names and array indexes to null.</summary>
    private static void SetNull(JsonNode root, string path)
    {
        var segments = path.Split('/');
        var parent = segments[..^1].Aggregate(root, (node, segment) => int.TryParse(segment, out var index) ? node[index]! : node[segment]!);
        parent.AsObject()[segments[^1]] = null;
    }

    /// <summary>
    /// Removes every property that is not <c>required</c> on its type, at every level, using the serializer's own
    /// contract metadata.
    /// </summary>
    private static JsonObject RemoveOptionalFields(JsonNode node, Type type)
    {
        var properties = IntegrationJson.Options.GetTypeInfo(type).Properties.ToDictionary(p => p.Name, StringComparer.Ordinal);
        var json = node.AsObject();
        foreach (var name in json.Select(p => p.Key).ToList())
        {
            var property = properties[name];
            var nestedType = property.IsRequired ? ContractTypes.ContractTypeOf(property.PropertyType) : null;
            if (!property.IsRequired)
            {
                json.Remove(name);
            }
            else if (nestedType is not null && json[name] is JsonArray items)
            {
                items.ToList().ForEach(item => RemoveOptionalFields(item!, nestedType));
            }
            else if (nestedType is not null)
            {
                RemoveOptionalFields(json[name]!, nestedType);
            }
        }

        return json;
    }
}
