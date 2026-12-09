using BuildingBlocks.Testing.Time;
using Fleet.Domain;
using Fleet.Domain.Organizations;

namespace Fleet.UnitTests.Organizations;

public sealed class OrganizationTests
{
    private static readonly DateTimeOffset _now = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly TestTimeProvider _clock = new(_now);

    [Fact]
    public void Creating_an_organization_trims_its_name_and_stamps_it_with_the_clock()
    {
        var result = Organization.Create("  Prusa Farm  ", _clock);

        Assert.True(result.IsSuccess);
        Assert.Equal("Prusa Farm", result.Value.Name);
        Assert.Equal(_now, result.Value.CreatedAt);
    }

    [Fact]
    public void A_new_organization_gets_a_version_7_id_from_the_clock()
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;

        Assert.Equal(7, organization.Id.Value.Version);
        Assert.NotEqual(Guid.Empty, organization.Id.Value);
    }

    [Fact]
    public void Two_organizations_may_share_a_name()
    {
        var first = Organization.Create("Prusa Farm", _clock).Value;
        var second = Organization.Create("Prusa Farm", _clock).Value;

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void A_name_of_the_maximum_length_after_trimming_is_accepted()
    {
        var name = " " + new string('a', Names.MaxLength) + " ";

        var result = Organization.Create(name, _clock);

        Assert.Equal(Names.MaxLength, result.Value.Name.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Creating_an_organization_without_a_name_fails(string? name)
    {
        var result = Organization.Create(name!, _clock);

        Assert.Equal(FleetErrors.OrganizationNameInvalid, result.Error);
    }

    [Fact]
    public void Creating_an_organization_with_a_name_over_the_maximum_length_fails()
    {
        var result = Organization.Create(new string('a', Names.MaxLength + 1), _clock);

        Assert.Equal(FleetErrors.OrganizationNameInvalid, result.Error);
    }
}
