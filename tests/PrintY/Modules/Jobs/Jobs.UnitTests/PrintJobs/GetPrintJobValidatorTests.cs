using Jobs.Application.Features.PrintJobs.GetPrintJob;
using Jobs.Contracts;

namespace Jobs.UnitTests.PrintJobs;

public sealed class GetPrintJobValidatorTests
{
    private readonly GetPrintJobValidator _validator = new();

    [Fact]
    public void A_print_job_id_is_valid()
    {
        Assert.True(_validator.Validate(new GetPrintJobQuery(PrintJobId.New())).IsValid);
    }

    [Fact]
    public void An_empty_print_job_id_is_invalid()
    {
        var result = _validator.Validate(new GetPrintJobQuery(default));

        Assert.Equal(nameof(GetPrintJobQuery.PrintJobId), Assert.Single(result.Errors).PropertyName);
    }
}
