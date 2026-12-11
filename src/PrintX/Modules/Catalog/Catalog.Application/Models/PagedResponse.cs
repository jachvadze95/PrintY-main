namespace Catalog.Application.Models;

/// <summary>One page of a list, in the shape of docs/standards/api.md.</summary>
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
