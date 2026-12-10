using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Http;
using Fleet.Contracts;
using Jobs.Application.Features.PrintJobs.AddPrintJob;
using Jobs.Application.Features.PrintJobs.GetPrintJob;
using Jobs.Application.PrintJobs;
using Jobs.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Wolverine;

namespace Jobs.Endpoints;

/// <summary>
/// <c>/api/v1/printers/{printerId}/print-jobs</c> and <c>/api/v1/print-jobs/{printJobId}</c> (#194): PrintY admins
/// only in Phase 0 (operators by membership come with Y1, #24).
/// </summary>
public static class PrintJobEndpoints
{
    public const string Prefix = "/api/v1/print-jobs";

    public static RouteGroupBuilder MapPrintJobEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var group = endpoints.MapGroup("/api/v1")
            .WithTags("PrintJobs")
            .RequireAuthorization(policy => policy.RequireRole(RealmRoles.PrintYAdmin))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/printers/{printerId}/print-jobs", AddAsync)
            .WithName("AddPrintJob")
            .WithSummary("Adds a queued print job for a printer; the job belongs to the printer's organization.")
            .WithDescription(AddPrintJobValidator.Rules)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/print-jobs/{printJobId}", GetAsync)
            .WithName("GetPrintJob")
            .WithSummary("A print job.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>A printer the caller may not see is not found (404, not 403), so its existence does not leak.</summary>
    internal static async Task<Results<Created<PrintJobResponse>, ProblemHttpResult>> AddAsync(
        PrinterId printerId, AddPrintJobRequest request, IMessageBus bus, CancellationToken cancellationToken)
    {
        var command = new AddPrintJobCommand(printerId, request.ModelKey, request.Comment);
        var result = await bus.InvokeAsync<Result<PrintJobResponse>>(command, cancellationToken);
        return result.Match<Results<Created<PrintJobResponse>, ProblemHttpResult>>(
            printJob => TypedResults.Created($"{Prefix}/{printJob.Id.Value}", printJob),
            error => error.ToProblem());
    }

    /// <summary>A print job the caller may not see is not found (404, not 403), so its existence does not leak.</summary>
    internal static async Task<Results<Ok<PrintJobResponse>, ProblemHttpResult>> GetAsync(
        PrintJobId printJobId, IMessageBus bus, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result<PrintJobResponse>>(new GetPrintJobQuery(printJobId), cancellationToken);
        return result.Match<Results<Ok<PrintJobResponse>, ProblemHttpResult>>(
            printJob => TypedResults.Ok(printJob),
            error => error.ToProblem());
    }
}

/// <summary>The body of <c>POST /api/v1/printers/{printerId}/print-jobs</c>; <see cref="ModelKey"/> is the storage key of an uploaded model.</summary>
public sealed record AddPrintJobRequest(string ModelKey, string? Comment);
