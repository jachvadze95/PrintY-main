using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;

namespace BuildingBlocks.Domain.Results;

/// <summary>
/// An expected failure: a stable machine-readable <see cref="Code"/> (e.g. <c>Printer.NotFound</c>),
/// a human-readable <see cref="Message"/> and a <see cref="Type"/>.
/// Equality is by value: code, message, type and the contents of <see cref="FieldErrors"/>.
/// </summary>
[SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Justification = "Error is the agreed domain term (coding.md rule 6); the code base is C# only.")]
public sealed record Error
{
    private static readonly IReadOnlyDictionary<string, string[]> _noFieldErrors =
        FrozenDictionary<string, string[]>.Empty;

    private Error(string code, string message, ErrorType type, IReadOnlyDictionary<string, string[]>? fieldErrors)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Code = code;
        Message = message;
        Type = type;
        FieldErrors = fieldErrors is null || fieldErrors.Count == 0
            ? _noFieldErrors
            : fieldErrors.ToFrozenDictionary(e => e.Key, e => e.Value.ToArray(), StringComparer.Ordinal);
    }

    public string Code { get; }

    public string Message { get; }

    public ErrorType Type { get; }

    /// <summary>Per-field validation messages; empty unless <see cref="Type"/> is <see cref="ErrorType.Validation"/>.</summary>
    /// <remarks>
    /// The message arrays are read-only by convention: the error holds its own copies, but an array cannot be made
    /// immutable, so never write to one. Equality ignores the order of the fields and compares each field's messages
    /// in order.
    /// </remarks>
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; }

    public static Error Failure(string code, string message) => new(code, message, ErrorType.Failure, null);

    public static Error Validation(string code, string message, IReadOnlyDictionary<string, string[]>? fieldErrors = null) =>
        new(code, message, ErrorType.Validation, fieldErrors);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound, null);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict, null);

    public static Error Forbidden(string code, string message) => new(code, message, ErrorType.Forbidden, null);

    public static Error Unauthorized(string code, string message) => new(code, message, ErrorType.Unauthorized, null);

    public bool Equals(Error? other) =>
        other is not null
        && Code == other.Code
        && Message == other.Message
        && Type == other.Type
        && FieldErrors.Count == other.FieldErrors.Count
        && FieldErrors.All(e => other.FieldErrors.TryGetValue(e.Key, out var messages) && e.Value.SequenceEqual(messages));

    public override int GetHashCode() => HashCode.Combine(Code, Message, Type, FieldErrors.Count);
}
