using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using BuildingBlocks.Domain.Results;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Enforces <see cref="RequiresAuthorizationAttribute"/> on <typeparamref name="TMessage"/>. A denied caller stops
/// the handler and gets an unauthorized or forbidden <see cref="Error"/> as the failed <typeparamref name="TResponse"/>;
/// when no caller awaits the Result, the message is dead-lettered (<see cref="MessageRejectedException"/>).
/// </summary>
[SuppressMessage(
    "Design",
    "CA1000:Do not declare static members on generic types",
    Justification = "Wolverine generated code calls the static method on the type closed per handler chain.")]
public static class AuthorizationMiddleware<TMessage, TResponse>
    where TResponse : Result
{
    public const string UnauthenticatedCode = "Authorization.Unauthenticated";
    public const string ForbiddenCode = "Authorization.Forbidden";

    private static readonly RequiresAuthorizationAttribute? _requirement =
        typeof(TMessage).GetCustomAttribute<RequiresAuthorizationAttribute>(inherit: true);

    public static (HandlerContinuation, OutgoingMessages) Before(Envelope envelope, ICurrentUser currentUser, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(currentUser);

        var error = Authorize(currentUser);
        if (error is null)
        {
            return (HandlerContinuation.Continue, new OutgoingMessages());
        }

        PipelineLog.AuthorizationDenied(logger, typeof(TMessage).Name, error.Code);
        return (HandlerContinuation.Stop, FailureResponse<TResponse>.ForCallerOf(envelope, error));
    }

    private static Error? Authorize(ICurrentUser currentUser)
    {
        if (_requirement is null)
        {
            return null;
        }

        if (!currentUser.IsAuthenticated)
        {
            return Error.Unauthorized(UnauthenticatedCode, "Authentication is required.");
        }

        return _requirement.Roles.Count == 0 || _requirement.Roles.Any(currentUser.IsInRole)
            ? null
            : Error.Forbidden(ForbiddenCode, "The caller does not have a required role.");
    }
}
