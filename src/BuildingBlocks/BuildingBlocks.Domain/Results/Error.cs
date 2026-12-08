using System.Diagnostics.CodeAnalysis;

namespace BuildingBlocks.Domain.Results;

/// <summary>
/// An expected failure: a stable machine-readable <see cref="Code"/> (e.g. <c>Printer.NotFound</c>),
/// a human-readable <see cref="Message"/> and a <see cref="Type"/>.
/// </summary>
[SuppressMessage(
    "Naming",
    "CA1716:Identifiers should not match keywords",
    Justification = "Error is the agreed domain term (coding.md rule 6); the code base is C# only.")]
public sealed record Error
{
    private Error(string code, string message, ErrorType type, IReadOnlyDictionary<string, string[]>? fieldErrors)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Code = code;
        Message = message;
        Type = type;
        FieldErrors = fieldErrors ?? new Dictionary<string, string[]>();
    }

    public string Code { get; }

    public string Message { get; }

    public ErrorType Type { get; }

    /// <summary>Per-field validation messages; empty unless <see cref="Type"/> is <see cref="ErrorType.Validation"/>.</summary>
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; }

    public static Error Failure(string code, string message) => new(code, message, ErrorType.Failure, null);

    public static Error Validation(string code, string message, IReadOnlyDictionary<string, string[]>? fieldErrors = null) =>
        new(code, message, ErrorType.Validation, fieldErrors);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound, null);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict, null);

    public static Error Forbidden(string code, string message) => new(code, message, ErrorType.Forbidden, null);

    public static Error Unauthorized(string code, string message) => new(code, message, ErrorType.Unauthorized, null);
}
