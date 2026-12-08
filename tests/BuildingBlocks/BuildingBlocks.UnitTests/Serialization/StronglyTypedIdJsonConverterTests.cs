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
}
