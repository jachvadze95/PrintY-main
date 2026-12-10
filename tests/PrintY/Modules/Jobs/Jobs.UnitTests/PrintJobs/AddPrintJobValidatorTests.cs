using Fleet.Contracts;
using Jobs.Application.Features.PrintJobs.AddPrintJob;
using Jobs.Domain.PrintJobs;

namespace Jobs.UnitTests.PrintJobs;

public sealed class AddPrintJobValidatorTests
{
    private readonly AddPrintJobValidator _validator = new();

    [Theory]
    [InlineData("jobs/models/0193a1b2/model.stl")]
    [InlineData("jobs/models/0193a1b2/model.3mf")]
    [InlineData("jobs/models/0193a1b2/model.obj")]
    public void A_key_under_the_prefix_with_a_known_extension_is_valid(string key)
    {
        Assert.True(_validator.Validate(Command(key)).IsValid);
    }

    [Theory]
    [InlineData("slicer/work/0193a1b2/model.stl")]
    [InlineData("models/0193a1b2/model.stl")]
    [InlineData("jobs/model.stl")]
    [InlineData("jobs/models/")]
    [InlineData("jobs/models/0193a1b2/model.gcode")]
    [InlineData("jobs/models/0193a1b2/model.STL")]
    [InlineData("jobs/models/0193a1b2/Model.stl")]
    [InlineData("jobs/models/../slicer/model.stl")]
    [InlineData("jobs/models/0193a1b2//model.stl")]
    [InlineData("/jobs/models/0193a1b2/model.stl")]
    [InlineData("jobs\\models\\model.stl")]
    [InlineData("")]
    public void A_key_that_is_outside_the_prefix_or_malformed_is_invalid(string key)
    {
        var result = _validator.Validate(Command(key));

        Assert.Equal(nameof(AddPrintJobCommand.ModelKey), Assert.Single(result.Errors).PropertyName);
    }

    [Fact]
    public void A_key_over_the_maximum_length_is_invalid()
    {
        var key = "jobs/models/" + new string('a', 600) + ".stl";

        Assert.False(_validator.Validate(Command(key)).IsValid);
    }

    [Fact]
    public void An_empty_printer_id_is_invalid()
    {
        var result = _validator.Validate(Command("jobs/models/0193a1b2/model.stl") with { PrinterId = default });

        Assert.Equal(nameof(AddPrintJobCommand.PrinterId), Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Use the red filament")]
    public void A_missing_blank_or_short_comment_is_valid(string? comment)
    {
        Assert.True(_validator.Validate(Command("jobs/models/0193a1b2/model.stl") with { Comment = comment }).IsValid);
    }

    [Fact]
    public void A_comment_over_the_maximum_length_after_trimming_is_invalid()
    {
        var result = _validator.Validate(Command("jobs/models/0193a1b2/model.stl") with { Comment = new string('a', PrintJob.CommentMaxLength + 1) });

        Assert.Equal(nameof(AddPrintJobCommand.Comment), Assert.Single(result.Errors).PropertyName);
    }

    private static AddPrintJobCommand Command(string key) => new(PrinterId.New(), key, null);
}
