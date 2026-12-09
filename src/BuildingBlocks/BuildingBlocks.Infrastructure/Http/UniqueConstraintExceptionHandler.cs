using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Infrastructure.Http;

/// <summary>
/// Writes the registered domain error (<see cref="UniqueConstraintErrorsExtensions.AddUniqueConstraintError"/>) as
/// ProblemDetails when a request fails on a PostgreSQL unique violation of that constraint. The transaction has
/// already rolled back. Any other exception is left to the default handler, a 500.
/// </summary>
internal sealed partial class UniqueConstraintExceptionHandler(
    IOptions<UniqueConstraintErrors> errors,
    IProblemDetailsService problemDetails,
    ILogger<UniqueConstraintExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        if (errors.Value.Find(exception) is not { } violation)
        {
            return false;
        }

        // The status is set for the write, and put back if nothing was written, so the default handler starts clean.
        var problem = violation.Error.ToProblemDetails();
        var previousStatus = httpContext.Response.StatusCode;
        httpContext.Response.StatusCode = problem.Status!.Value;
        var written = await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        }).ConfigureAwait(false);

        if (!written)
        {
            httpContext.Response.StatusCode = previousStatus;
            return false;
        }

        // .NET 10 no longer logs exceptions an IExceptionHandler handles, so the race is logged here. The constraint name
        // and the error code only: the exception's message and detail can carry the SQL and the values.
        RaceAnswered(logger, violation.ConstraintName, violation.Error.Code);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Unique constraint {ConstraintName} rejected a concurrent write; answered with {ErrorCode}")]
    private static partial void RaceAnswered(ILogger logger, string constraintName, string errorCode);
}
