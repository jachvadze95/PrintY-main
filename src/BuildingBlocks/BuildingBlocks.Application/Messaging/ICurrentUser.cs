namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// The caller of the current message. Port for <see cref="AuthorizationMiddleware{TMessage, TResponse}"/>;
/// the host provides the adapter (e.g. from the HTTP user's claims).
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    bool IsInRole(string role);
}
