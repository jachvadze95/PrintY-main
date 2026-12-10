using Fleet.Application.Features.Organizations.CreateOrganization;
using Fleet.Domain;

namespace Fleet.UnitTests.Organizations;

public sealed class CreateOrganizationValidatorTests
{
    private readonly CreateOrganizationValidator _validator = new();

    [Theory]
    [InlineData("Prusa Farm")]
    [InlineData("  Prusa Farm  ")]
    public void A_present_name_is_valid(string name)
    {
        Assert.True(_validator.Validate(new CreateOrganizationCommand(name)).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void A_missing_name_is_invalid(string? name)
    {
        var result = _validator.Validate(new CreateOrganizationCommand(name!));

        Assert.Equal(nameof(CreateOrganizationCommand.Name), Assert.Single(result.Errors).PropertyName);
    }

    [Fact]
    public void A_name_over_the_maximum_length_is_invalid()
    {
        var result = _validator.Validate(new CreateOrganizationCommand(new string('a', Names.MaxLength + 1)));

        Assert.False(result.IsValid);
    }
}
