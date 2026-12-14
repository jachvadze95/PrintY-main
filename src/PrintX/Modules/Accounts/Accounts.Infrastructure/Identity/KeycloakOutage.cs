using Polly;

namespace Accounts.Infrastructure.Identity;

/// <summary>Which exceptions of a call to Keycloak mean "unreachable or too slow, try again later".</summary>
internal static class KeycloakOutage
{
    // The resilience handler of the service defaults throws Polly's ExecutionRejectedException family when it gives up:
    // BrokenCircuitException (circuit open) and TimeoutRejectedException (timeout), neither an HttpRequestException.
    public static bool Is(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or ExecutionRejectedException
        || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested);
}
