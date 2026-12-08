namespace BuildingBlocks.Domain.Identifiers;

/// <summary>Creates new strongly typed IDs backed by time-ordered GUID v7.</summary>
public static class StronglyTypedId
{
    /// <summary>Length of a GUID string in the <c>"D"</c> format, e.g. <c>0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b</c>.</summary>
    public const int GuidDFormatLength = 36;

    /// <summary>
    /// True when <paramref name="value"/> has exactly the <c>"D"</c> shape: 36 characters, <c>-</c> at indexes 8, 13,
    /// 18 and 23, and an ASCII hex digit (either case) everywhere else. The edge rule of
    /// <see cref="IStronglyTypedId{TSelf}"/> checks this before parsing.
    /// </summary>
    public static bool HasGuidDFormatShape(ReadOnlySpan<char> value)
    {
        if (value.Length != GuidDFormatLength)
        {
            return false;
        }

        for (var i = 0; i < value.Length; i++)
        {
            var valid = i is 8 or 13 or 18 or 23 ? value[i] == '-' : char.IsAsciiHexDigit(value[i]);
            if (!valid)
            {
                return false;
            }
        }

        return true;
    }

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

    /// <summary>
    /// True when <paramref name="type"/> is a strongly typed ID: a value type implementing
    /// <see cref="IStronglyTypedId{TSelf}"/> of itself. Used by the JSON and EF Core registrations to find IDs.
    /// </summary>
    public static bool IsIdType(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type is { IsValueType: true, IsGenericTypeDefinition: false }
            && type.GetInterfaces().Any(i =>
                i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IStronglyTypedId<>) && i.GenericTypeArguments[0] == type);
    }
}
