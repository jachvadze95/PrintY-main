using BuildingBlocks.Testing.Time;
using Fleet.Application.Organizations;
using Fleet.Domain.Organizations;

namespace Fleet.UnitTests.Organizations;

public sealed class OrganizationResponseTests
{
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Sites_are_ordered_by_name_ordinally_whatever_the_order_they_were_added_in()
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;
        organization.AddSite("hall b", _clock);
        organization.AddSite("Hall C", _clock);
        organization.AddSite("Hall A", _clock);

        var response = OrganizationResponse.From(organization);

        Assert.Equal(["Hall A", "Hall C", "hall b"], response.Sites.Select(s => s.Name));
    }
}
