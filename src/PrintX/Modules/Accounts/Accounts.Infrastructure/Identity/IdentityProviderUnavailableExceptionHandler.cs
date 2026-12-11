using Accounts.Application.Identity;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Accounts.Infrastructure.Identity;

/// <summary>Writes an unreachable identity provider as a 503 ProblemDetails with <c>Retry-After</c>; the user may try again.</summary>
internal sealed partial class IdentityProviderUnavailableExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<IdentityProviderUnavailableExceptionHandler> logger) : IExceptionHandler
{
    internal const string Code = "Accounts.IdentityProvider.Unavailable";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        if (exception is not IdentityProviderUnavailableException)
        {
            return false;
        }

        // .NET 10 no longer logs exceptions an IExceptionHandler handles. The message names no secret or token.
        Unavailable(logger, exception.Message);

        var previousStatus = httpContext.Response.StatusCode;
        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        httpContext.Response.Headers.RetryAfter = "5";
        var written = await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Service Unavailable",
                Detail = "The identity provider is not available right now. Try again in a moment.",
                Extensions = { ["code"] = Code },
            },
        });

        if (!written)
        {
            httpContext.Response.StatusCode = previousStatus;
            httpContext.Response.Headers.Remove("Retry-After");
        }

        return written;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identity provider unavailable: {Reason}")]
    private static partial void Unavailable(ILogger logger, string reason);
}
