using Materials.Application.Features.Filaments.GetFilament;
using Materials.Contracts;

namespace Materials.UnitTests.Filaments;

public sealed class GetFilamentValidatorTests
{
    private readonly GetFilamentValidator _validator = new();

    [Fact]
    public void A_filament_id_is_valid()
    {
        Assert.True(_validator.Validate(new GetFilamentQuery(FilamentId.New())).IsValid);
    }

    [Fact]
    public void An_empty_filament_id_is_invalid()
    {
        var result = _validator.Validate(new GetFilamentQuery(default));

        Assert.Equal(nameof(GetFilamentQuery.FilamentId), Assert.Single(result.Errors).PropertyName);
    }
}
