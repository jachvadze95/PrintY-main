using Catalog.Application.Features.Models.CreateModel;
using Catalog.Application.Features.Models.GetModel;
using Catalog.Application.Features.Models.ListModels;
using Catalog.Contracts;
using Catalog.Domain.Models;

namespace Catalog.UnitTests.Models;

public sealed class ValidatorTests
{
    private readonly CreateModelValidator _create = new();
    private readonly ListModelsValidator _list = new();
    private readonly GetModelValidator _get = new();

    [Fact]
    public void A_name_and_an_optional_description_are_valid()
    {
        Assert.True(_create.Validate(new CreateModelCommand("Dragon", null)).IsValid);
        Assert.True(_create.Validate(new CreateModelCommand("Dragon", "  ")).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_name_is_invalid(string name)
    {
        Assert.Equal(nameof(CreateModelCommand.Name), Assert.Single(_create.Validate(new CreateModelCommand(name, null)).Errors).PropertyName);
    }

    [Fact]
    public void A_name_over_the_maximum_length_is_invalid()
    {
        Assert.False(_create.Validate(new CreateModelCommand(new string('a', Model.NameMaxLength + 1), null)).IsValid);
    }

    [Fact]
    public void A_description_over_the_maximum_length_is_invalid()
    {
        var result = _create.Validate(new CreateModelCommand("Dragon", new string('a', Model.DescriptionMaxLength + 1)));

        Assert.Equal(nameof(CreateModelCommand.Description), Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(7, 20)]
    public void A_page_and_page_size_in_range_are_valid(int page, int pageSize)
    {
        Assert.True(_list.Validate(new ListModelsQuery(page, pageSize)).IsValid);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void A_page_or_page_size_out_of_range_is_invalid(int page, int pageSize)
    {
        Assert.False(_list.Validate(new ListModelsQuery(page, pageSize)).IsValid);
    }

    [Fact]
    public void An_empty_model_id_is_invalid()
    {
        Assert.Equal(nameof(GetModelQuery.ModelId), Assert.Single(_get.Validate(new GetModelQuery(default)).Errors).PropertyName);
        Assert.True(_get.Validate(new GetModelQuery(ModelId.New())).IsValid);
    }
}
