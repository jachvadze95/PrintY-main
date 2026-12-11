using Accounts.Application.Features.Profile.EnableCreator;
using Accounts.Application.Features.Profile.GetProfile;
using Accounts.Application.Features.Profile.UpdateProfile;
using Accounts.Application.Profiles;
using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Wolverine;

namespace Accounts.Endpoints;

/// <summary>
/// <c>/api/v1/accounts/profile</c>: the signed-in user's own profile. Every route requires an authenticated user and
/// acts on that user only: there is no id in the route, the user comes from the token.
/// </summary>
public static class ProfileEndpoints
{
    public const string Path = "/profile";

    public static RouteGroupBuilder MapProfileEndpoints(this RouteGroupBuilder accounts)
    {
        ArgumentNullException.ThrowIfNull(accounts);

        var group = accounts.MapGroup(Path)
            .WithTags("Profile")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapGet("/", GetAsync)
            .WithName("GetProfile")
            .WithSummary("The signed-in user's profile; created on the first call, the display name from the token's name or username.");

        group.MapPut("/", UpdateAsync)
            .WithName("UpdateProfile")
            .WithSummary("Changes the signed-in user's display name.")
            .WithDescription(UpdateProfileValidator.Rules)
            .ProducesValidationProblem();

        group.MapPost("/creator", EnableCreatorAsync)
            .WithName("EnableCreator")
            .WithSummary("Gives the signed-in user the creator role (a Keycloak realm role); idempotent.")
            .WithDescription("sessionRefreshRequired is true when the role was just assigned: the current access token does not carry it yet, so the session must refresh.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    internal static async Task<Results<Ok<CreatorResponse>, ProblemHttpResult>> EnableCreatorAsync(
        IMessageBus bus, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result<CreatorResponse>>(new EnableCreatorCommand(), cancellationToken);
        return result.Match<Results<Ok<CreatorResponse>, ProblemHttpResult>>(
            response => TypedResults.Ok(response),
            error => error.ToProblem());
    }

    internal static async Task<Results<Ok<ProfileResponse>, ProblemHttpResult>> GetAsync(
        IMessageBus bus, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result<ProfileResponse>>(new GetProfileQuery(), cancellationToken);
        return result.Match<Results<Ok<ProfileResponse>, ProblemHttpResult>>(
            profile => TypedResults.Ok(profile),
            error => error.ToProblem());
    }

    internal static async Task<Results<Ok<ProfileResponse>, ProblemHttpResult>> UpdateAsync(
        UpdateProfileRequest request, IMessageBus bus, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result<ProfileResponse>>(new UpdateProfileCommand(request.DisplayName), cancellationToken);
        return result.Match<Results<Ok<ProfileResponse>, ProblemHttpResult>>(
            profile => TypedResults.Ok(profile),
            error => error.ToProblem());
    }
}

/// <summary>The body of <c>PUT /api/v1/accounts/profile</c>.</summary>
public sealed record UpdateProfileRequest(string DisplayName);
