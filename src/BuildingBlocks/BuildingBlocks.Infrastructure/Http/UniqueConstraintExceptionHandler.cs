using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Infrastructure.Http;

/// <summary>
/// Writes the registered domain error (<see cref="UniqueConstraintErrorsExtensions.AddUniqueConstraintError"/>) as
/// ProblemDetails when a request fails on a PostgreSQL unique violation of that constraint. The transaction has
/// already rolled back. Any other exception is left to the default handler, a 500.
/// </summary>
internal sealed class UniqueConstraintExceptionHandler(IOptions<UniqueConstraintErrors> errors, IProblemDetailsService problemDetails)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        if (errors.Value.Find(exception) is not { } error)
        {
            return false;
        }

        var problem = error.ToProblemDetails();
        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        }).ConfigureAwait(false);
    }
}
