using BuildingBlocks.Application.Messaging;

namespace Accounts.Application.Features.Profile.UpdateProfile;

/// <summary>Renames the caller's profile. The user is the caller, never part of the request.</summary>
[RequiresAuthorization]
public sealed record UpdateProfileCommand(string DisplayName);
