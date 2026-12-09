using Fleet.Application.Features.Organizations.GetOrganization;
using Fleet.Contracts;

namespace Fleet.UnitTests.Organizations;

public sealed class GetOrganizationValidatorTests
{
    private readonly GetOrganizationValidator _validator = new();

    [Fact]
    public void An_organization_id_is_valid()
    {
        Assert.True(_validator.Validate(new GetOrganizationQuery(OrganizationId.New())).IsValid);
    }

    [Fact]
    public void An_empty_organization_id_is_invalid()
    {
        var result = _validator.Validate(new GetOrganizationQuery(default));

        Assert.Equal(nameof(GetOrganizationQuery.OrganizationId), Assert.Single(result.Errors).PropertyName);
    }
}
