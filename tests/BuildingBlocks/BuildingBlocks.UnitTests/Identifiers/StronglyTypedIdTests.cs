using BuildingBlocks.Domain.Identifiers;

namespace BuildingBlocks.UnitTests.Identifiers;

public sealed class StronglyTypedIdTests
{
    [Fact]
    public void New_creates_a_version_7_guid() =>
        Assert.Equal(7, SampleId.New().Value.Version);

    [Fact]
    public void New_creates_distinct_ids() =>
        Assert.NotEqual(SampleId.New(), SampleId.New());

    [Fact]
    public void New_with_time_provider_encodes_its_time()
    {
        var now = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

        var id = StronglyTypedId.New<SampleId>(new FixedTimeProvider(now));

        var expectedPrefix = now.ToUnixTimeMilliseconds().ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
        Assert.StartsWith(expectedPrefix, id.Value.ToString("N"), StringComparison.Ordinal);
    }

    [Fact]
    public void Ids_with_the_same_guid_are_equal()
    {
        var guid = Guid.CreateVersion7();

        Assert.Equal(SampleId.From(guid), new SampleId(guid));
    }

    [Fact]
    public void Parse_reads_a_guid_string()
    {
        var guid = Guid.CreateVersion7();

        Assert.Equal(SampleId.From(guid), Parse<SampleId>(guid.ToString()));
    }

    [Fact]
    public void Parse_rejects_a_non_guid_string() =>
        Assert.Throws<FormatException>(() => Parse<SampleId>("nope"));

    [Fact]
    public void TryParse_reads_a_guid_string()
    {
        var guid = Guid.CreateVersion7();

        Assert.True(TryParse<SampleId>(guid.ToString(), out var id));
        Assert.Equal(SampleId.From(guid), id);
    }

    [Fact]
    public void TryParse_reads_an_upper_case_guid_string()
    {
        Assert.True(TryParse<SampleId>("0193A1B2-C3D4-7E5F-8A9B-0C1D2E3F4A5B", out var id));
        Assert.Equal(SampleId.From(Guid.Parse("0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")), id);
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_fails_for_anything_but_a_guid(string? value)
    {
        Assert.False(TryParse<SampleId>(value, out var id));
        Assert.Equal(default, id);
    }

    [Fact]
    public void TryParse_rejects_the_empty_guid()
    {
        Assert.False(TryParse<SampleId>("00000000-0000-0000-0000-000000000000", out var id));
        Assert.Equal(default, id);
    }

    [Theory]
    [InlineData("0193a1b2c3d47e5f8a9b0c1d2e3f4a5b")]
    [InlineData("{0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b}")]
    [InlineData("(0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b)")]
    [InlineData("{0x0193a1b2,0xc3d4,0x7e5f,{0x8a,0x9b,0x0c,0x1d,0x2e,0x3f,0x4a,0x5b}}")]
    [InlineData(" 0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    [InlineData("0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b ")]
    [InlineData("0x93a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    [InlineData("+193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    [InlineData("0193a1b2-0xd4-7e5f-8a9b-0c1d2e3f4a5b")]
    [InlineData("0193a1b2-c3d4-7e5f-+a9b-0c1d2e3f4a5b")]
    [InlineData("0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5g")]
    [InlineData("0193a1b2_c3d4-7e5f-8a9b-0c1d2e3f4a5b")]
    public void TryParse_accepts_only_the_D_format(string value)
    {
        Assert.False(TryParse<SampleId>(value, out var id));
        Assert.Equal(default, id);
    }

    [Fact]
    public void Parse_rejects_the_empty_guid() =>
        Assert.Throws<FormatException>(() => Parse<SampleId>("00000000-0000-0000-0000-000000000000"));

    [Fact]
    public void Parse_rejects_another_guid_format() =>
        Assert.Throws<FormatException>(() => Parse<SampleId>("0193a1b2c3d47e5f8a9b0c1d2e3f4a5b"));

    [Fact]
    public void Minimal_api_binding_method_rejects_the_empty_guid() =>
        Assert.False(IStronglyTypedId<SampleId>.TryParse(Guid.Empty.ToString(), null, out _));

    [Fact]
    public void IsIdType_is_true_for_a_strongly_typed_id() =>
        Assert.True(StronglyTypedId.IsIdType(typeof(SampleId)));

    [Theory]
    [InlineData(typeof(Guid))]
    [InlineData(typeof(string))]
    [InlineData(typeof(SampleId?))]
    [InlineData(typeof(IStronglyTypedId<SampleId>))]
    public void IsIdType_is_false_for_other_types(Type type) =>
        Assert.False(StronglyTypedId.IsIdType(type));

    private static T Parse<T>(string value)
        where T : IParsable<T> =>
        T.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    private static bool TryParse<T>(string? value, out T? result)
        where T : IParsable<T> =>
        T.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out result);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

public readonly record struct SampleId(Guid Value) : IStronglyTypedId<SampleId>
{
    public static SampleId From(Guid value) => new(value);

    public static SampleId New() => StronglyTypedId.New<SampleId>();
}
