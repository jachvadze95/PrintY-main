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
