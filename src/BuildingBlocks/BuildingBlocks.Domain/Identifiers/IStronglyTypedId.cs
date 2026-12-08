using System.Diagnostics.CodeAnalysis;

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
/// <remarks>
/// Every ID is <see cref="IParsable{TSelf}"/> from its GUID string through the implementations in this interface, so
/// Minimal API binds it from route and query values with no code in the ID: <c>/printers/{id}</c> with a
/// <c>PrinterId id</c> parameter. A value that is not a GUID fails binding with 400, not 500; the body is
/// ProblemDetails when the host calls <c>AddProblemDetails()</c> and <c>UseStatusCodePages()</c>. The other two edges
/// are one call each: <c>AddStronglyTypedIdJson</c> (request and response bodies) and <c>MapStronglyTypedIds</c>
/// (EF Core columns), both in <c>BuildingBlocks.Infrastructure</c>.
/// </remarks>
public interface IStronglyTypedId<TSelf> : IParsable<TSelf>
    where TSelf : struct, IStronglyTypedId<TSelf>
{
    Guid Value { get; }

    static abstract TSelf From(Guid value);

    /// <summary>Parses a GUID string (any format <see cref="Guid.TryParse(string, IFormatProvider, out Guid)"/> accepts).</summary>
    /// <returns>False for null or anything that is not a GUID; <paramref name="result"/> is then the default ID.</returns>
    /// <remarks>
    /// A plain (non-virtual) static member on purpose: Minimal API route and query binding looks for a public,
    /// non-abstract <c>TryParse</c> on the type or one of its interfaces, and does not see a default implementation
    /// of the abstract <see cref="IParsable{TSelf}"/> member.
    /// </remarks>
    [SuppressMessage(
        "Design",
        "CA1000:Do not declare static members on generic types",
        Justification = "Minimal API binding needs exactly this static method on the generic interface.")]
    static new bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out TSelf result)
    {
        if (Guid.TryParse(s, provider, out var value))
        {
            result = TSelf.From(value);
            return true;
        }

        result = default;
        return false;
    }

    static TSelf IParsable<TSelf>.Parse(string s, IFormatProvider? provider) =>
        TSelf.From(Guid.Parse(s, provider));

    static bool IParsable<TSelf>.TryParse(
        [NotNullWhen(true)] string? s,
        IFormatProvider? provider,
        [MaybeNullWhen(false)] out TSelf result) =>
        TryParse(s, provider, out result);
}
