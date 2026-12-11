using Catalog.Contracts;

namespace Catalog.Application.Models;

/// <summary>Read-only projections of models for queries, untracked and always scoped to one owner.</summary>
public interface IModelReader
{
    /// <summary>The model, or <see langword="null"/> when it does not exist or belongs to another user.</summary>
    Task<ModelResponse?> GetAsync(ModelId id, string ownerId, CancellationToken cancellationToken);

    /// <summary>One page of the owner's models, newest first. <paramref name="page"/> starts at 1.</summary>
    Task<PagedResponse<ModelResponse>> ListAsync(string ownerId, int page, int pageSize, CancellationToken cancellationToken);
}
