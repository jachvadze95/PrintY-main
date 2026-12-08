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
