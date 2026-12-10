using BuildingBlocks.Domain.Results;
using Jobs.Application.PrintJobs;
using Jobs.Domain;

namespace Jobs.Application.Features.PrintJobs.GetPrintJob;

public static class GetPrintJobHandler
{
    public static async Task<Result<PrintJobResponse>> HandleAsync(GetPrintJobQuery query, IPrintJobReader printJobs, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(printJobs);

        return await printJobs.GetAsync(query.PrintJobId, cancellationToken) is { } printJob
            ? printJob
            : JobsErrors.PrintJobNotFound;
    }
}
