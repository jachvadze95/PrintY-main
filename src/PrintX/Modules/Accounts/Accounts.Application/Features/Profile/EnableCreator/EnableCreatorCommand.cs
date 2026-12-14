using BuildingBlocks.Application.Messaging;

namespace Accounts.Application.Features.Profile.EnableCreator;

/// <summary>Gives the caller the <c>creator</c> realm role. The user is the caller, never part of the request.</summary>
[RequiresAuthorization]
public sealed record EnableCreatorCommand;
