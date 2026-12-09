using BuildingBlocks.Application.Security;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Http;
using Fleet.Application.Features.Organizations.CreateOrganization;
using Fleet.Application.Organizations;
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
}

/// <summary>The body of <c>POST /api/v1/organizations</c>.</summary>
public sealed record CreateOrganizationRequest(string Name);
