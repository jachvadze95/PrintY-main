using BuildingBlocks.Application.Messaging;

namespace Accounts.Application.Features.Profile.GetProfile;

/// <summary>The caller's own profile; created on the first read.</summary>
[RequiresAuthorization]
public sealed record GetProfileQuery;
