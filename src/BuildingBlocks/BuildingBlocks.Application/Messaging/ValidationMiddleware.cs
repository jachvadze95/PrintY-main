using System.Diagnostics.CodeAnalysis;
using BuildingBlocks.Domain.Results;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Runs the FluentValidation validators of <typeparamref name="TMessage"/>. Invalid input stops the handler
/// and returns a validation <see cref="Error"/> as the failed <typeparamref name="TResponse"/>; no exception. When no
/// caller awaits the Result, the message is dead-lettered instead (<see cref="MessageRejectedException"/>).
/// </summary>
[SuppressMessage(
    "Design",
    "CA1000:Do not declare static members on generic types",
    Justification = "Wolverine generated code calls the static method on the type closed per handler chain.")]
public static class ValidationMiddleware<TMessage, TResponse>
    where TResponse : Result
{
    public const string ErrorCode = "Validation.Failed";

    public static async Task<(HandlerContinuation, OutgoingMessages)> BeforeAsync(
        TMessage message,
        Envelope envelope,
        IEnumerable<IValidator<TMessage>> validators,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(validators);

        var context = new ValidationContext<TMessage>(message);
        var failures = new List<ValidationFailure>();
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(context, cancellationToken).ConfigureAwait(false);
            failures.AddRange(result.Errors);
        }

        if (failures.Count == 0)
        {
            return (HandlerContinuation.Continue, new OutgoingMessages());
        }

        var fieldErrors = failures
            .GroupBy(f => f.PropertyName, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).ToArray(), StringComparer.Ordinal);

        PipelineLog.ValidationFailed(logger, typeof(TMessage).Name, fieldErrors.Keys);

        var error = Error.Validation(ErrorCode, "One or more validation errors occurred.", fieldErrors);
        return (HandlerContinuation.Stop, FailureResponse<TResponse>.ForCallerOf(envelope, error));
    }
}
