namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// The caller of the current message. Port for <see cref="AuthorizationMiddleware{TMessage, TResponse}"/>
/// and for resource ownership checks in handlers; the host provides the adapter (e.g. from the HTTP user's claims).
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>
    /// The stable identifier of the caller (the Keycloak <c>sub</c> claim), for ownership checks.
    /// <see langword="null"/> when the caller is not authenticated.
    /// </summary>
    string? Subject { get; }

    bool IsInRole(string role);
}
