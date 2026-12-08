using BuildingBlocks.Domain.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace BuildingBlocks.Infrastructure.Http;

/// <summary>Maps a domain <see cref="Error"/> to RFC 9457 ProblemDetails (docs/standards/api.md).</summary>
public static class ErrorProblemDetailsExtensions
{
    /// <summary>Name of the ProblemDetails extension that carries <see cref="Error.Code"/>.</summary>
    public const string CodeExtension = "code";

    public static int ToStatusCode(this ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Failure => StatusCodes.Status422UnprocessableEntity,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown error type."),
    };

    public static ProblemDetails ToProblemDetails(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        var status = error.Type.ToStatusCode();
        var (type, title) = Describe(status);

        ProblemDetails problem = error.Type == ErrorType.Validation
            ? new HttpValidationProblemDetails(error.FieldErrors.ToDictionary(e => e.Key, e => e.Value))
            : new ProblemDetails();

        problem.Type = type;
        problem.Title = title;
        problem.Status = status;
        problem.Detail = error.Message;
        problem.Extensions[CodeExtension] = error.Code;
        return problem;
    }

    /// <summary>The <see cref="IResult"/> for a minimal API endpoint, usable in typed <c>Results&lt;...&gt;</c>.</summary>
    public static ProblemHttpResult ToProblem(this Error error) => TypedResults.Problem(error.ToProblemDetails());

    private static (string Type, string Title) Describe(int status) => status switch
    {
        StatusCodes.Status400BadRequest => ("https://tools.ietf.org/html/rfc9110#section-15.5.1", "Bad Request"),
        StatusCodes.Status401Unauthorized => ("https://tools.ietf.org/html/rfc9110#section-15.5.2", "Unauthorized"),
        StatusCodes.Status403Forbidden => ("https://tools.ietf.org/html/rfc9110#section-15.5.4", "Forbidden"),
        StatusCodes.Status404NotFound => ("https://tools.ietf.org/html/rfc9110#section-15.5.5", "Not Found"),
        StatusCodes.Status409Conflict => ("https://tools.ietf.org/html/rfc9110#section-15.5.10", "Conflict"),
        _ => ("https://tools.ietf.org/html/rfc9110#section-15.5.21", "Unprocessable Content"),
    };
}
