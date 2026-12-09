using BuildingBlocks.Testing.Time;
using Fleet.Domain;
using Fleet.Domain.Organizations;

namespace Fleet.UnitTests.Organizations;

/// <summary>Site names are compared in Unicode NFC, ignoring case, so one name typed two ways is still one name.</summary>
public sealed class SiteNameNormalizationTests
{
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void A_name_typed_with_a_combining_accent_equals_its_precomposed_form()
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;
        organization.AddSite("Café", _clock);

        var result = organization.AddSite("Café", _clock);

        Assert.Equal(FleetErrors.SiteNameTaken, result.Error);
    }

    [Fact]
    public void A_site_name_is_stored_in_NFC()
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;

        var site = organization.AddSite("Café", _clock).Value;

        Assert.Equal("Café", site.Name);
    }

    [Fact]
    public void A_Georgian_name_in_Mtavruli_capitals_equals_it_in_Mkhedruli()
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;
        organization.AddSite("თბილისი", _clock);

        var result = organization.AddSite("ᲗᲑᲘᲚᲘᲡᲘ", _clock);

        Assert.Equal(FleetErrors.SiteNameTaken, result.Error);
    }

    [Fact]
    public void A_name_that_is_not_valid_Unicode_is_invalid()
    {
        var organization = Organization.Create("Prusa Farm", _clock).Value;

        var result = organization.AddSite("Hall \uD800", _clock);

        Assert.Equal(FleetErrors.SiteNameInvalid, result.Error);
    }
}
