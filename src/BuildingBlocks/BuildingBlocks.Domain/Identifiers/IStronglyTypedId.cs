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
/// <c>PrinterId id</c> parameter. The other two edges are one call each: <c>AddStronglyTypedIdJson</c> (request and
/// response bodies, dictionary keys included) and <c>MapStronglyTypedIds</c> (EF Core columns), both in
/// <c>BuildingBlocks.Infrastructure</c>.
/// <para>
/// Edge rule, the same for route, query, JSON values and JSON dictionary keys: an ID is a GUID in the <c>"D"</c>
/// format (<c>0193a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b</c>, either case, no braces, no padding) and never
/// <see cref="Guid.Empty"/>. Anything else fails binding with 400, not 500; the body is ProblemDetails when the host
/// calls <c>AddProblemDetails()</c> and <c>UseStatusCodePages()</c>. <see cref="From"/> itself does not check: code
/// inside the system builds IDs from GUIDs it already trusts.
/// </para>
/// </remarks>
public interface IStronglyTypedId<TSelf> : IParsable<TSelf>
    where TSelf : struct, IStronglyTypedId<TSelf>
{
    Guid Value { get; }

    static abstract TSelf From(Guid value);

    /// <summary>Parses a GUID string in the <c>"D"</c> format that is not <see cref="Guid.Empty"/>.</summary>
    /// <param name="s">The value to parse.</param>
    /// <param name="provider">Ignored: the <c>"D"</c> format is culture-invariant.</param>
    /// <param name="result">The ID, or the default ID when parsing fails.</param>
    /// <returns>
    /// False for null, the empty GUID, any other GUID format (<c>"N"</c>, braces, padding, <c>0x</c> or <c>+</c>
    /// prefixed groups) or anything that is not a GUID.
    /// </returns>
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
        // The shape check keeps the rule exact: Guid.TryParseExact(s, "D") also trims white space and accepts groups
        // prefixed with 0x or +, which Utf8JsonReader.GetGuid (JSON values) rejects.
        if (s is not null
            && StronglyTypedId.HasGuidDFormatShape(s)
            && Guid.TryParseExact(s, "D", out var value)
            && value != Guid.Empty)
        {
            result = TSelf.From(value);
            return true;
        }

        result = default;
        return false;
    }

    static TSelf IParsable<TSelf>.Parse(string s, IFormatProvider? provider)
    {
        ArgumentNullException.ThrowIfNull(s);
        return TryParse(s, provider, out var result)
            ? result
            : throw new FormatException($"'{s}' is not a {typeof(TSelf).Name}: expected a non-empty GUID in the \"D\" format.");
    }

    static bool IParsable<TSelf>.TryParse(
        [NotNullWhen(true)] string? s,
        IFormatProvider? provider,
        [MaybeNullWhen(false)] out TSelf result) =>
        TryParse(s, provider, out result);
}
