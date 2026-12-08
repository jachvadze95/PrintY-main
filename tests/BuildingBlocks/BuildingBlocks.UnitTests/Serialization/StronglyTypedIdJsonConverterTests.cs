using System.Text.Json;
using BuildingBlocks.Infrastructure.Serialization;
using BuildingBlocks.UnitTests.Identifiers;

namespace BuildingBlocks.UnitTests.Serialization;

public sealed class StronglyTypedIdJsonConverterTests
{
    private static readonly JsonSerializerOptions _options = new()
    {
        Converters = { new StronglyTypedIdJsonConverter<SampleId>() },
    };

    private static readonly Guid _knownGuid = Guid.Parse("0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b");

    [Fact]
    public void Id_serializes_as_bare_guid_string() =>
        Assert.Equal("\"0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b\"", JsonSerializer.Serialize(new SampleId(_knownGuid), _options));

    [Fact]
    public void Id_deserializes_from_guid_string() =>
        Assert.Equal(new SampleId(_knownGuid), JsonSerializer.Deserialize<SampleId>("\"0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b\"", _options));

    [Fact]
    public void Non_guid_string_is_rejected() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleId>("\"nope\"", _options));

    [Fact]
    public void Number_is_rejected() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleId>("42", _options));

    [Fact]
    public void Empty_guid_is_rejected() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleId>("\"00000000-0000-0000-0000-000000000000\"", _options));

    [Theory]
    [InlineData("\"0193a1b2c3d47e5f8a9b0c1d2e3f4a5b\"")]
    [InlineData("\"{0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b}\"")]
    public void Guid_in_another_format_than_D_is_rejected(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SampleId>(json, _options));

    [Fact]
    public void Dictionary_key_serializes_as_bare_guid_string() =>
        Assert.Equal(
            """{"0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b":"gear"}""",
            JsonSerializer.Serialize(new Dictionary<SampleId, string> { [new SampleId(_knownGuid)] = "gear" }, _options));

    [Fact]
    public void Dictionary_keyed_by_id_round_trips()
    {
        var names = new Dictionary<SampleId, string>
        {
            [new SampleId(_knownGuid)] = "gear",
            [SampleId.New()] = "sprocket",
        };

        Assert.Equal(names, JsonSerializer.Deserialize<Dictionary<SampleId, string>>(JsonSerializer.Serialize(names, _options), _options));
    }

    [Theory]
    [InlineData("""{"nope":"gear"}""")]
    [InlineData("""{"00000000-0000-0000-0000-000000000000":"gear"}""")]
    [InlineData("""{"0193a1b2c3d47e5f8a9b0c1d2e3f4a5b":"gear"}""")]
    [InlineData("""{"0x93a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b":"gear"}""")]
    [InlineData("""{"+193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b":"gear"}""")]
    public void Invalid_dictionary_key_is_rejected(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Dictionary<SampleId, string>>(json, _options));
}
