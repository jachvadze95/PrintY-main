using System.Text.Json;
using System.Text.Json.Nodes;
using BuildingBlocks.Infrastructure.Serialization;

namespace Contracts.Tests;

/// <summary>
/// Backward-compatibility gate (ADR 0016, ADR 0018). Files in <c>tests/Contracts/Samples</c> are frozen once released:
/// new samples may be added, existing ones are never edited, renamed or deleted (the <c>frozen-samples</c> CI job
/// enforces this). Every sample must still deserialize with the current types, and serializing the result again must
/// keep every field of the sample with the same value, including explicit nulls.
/// </summary>
public sealed class FrozenSampleTests
{
    public static TheoryData<string> Samples() => [.. SampleFiles.All];

    public static TheoryData<string> EventsWithNullableProperties() =>
        [.. IntegrationEvents.All.Where(type => ContractTypes.NullablePropertiesOf(type).Count > 0).Select(type => type.FullName!)];

    [Fact]
    public void Samples_exist() => Assert.NotEmpty(Samples());

    [Theory]
    [MemberData(nameof(Samples))]
    public void Sample_still_reads_and_writes_with_the_current_types(string sample)
    {
        var json = SampleFiles.Read(sample);
        var type = IntegrationEvents.ByMessageType(SampleFiles.MessageTypeOf(sample));

        var message = JsonSerializer.Deserialize(json, type, IntegrationJson.Options);
        var written = JsonSerializer.SerializeToNode(message, type, IntegrationJson.Options);

        Assert.Equal([], JsonSubset.Differences(JsonNode.Parse(json), written));
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void Sample_file_names_follow_the_convention(string sample)
    {
        var match = SampleFiles.Parse(sample);

        Assert.True(match.Success, $"'{sample}' must be named v<N>/<MessageType>[.<variant>].json, variant in [a-z0-9-] (ADR 0018).");
        Assert.Equal(match.Groups["folder"].Value, match.Groups["version"].Value);
        Assert.Contains(match.Groups["messageType"].Value, IntegrationEvents.All.Select(IntegrationEvents.MessageTypeOf));
    }

    [Fact]
    public void Some_events_have_nullable_properties() => Assert.NotEmpty(EventsWithNullableProperties());

    [Theory]
    [MemberData(nameof(EventsWithNullableProperties))]
    public void Every_event_with_nullable_properties_has_a_nulls_sample(string eventName)
    {
        var messageType = IntegrationEvents.MessageTypeOf(IntegrationEvents.ByName(eventName))!;
        var sample = SampleFiles.PathOf(messageType, SampleFiles.NullsVariant);

        Assert.True(File.Exists(Path.Combine(SampleFiles.Root, sample)), $"Add tests/Contracts/Samples/{sample} with every nullable property set to null.");
    }

    [Theory]
    [MemberData(nameof(EventsWithNullableProperties))]
    public void A_nulls_sample_sets_every_nullable_property_to_null(string eventName)
    {
        var type = IntegrationEvents.ByName(eventName);
        var json = SampleFiles.Read(SampleFiles.PathOf(IntegrationEvents.MessageTypeOf(type)!, SampleFiles.NullsVariant));

        var message = JsonSerializer.Deserialize(json, type, IntegrationJson.Options)!;

        Assert.Empty(ContractTypes.NullablePropertiesWithAValue(message));
    }

    [Theory]
    [MemberData(nameof(EventsWithNullableProperties))]
    public void A_nulls_sample_writes_its_nulls_explicitly(string eventName)
    {
        var type = IntegrationEvents.ByName(eventName);
        var json = SampleFiles.Read(SampleFiles.PathOf(IntegrationEvents.MessageTypeOf(type)!, SampleFiles.NullsVariant));

        var written = JsonSerializer.SerializeToNode(JsonSerializer.Deserialize(json, type, IntegrationJson.Options), type, IntegrationJson.Options);

        Assert.Equal([], JsonSubset.Differences(written, JsonNode.Parse(json)));
    }
}
