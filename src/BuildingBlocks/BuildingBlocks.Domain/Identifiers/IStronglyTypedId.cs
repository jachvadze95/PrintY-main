namespace BuildingBlocks.Domain.Identifiers;

/// <summary>
/// Base contract for strongly typed IDs over <see cref="Guid"/>. Declare an ID as:
/// <code>
/// public readonly record struct PrinterId(Guid Value) : IStronglyTypedId&lt;PrinterId&gt;
/// {
///     public static PrinterId From(Guid value) =&gt; new(value);
///     public static PrinterId New() =&gt; StronglyTypedId.New&lt;PrinterId&gt;();
/// }
/// </code>
/// The static <see cref="From"/> lets generic EF Core value converters and JSON converters
/// build any ID without reflection.
/// </summary>
public interface IStronglyTypedId<TSelf>
    where TSelf : struct, IStronglyTypedId<TSelf>
{
    Guid Value { get; }

    static abstract TSelf From(Guid value);
}
