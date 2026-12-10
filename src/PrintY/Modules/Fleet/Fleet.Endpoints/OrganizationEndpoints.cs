using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Http;
using Fleet.Application.Features.Organizations.AddSite;
using Fleet.Application.Features.Organizations.CreateOrganization;
using Fleet.Application.Features.Organizations.GetOrganization;
using Fleet.Application.Organizations;
using Fleet.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Wolverine;

namespace Fleet.Endpoints;

/// <summary><c>/api/v1/organizations</c>: PrintY admins only in Phase 0 (operators by membership come with Y1, #24).</summary>
public static class OrganizationEndpoints
{
    public const string Prefix = "/api/v1/organizations";

    public static RouteGroupBuilder MapOrganizationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var group = endpoints.MapGroup(Prefix)
            .WithTags("Organizations")
            .RequireAuthorization(policy => policy.RequireRole(RealmRoles.PrintYAdmin))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/", CreateAsync)
            .WithName("CreateOrganization")
            .WithSummary("Creates an organization.")
            .ProducesValidationProblem();

        group.MapGet("/{organizationId}", GetAsync)
            .WithName("GetOrganization")
            .WithSummary("An organization.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{organizationId}/sites", AddSiteAsync)
            .WithName("AddSite")
            .WithSummary("Adds a site to an organization; its name is unique within the organization, ignoring case.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return group;
    }

    internal static async Task<Results<Created<OrganizationResponse>, ProblemHttpResult>> CreateAsync(
        CreateOrganizationRequest request, IMessageBus bus, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result<OrganizationResponse>>(new CreateOrganizationCommand(request.Name), cancellationToken);
        return result.Match<Results<Created<OrganizationResponse>, ProblemHttpResult>>(
            organization => TypedResults.Created($"{Prefix}/{organization.Id.Value}", organization),
            error => error.ToProblem());
    }

    /// <summary>An organization the caller may not see is not found (404, not 403), so its existence does not leak.</summary>
    internal static async Task<Results<Ok<OrganizationResponse>, ProblemHttpResult>> GetAsync(
        OrganizationId organizationId, IMessageBus bus, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result<OrganizationResponse>>(new GetOrganizationQuery(organizationId), cancellationToken);
        return result.Match<Results<Ok<OrganizationResponse>, ProblemHttpResult>>(
            organization => TypedResults.Ok(organization),
            error => error.ToProblem());
    }

    /// <summary>
    /// The <c>Location</c> is the organization, whose response lists the new site: there is no site endpoint before
    /// Y1. An organization the caller may not see is not found (404, not 403).
    /// </summary>
    internal static async Task<Results<Created<SiteResponse>, ProblemHttpResult>> AddSiteAsync(
        OrganizationId organizationId, AddSiteRequest request, IMessageBus bus, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result<SiteResponse>>(new AddSiteCommand(organizationId, request.Name), cancellationToken);
        return result.Match<Results<Created<SiteResponse>, ProblemHttpResult>>(
            site => TypedResults.Created($"{Prefix}/{organizationId.Value}", site),
            error => error.ToProblem());
    }
}

/// <summary>The body of <c>POST /api/v1/organizations/{organizationId}/sites</c>.</summary>
public sealed record AddSiteRequest(string Name);

/// <summary>The body of <c>POST /api/v1/organizations</c>.</summary>
public sealed record CreateOrganizationRequest(string Name);
