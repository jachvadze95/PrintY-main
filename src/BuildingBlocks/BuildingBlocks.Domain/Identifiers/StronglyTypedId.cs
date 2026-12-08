namespace BuildingBlocks.Domain.Identifiers;

/// <summary>Creates new strongly typed IDs backed by time-ordered GUID v7.</summary>
public static class StronglyTypedId
{
    /// <summary>
    /// Creates an ID stamped with the system clock. Code that needs deterministic IDs (domain logic under
    /// test) should take an injected <see cref="TimeProvider"/> and call <see cref="New{TId}(TimeProvider)"/>.
    /// </summary>
    public static TId New<TId>()
        where TId : struct, IStronglyTypedId<TId> =>
        TId.From(Guid.CreateVersion7());

    /// <summary>Creates an ID whose timestamp comes from <paramref name="timeProvider"/>, for deterministic tests.</summary>
    public static TId New<TId>(TimeProvider timeProvider)
        where TId : struct, IStronglyTypedId<TId>
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return TId.From(Guid.CreateVersion7(timeProvider.GetUtcNow()));
    }
}
