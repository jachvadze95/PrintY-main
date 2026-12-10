using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Http;
using Fleet.Contracts;
using Materials.Application.Features.Filaments.AddFilament;
using Materials.Application.Features.Filaments.GetFilament;
using Materials.Application.Filaments;
using Materials.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Wolverine;

namespace Materials.Endpoints;

/// <summary>
/// <c>/api/v1/organizations/{organizationId}/filaments</c> and <c>/api/v1/filaments/{filamentId}</c> (#191): PrintY
/// admins only in Phase 0 (operators by membership come with Y1, #24).
/// </summary>
public static class FilamentEndpoints
{
    public const string Prefix = "/api/v1/filaments";

    public static RouteGroupBuilder MapFilamentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var group = endpoints.MapGroup("/api/v1")
            .WithTags("Filaments")
            .RequireAuthorization(policy => policy.RequireRole(RealmRoles.PrintYAdmin))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/organizations/{organizationId}/filaments", AddAsync)
            .WithName("AddFilament")
            .WithSummary("Adds a filament type to an organization.")
            .WithDescription(AddFilamentValidator.Rules)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/filaments/{filamentId}", GetAsync)
            .WithName("GetFilament")
            .WithSummary("A filament type.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>An organization the caller may not see is not found (404, not 403), so its existence does not leak.</summary>
    internal static async Task<Results<Created<FilamentResponse>, ProblemHttpResult>> AddAsync(
        OrganizationId organizationId, AddFilamentRequest request, IMessageBus bus, CancellationToken cancellationToken)
    {
        var command = new AddFilamentCommand(
            organizationId, request.Name, request.Brand, request.Color, request.Material, request.Diameter, request.Temperature, request.BedTemperature);
        var result = await bus.InvokeAsync<Result<FilamentResponse>>(command, cancellationToken);
        return result.Match<Results<Created<FilamentResponse>, ProblemHttpResult>>(
            filament => TypedResults.Created($"{Prefix}/{filament.Id.Value}", filament),
            error => error.ToProblem());
    }

    /// <summary>A filament the caller may not see is not found (404, not 403), so its existence does not leak.</summary>
    internal static async Task<Results<Ok<FilamentResponse>, ProblemHttpResult>> GetAsync(
        FilamentId filamentId, IMessageBus bus, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result<FilamentResponse>>(new GetFilamentQuery(filamentId), cancellationToken);
        return result.Match<Results<Ok<FilamentResponse>, ProblemHttpResult>>(
            filament => TypedResults.Ok(filament),
            error => error.ToProblem());
    }
}

/// <summary>
/// The body of <c>POST /api/v1/organizations/{organizationId}/filaments</c>. <see cref="Material"/> is the exact name of a
/// material; <see cref="Diameter"/> is in mm and the temperatures in degrees C.
/// </summary>
public sealed record AddFilamentRequest(string Name, string Brand, string Color, string Material, decimal Diameter, int Temperature, int BedTemperature);
