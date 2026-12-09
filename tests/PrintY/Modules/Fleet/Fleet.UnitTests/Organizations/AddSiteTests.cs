using BuildingBlocks.Testing.Time;
using Fleet.Domain;
using Fleet.Domain.Organizations;

namespace Fleet.UnitTests.Organizations;

public sealed class AddSiteTests
{
    private static readonly DateTimeOffset _now = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly TestTimeProvider _clock = new(_now);

    [Fact]
    public void Adding_a_site_trims_its_name_and_belongs_to_the_organization()
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;

        var site = organization.AddSite("  Hall A  ", _clock).Value;

        Assert.Equal("Hall A", site.Name);
        Assert.Equal(organization.Id, site.OrganizationId);
        Assert.Equal(_now, site.CreatedAt);
        Assert.Equal(7, site.Id.Value.Version);
        Assert.Equal([site], organization.Sites);
    }

    [Fact]
    public void Adding_a_site_with_a_duplicate_name_fails()
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;
        organization.AddSite("Hall A", _clock);

        var result = organization.AddSite("Hall A", _clock);

        Assert.Equal(FleetErrors.SiteNameTaken, result.Error);
        Assert.Single(organization.Sites);
    }

    [Fact]
    public void Adding_a_site_whose_name_differs_only_in_case_and_spaces_fails()
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;
        organization.AddSite("Hall A", _clock);

        var result = organization.AddSite("  hALL a ", _clock);

        Assert.Equal(FleetErrors.SiteNameTaken, result.Error);
    }

    [Fact]
    public void Two_organizations_may_have_sites_with_the_same_name()
    {
        var first = Organization.Create("Prusa Farm", _clock).Value;
        var second = Organization.Create("Bambu Farm", _clock).Value;
        first.AddSite("Hall A", _clock);

        var result = second.AddSite("Hall A", _clock);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void A_site_name_of_the_maximum_length_is_accepted()
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;

        var result = organization.AddSite(new string('a', Names.MaxLength), _clock);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Adding_a_site_without_a_name_fails(string? name)
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;

        var result = organization.AddSite(name!, _clock);

        Assert.Equal(FleetErrors.SiteNameInvalid, result.Error);
        Assert.Empty(organization.Sites);
    }

    [Fact]
    public void Adding_a_site_with_a_name_over_the_maximum_length_fails()
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;

        var result = organization.AddSite(new string('a', Names.MaxLength + 1), _clock);

        Assert.Equal(FleetErrors.SiteNameInvalid, result.Error);
    }
}
