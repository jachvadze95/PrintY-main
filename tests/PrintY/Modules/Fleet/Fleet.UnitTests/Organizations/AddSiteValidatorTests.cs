using Fleet.Application.Features.Organizations.AddSite;
using Fleet.Contracts;
using Fleet.Domain;

namespace Fleet.UnitTests.Organizations;

public sealed class AddSiteValidatorTests
{
    private readonly AddSiteValidator _validator = new();

    [Fact]
    public void An_organization_id_and_a_name_are_valid()
    {
        Assert.True(_validator.Validate(new AddSiteCommand(OrganizationId.New(), "Hall A")).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void A_missing_name_is_invalid(string? name)
    {
        var result = _validator.Validate(new AddSiteCommand(OrganizationId.New(), name!));

        Assert.Equal(nameof(AddSiteCommand.Name), Assert.Single(result.Errors).PropertyName);
    }

    [Fact]
    public void A_name_over_the_maximum_length_is_invalid()
    {
        var result = _validator.Validate(new AddSiteCommand(OrganizationId.New(), new string('a', Names.MaxLength + 1)));

        Assert.Equal(nameof(AddSiteCommand.Name), Assert.Single(result.Errors).PropertyName);
    }

    [Fact]
    public void An_empty_organization_id_is_invalid()
    {
        var result = _validator.Validate(new AddSiteCommand(default, "Hall A"));

        Assert.Equal(nameof(AddSiteCommand.OrganizationId), Assert.Single(result.Errors).PropertyName);
    }
}
