using BuildingBlocks.Testing.Time;
using Catalog.Domain;
using Catalog.Domain.Models;

namespace Catalog.UnitTests.Models;

public sealed class ModelTests
{
    private const string Owner = "c4a9e1d2-6b7f-4c38-8e05-9a1b2c3d4e5f";

    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Creating_a_model_keeps_the_owner_and_trims_name_and_description()
    {
        var model = Model.Create(Owner, "  Dragon ", " A dragon ", _clock).Value;

        Assert.Equal((Owner, "Dragon", "A dragon", _clock.GetUtcNow()), (model.OwnerId, model.Name, model.Description, model.CreatedAt));
        Assert.Equal(7, model.Id.Value.Version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_description_becomes_null(string? description)
    {
        Assert.Null(Model.Create(Owner, "Dragon", description, _clock).Value.Description);
    }

    [Fact]
    public void Text_is_stored_in_NFC()
    {
        var model = Model.Create(Owner, "Café", "Café", _clock).Value;

        Assert.Equal(("Café", "Café"), (model.Name, model.Description));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_missing_name_fails(string? name)
    {
        Assert.Equal(CatalogErrors.ModelNameInvalid, Model.Create(Owner, name, null, _clock).Error);
    }

    [Fact]
    public void A_name_of_the_maximum_length_after_trimming_is_accepted()
    {
        Assert.True(Model.Create(Owner, " " + new string('a', Model.NameMaxLength) + " ", null, _clock).IsSuccess);
    }

    [Fact]
    public void A_name_over_the_maximum_length_fails()
    {
        Assert.Equal(CatalogErrors.ModelNameInvalid, Model.Create(Owner, new string('a', Model.NameMaxLength + 1), null, _clock).Error);
    }

    [Fact]
    public void A_description_of_the_maximum_length_is_accepted()
    {
        Assert.True(Model.Create(Owner, "Dragon", new string('a', Model.DescriptionMaxLength), _clock).IsSuccess);
    }

    [Fact]
    public void A_description_over_the_maximum_length_fails()
    {
        Assert.Equal(CatalogErrors.ModelDescriptionInvalid, Model.Create(Owner, "Dragon", new string('a', Model.DescriptionMaxLength + 1), _clock).Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void A_missing_owner_fails(string owner)
    {
        Assert.Equal(CatalogErrors.ModelOwnerInvalid, Model.Create(owner, "Dragon", null, _clock).Error);
    }

    [Fact]
    public void An_owner_over_the_column_size_fails()
    {
        Assert.Equal(CatalogErrors.ModelOwnerInvalid, Model.Create(new string('a', Model.OwnerMaxLength + 1), "Dragon", null, _clock).Error);
    }
}
