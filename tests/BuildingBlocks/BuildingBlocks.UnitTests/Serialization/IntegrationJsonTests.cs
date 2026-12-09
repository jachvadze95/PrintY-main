using System.Text.Json;
using System.Text.Json.Serialization;
using BuildingBlocks.Infrastructure.Serialization;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.UnitTests.Serialization;

/// <summary>The shared integration wire options (ADR 0016, ADR 0018).</summary>
public sealed class IntegrationJsonTests
{
    private static readonly DateTimeOffset _noonUtc = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Options_are_read_only() => Assert.True(IntegrationJson.Options.IsReadOnly);

    [Fact]
    public void Options_respect_nullable_annotations() => Assert.True(IntegrationJson.Options.RespectNullableAnnotations);

    [Fact]
    public void Options_register_a_DateTimeOffset_converter() =>
        Assert.Single(IntegrationJson.Options.Converters, converter => converter is JsonConverter<DateTimeOffset>);

    [Fact]
    public void Http_json_options_do_not_get_the_utc_converter()
    {
        using var provider = new ServiceCollection().AddStronglyTypedIdJson().BuildServiceProvider();

        var http = provider.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;

        Assert.DoesNotContain(http.Converters, converter => converter is JsonConverter<DateTimeOffset>);
    }

    [Fact]
    public void A_utc_instant_is_written_in_the_default_iso_format() =>
        Assert.Equal("\"2026-12-08T12:00:00+00:00\"", JsonSerializer.Serialize(_noonUtc, IntegrationJson.Options));

    [Fact]
    public void A_non_utc_offset_is_written_as_the_same_instant_in_utc() =>
        Assert.Equal(
            "\"2026-12-08T12:00:00+00:00\"",
            JsonSerializer.Serialize(new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.FromHours(4)), IntegrationJson.Options));

    [Fact]
    public void A_nullable_instant_is_written_in_utc() =>
        Assert.Equal(
            "\"2026-12-08T12:00:00+00:00\"",
            JsonSerializer.Serialize<DateTimeOffset?>(new DateTimeOffset(2026, 12, 8, 7, 0, 0, TimeSpan.FromHours(-5)), IntegrationJson.Options));

    [Theory]
    [InlineData("\"2026-12-08T12:00:00+00:00\"")]
    [InlineData("\"2026-12-08T12:00:00Z\"")]
    [InlineData("\"2026-12-08T16:00:00+04:00\"")]
    [InlineData("\"2026-12-08T07:00:00-05:00\"")]
    public void Any_explicit_offset_is_read_as_the_same_instant_in_utc(string json)
    {
        var value = JsonSerializer.Deserialize<DateTimeOffset>(json, IntegrationJson.Options);

        Assert.Equal(TimeSpan.Zero, value.Offset);
        Assert.Equal(_noonUtc, value);
    }

    [Fact]
    public void A_nullable_instant_reads_null() =>
        Assert.Null(JsonSerializer.Deserialize<DateTimeOffset?>("null", IntegrationJson.Options));

    [Theory]
    [InlineData("\"2026-12-08T12:00:00\"")]
    [InlineData("\"2026-12-08T12:00:00.1234567\"")]
    [InlineData("\"2026-12-08\"")]
    [InlineData("\"not a date\"")]
    [InlineData("1765195200")]
    public void A_value_that_is_not_a_timestamp_with_an_offset_is_rejected(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DateTimeOffset>(json, IntegrationJson.Options));

    [Fact]
    public void A_nullable_instant_without_an_offset_is_rejected() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DateTimeOffset?>("\"2026-12-08T12:00:00\"", IntegrationJson.Options));
}
