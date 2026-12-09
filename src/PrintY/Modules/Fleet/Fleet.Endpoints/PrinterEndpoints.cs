using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Http;
using Fleet.Application.Features.Printers.AddPrinter;
using Fleet.Application.Features.Printers.GetPrinter;
using Fleet.Application.Printers;
using Fleet.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Wolverine;

namespace Fleet.Endpoints;

/// <summary>
/// <c>/api/v1/sites/{siteId}/printers</c> and <c>/api/v1/printers/{printerId}</c>: PrintY admins only in Phase 0
/// (operators by membership come with Y1, #24).
/// </summary>
public static class PrinterEndpoints
{
    public const string Prefix = "/api/v1/printers";

    public static RouteGroupBuilder MapPrinterEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var group = endpoints.MapGroup("/api/v1")
            .WithTags("Printers")
            .RequireAuthorization(policy => policy.RequireRole(RealmRoles.PrintYAdmin))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/sites/{siteId}/printers", AddAsync)
            .WithName("AddPrinter")
            .WithSummary("Adds a printer to a site; its serial number is unique within the organization, ignoring case.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/printers/{printerId}", GetAsync)
            .WithName("GetPrinter")
            .WithSummary("A printer.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>A site the caller may not see is not found (404, not 403), so its existence does not leak.</summary>
    internal static async Task<Results<Created<PrinterResponse>, ProblemHttpResult>> AddAsync(
        SiteId siteId, AddPrinterRequest request, IMessageBus bus, CancellationToken cancellationToken)
    {
        var command = new AddPrinterCommand(siteId, request.Name, request.Manufacturer, request.Model, request.SerialNumber, request.NozzleSize);
        var result = await bus.InvokeAsync<Result<PrinterResponse>>(command, cancellationToken);
        return result.Match<Results<Created<PrinterResponse>, ProblemHttpResult>>(
            printer => TypedResults.Created($"{Prefix}/{printer.Id.Value}", printer),
            error => error.ToProblem());
    }

    /// <summary>A printer the caller may not see is not found (404, not 403), so its existence does not leak.</summary>
    internal static async Task<Results<Ok<PrinterResponse>, ProblemHttpResult>> GetAsync(
        PrinterId printerId, IMessageBus bus, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result<PrinterResponse>>(new GetPrinterQuery(printerId), cancellationToken);
        return result.Match<Results<Ok<PrinterResponse>, ProblemHttpResult>>(
            printer => TypedResults.Ok(printer),
            error => error.ToProblem());
    }
}

/// <summary>The body of <c>POST /api/v1/sites/{siteId}/printers</c>; <see cref="NozzleSize"/> is in mm.</summary>
public sealed record AddPrinterRequest(string Name, string Manufacturer, string Model, string SerialNumber, decimal NozzleSize);
