using BuildingBlocks.Domain.Results;
using BuildingBlocks.Infrastructure.Http;
using Catalog.Application.Features.Models.CreateModel;
using Catalog.Application.Features.Models.GetModel;
using Catalog.Application.Features.Models.ListModels;
using Catalog.Application.Features.Models.UploadModelFile;
using Catalog.Application.Models;
using Catalog.Contracts;
using Catalog.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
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

        group.MapPost("/{modelId}/file", UploadFileAsync)
            .WithName("UploadModelFile")
            .WithSummary("Attaches one model file (.stl, .3mf or .obj, at most 100 MB by default) to the signed-in user's model.")
            .WithDescription("multipart/form-data with one file part. One file per model: a second upload is 409. 413 above the size limit, 422 for another extension or content that is not the format, 415 for a body that is not multipart/form-data.")
            .Accepts<UploadModelFileForm>("multipart/form-data")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return group;
    }

    /// <summary>Room for the multipart boundaries and part headers around the file, on top of the size limit.</summary>
    private const long MultipartOverheadBytes = 1024 * 1024;

    /// <summary>
    /// Streams the file part straight from the request body into the handler, which checks ownership first and then
    /// stores it; nothing is buffered in memory or in a temp file here (IFormFile would buffer).
    /// </summary>
    internal static async Task<Results<Ok<ModelResponse>, ProblemHttpResult>> UploadFileAsync(
        ModelId modelId, HttpRequest request, IMessageBus bus, ModelFileUploadOptions options, CancellationToken cancellationToken)
    {
        if (request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = options.MaxSizeBytes + MultipartOverheadBytes;
        }

        var command = new UploadModelFileCommand(modelId, token => OpenFilePartAsync(request, token));
        var result = await bus.InvokeAsync<Result<ModelResponse>>(command, cancellationToken);
        return result.Match<Results<Ok<ModelResponse>, ProblemHttpResult>>(
            model => TypedResults.Ok(model),
            error => ToUploadProblem(error));
    }

    private static async Task<Result<ModelFileUpload>> OpenFilePartAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType)
            || !contentType.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            return CatalogErrors.ModelFileNotMultipart;
        }

        var boundary = HeaderUtilities.RemoveQuotes(contentType.Boundary).Value;
        if (string.IsNullOrEmpty(boundary) || boundary.Length > 128)
        {
            return CatalogErrors.ModelFileMissing;
        }

        var reader = new MultipartReader(boundary, request.Body) { BodyLengthLimit = null };
        try
        {
            while (await reader.ReadNextSectionAsync(cancellationToken) is { } section)
            {
                if (ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition)
                    && disposition.DispositionType.Equals("form-data")
                    && (disposition.FileName.HasValue || disposition.FileNameStar.HasValue))
                {
                    var name = disposition.FileNameStar.HasValue ? disposition.FileNameStar : disposition.FileName;
                    return new ModelFileUpload(HeaderUtilities.RemoveQuotes(name).Value, section.Body);
                }
            }
        }
        catch (InvalidDataException)
        {
            return CatalogErrors.ModelFileMissing;
        }

        return CatalogErrors.ModelFileMissing;
    }

    /// <summary>The error's ProblemDetails, with the statuses ErrorType has no member for: 413 and 415.</summary>
    private static ProblemHttpResult ToUploadProblem(Error error)
    {
        var problem = error.ToProblemDetails();
        if (error.Code == CatalogErrors.ModelFileTooLarge.Code)
        {
            problem.Status = StatusCodes.Status413PayloadTooLarge;
            problem.Type = "https://tools.ietf.org/html/rfc9110#section-15.5.14";
            problem.Title = "Content Too Large";
        }
        else if (error.Code == CatalogErrors.ModelFileNotMultipart.Code)
        {
            problem.Status = StatusCodes.Status415UnsupportedMediaType;
            problem.Type = "https://tools.ietf.org/html/rfc9110#section-15.5.16";
            problem.Title = "Unsupported Media Type";
        }

        return TypedResults.Problem(problem);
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

/// <summary>The multipart form of <c>POST /api/v1/models/{id}/file</c>, for the OpenAPI document only: the endpoint streams the body itself.</summary>
public sealed record UploadModelFileForm(IFormFile File);
