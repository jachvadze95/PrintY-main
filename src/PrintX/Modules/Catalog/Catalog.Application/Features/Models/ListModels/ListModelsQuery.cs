using BuildingBlocks.Application.Messaging;

namespace Catalog.Application.Features.Models.ListModels;

/// <summary>The caller's own models, newest first, one page (<c>?page=1&amp;pageSize=20</c>, at most 100).</summary>
[RequiresAuthorization]
public sealed record ListModelsQuery(int Page = ListModelsQuery.DefaultPage, int PageSize = ListModelsQuery.DefaultPageSize)
{
    public const int DefaultPage = 1;

    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;
}
