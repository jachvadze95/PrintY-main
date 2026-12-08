using BuildingBlocks.Domain.Results;
using Wolverine;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Builds the response a short-circuiting middleware hands back to the caller awaiting the message
/// (<c>IMessageBus.InvokeAsync&lt;T&gt;</c> or a request/reply): a failed <typeparamref name="TResponse"/>. The pipeline
/// policy guarantees the handler returns <see cref="Result"/> or <see cref="Result{T}"/>. The factory is a delegate
/// compiled once per closed type, not reflection per call.
/// </summary>
internal static class FailureResponse<TResponse>
    where TResponse : Result
{
    private static readonly Func<Error, Result> _factory = CreateFactory();

    public static OutgoingMessages For(Error error) => [_factory(error)];

    /// <summary>
    /// The failed response for a caller awaiting <paramref name="envelope"/>. With no such caller (the message came
    /// from a queue or transport) there is nobody to return it to, so it throws <see cref="MessageRejectedException"/>
    /// and the message is dead-lettered rather than silently dropped.
    /// </summary>
    public static OutgoingMessages ForCallerOf(Envelope envelope, Error error)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        return ResultCompletion.IsAwaitedByCaller(envelope, typeof(TResponse))
            ? For(error)
            : throw new MessageRejectedException(envelope.MessageType ?? typeof(TResponse).Name, error);
    }

    private static Func<Error, Result> CreateFactory()
    {
        var type = typeof(TResponse);
        if (!type.IsGenericType)
        {
            return Result.Failure;
        }

        var failure = typeof(Result).GetMethods()
            .Single(m => m.Name == nameof(Result.Failure) && m.IsGenericMethodDefinition)
            .MakeGenericMethod(type.GetGenericArguments()[0]);

        return failure.CreateDelegate<Func<Error, Result>>();
    }
}
