using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Http;
using Catalog.Application.Features.Models.CreateModel;
using Catalog.Application.Features.Models.GetModel;
using Catalog.Application.Features.Models.ListModels;
using Catalog.Application.Models;
using Catalog.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Wolverine;

namespace Catalog.Endpoints;

/// <summary>
/// <c>/api/v1/models</c>: the signed-in user's own models. Every route requires an authenticated user; a model of
/// another user is not found (404, not 403), so its existence does not leak.
/// </summary>
public static class ModelEndpoints
{
    public const string Prefix = "/api/v1/models";

    public static RouteGroupBuilder MapModelEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var group = endpoints.MapGroup(Prefix)
            .WithTags("Models")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/", CreateAsync)
            .WithName("CreateModel")
            .WithSummary("Creates a model record for the signed-in user (metadata only).")
            .WithDescription(CreateModelValidator.Rules)
            .ProducesValidationProblem();

        group.MapGet("/{modelId}", GetAsync)
            .WithName("GetModel")
            .WithSummary("A model of the signed-in user; another user's model is 404.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/", ListAsync)
            .WithName("ListModels")
            .WithSummary("The signed-in user's models, newest first, one page (page from 1, pageSize 1 to 100, default 20).")
            .ProducesValidationProblem();

        return group;
    }

    internal static async Task<Results<Created<ModelResponse>, ProblemHttpResult>> CreateAsync(
        CreateModelRequest request, IMessageBus bus, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result<ModelResponse>>(new CreateModelCommand(request.Name, request.Description), cancellationToken);
        return result.Match<Results<Created<ModelResponse>, ProblemHttpResult>>(
            model => TypedResults.Created($"{Prefix}/{model.Id.Value}", model),
            error => error.ToProblem());
    }

    internal static async Task<Results<Ok<ModelResponse>, ProblemHttpResult>> GetAsync(
        ModelId modelId, IMessageBus bus, CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<Result<ModelResponse>>(new GetModelQuery(modelId), cancellationToken);
        return result.Match<Results<Ok<ModelResponse>, ProblemHttpResult>>(
            model => TypedResults.Ok(model),
            error => error.ToProblem());
    }

    internal static async Task<Results<Ok<PagedResponse<ModelResponse>>, ProblemHttpResult>> ListAsync(
        IMessageBus bus,
        CancellationToken cancellationToken,
        int page = ListModelsQuery.DefaultPage,
        int pageSize = ListModelsQuery.DefaultPageSize)
    {
        var result = await bus.InvokeAsync<Result<PagedResponse<ModelResponse>>>(new ListModelsQuery(page, pageSize), cancellationToken);
        return result.Match<Results<Ok<PagedResponse<ModelResponse>>, ProblemHttpResult>>(
            models => TypedResults.Ok(models),
            error => error.ToProblem());
    }
}

/// <summary>The body of <c>POST /api/v1/models</c>.</summary>
public sealed record CreateModelRequest(string Name, string? Description);
