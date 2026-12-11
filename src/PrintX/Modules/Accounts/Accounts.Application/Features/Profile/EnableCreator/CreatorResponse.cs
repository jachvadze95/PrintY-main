namespace Accounts.Application.Features.Profile.EnableCreator;

/// <summary>
/// The outcome of turning the creator role on. <paramref name="SessionRefreshRequired"/> is true when the role was just
/// assigned: the caller's current token does not carry it yet, so the session needs a refresh.
/// </summary>
public sealed record CreatorResponse(bool Creator, bool SessionRefreshRequired);
