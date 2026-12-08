using System.Text.Json;
using BuildingBlocks.Infrastructure.Serialization;
using BuildingBlocks.UnitTests.Identifiers;

namespace BuildingBlocks.UnitTests.Serialization;

public sealed class StronglyTypedIdJsonConverterFactoryTests
{
    private static readonly JsonSerializerOptions _options = new JsonSerializerOptions().AddStronglyTypedIdConverters();

    private static readonly Guid _knownGuid = Guid.Parse("0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b");

    [Fact]
    public void Factory_converts_a_strongly_typed_id() =>
        Assert.True(new StronglyTypedIdJsonConverterFactory().CanConvert(typeof(SampleId)));

    [Theory]
    [InlineData(typeof(Guid))]
    [InlineData(typeof(string))]
    [InlineData(typeof(SampleHolder))]
    public void Factory_does_not_convert_other_types(Type type) =>
        Assert.False(new StronglyTypedIdJsonConverterFactory().CanConvert(type));

    [Fact]
    public void Id_properties_serialize_as_bare_guid_strings_without_a_per_id_converter() =>
        Assert.Equal(
            """{"Id":"0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b","ParentId":null}""",
            JsonSerializer.Serialize(new SampleHolder(new SampleId(_knownGuid), null), _options));

    [Fact]
    public void Id_properties_round_trip_including_a_nullable_id()
    {
        var holder = new SampleHolder(new SampleId(_knownGuid), new SampleId(Guid.CreateVersion7()));

        Assert.Equal(holder, JsonSerializer.Deserialize<SampleHolder>(JsonSerializer.Serialize(holder, _options), _options));
    }

    [Fact]
    public void Non_guid_id_property_is_rejected() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleHolder>("""{"Id":"nope"}""", _options));

    [Fact]
    public void Adding_the_converters_twice_adds_the_factory_once() =>
        Assert.Single(new JsonSerializerOptions().AddStronglyTypedIdConverters().AddStronglyTypedIdConverters().Converters);

    private sealed record SampleHolder(SampleId Id, SampleId? ParentId);
}
