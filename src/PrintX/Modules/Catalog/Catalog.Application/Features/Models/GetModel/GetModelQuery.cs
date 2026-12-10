using BuildingBlocks.Application.Messaging;
using Catalog.Contracts;

namespace Catalog.Application.Features.Models.GetModel;

/// <summary>A model of the caller. Another user's model is not found (404, not 403).</summary>
[RequiresAuthorization]
public sealed record GetModelQuery(ModelId ModelId);
