using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks.Infrastructure.Http;

/// <summary>
/// RFC 9457 ProblemDetails for every error response of an API host (docs/standards/api.md), including the framework's
/// own: binding failures, unknown routes and authentication challenges. Each carries a <c>code</c>.
/// </summary>
public static class ApiProblemDetailsExtensions
{
    /// <summary>
    /// <c>AddProblemDetails</c> with a default <c>code</c> from <see cref="HttpErrorCodes.ForStatus"/>. A <c>code</c>
    /// already set, for example by <see cref="ErrorProblemDetailsExtensions.ToProblem"/>, is kept.
    /// </summary>
    public static IServiceCollection AddApiProblemDetails(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        return services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var status = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
            context.ProblemDetails.Extensions.TryAdd(ErrorProblemDetailsExtensions.CodeExtension, HttpErrorCodes.ForStatus(status));
        });
    }

    /// <summary>
    /// The exception handler, then status code pages, so an unhandled exception and an empty error response
    /// (including the 401 of JwtBearer) are written as <c>application/problem+json</c>. Call it before authentication.
    /// Exception details are never written; Development adds its developer exception page on top.
    /// </summary>
    public static IApplicationBuilder UseApiProblemDetails(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.UseExceptionHandler().UseStatusCodePages();
    }
}

/// <summary>The <c>code</c> of error responses the framework writes, in the style of <c>Error.Code</c>.</summary>
public static class HttpErrorCodes
{
    public const string Invalid = "Request.Invalid";
    public const string Unauthenticated = "Request.Unauthenticated";
    public const string Forbidden = "Request.Forbidden";
    public const string NotFound = "Request.NotFound";
    public const string MethodNotAllowed = "Request.MethodNotAllowed";
    public const string UnsupportedMediaType = "Request.UnsupportedMediaType";
    public const string Failed = "Request.Failed";
    public const string ServerError = "Server.Error";

    public static string ForStatus(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => Unauthenticated,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => NotFound,
        StatusCodes.Status405MethodNotAllowed => MethodNotAllowed,
        StatusCodes.Status415UnsupportedMediaType => UnsupportedMediaType,
        >= 500 => ServerError,
        _ => Failed,
    };
}
