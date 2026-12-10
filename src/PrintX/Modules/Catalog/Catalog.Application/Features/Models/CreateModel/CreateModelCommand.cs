using BuildingBlocks.Application.Messaging;

namespace Catalog.Application.Features.Models.CreateModel;

/// <summary>Creates a model record for the caller: metadata only, no file yet.</summary>
[RequiresAuthorization]
public sealed record CreateModelCommand(string Name, string? Description);
