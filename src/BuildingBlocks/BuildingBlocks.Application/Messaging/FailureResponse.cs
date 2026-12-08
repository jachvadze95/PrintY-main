using BuildingBlocks.Domain.Results;
using Wolverine;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Builds the response a short-circuiting middleware hands back to <c>IMessageBus.InvokeAsync</c>:
/// a failed <see cref="Result"/> / <see cref="Result{T}"/> when the handler returns one, nothing otherwise.
/// </summary>
internal static class FailureResponse<TResponse>
{
    private static readonly Func<Error, object>? _factory = CreateFactory();

    public static OutgoingMessages For(Error error)
    {
        var messages = new OutgoingMessages();
        if (_factory is not null)
        {
            messages.Add(_factory(error));
        }

        return messages;
    }

    private static Func<Error, object>? CreateFactory()
    {
        var type = typeof(TResponse);
        if (type == typeof(Result))
        {
            return Result.Failure;
        }

        if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(Result<>))
        {
            return null;
        }

        var failure = typeof(Result).GetMethods()
            .Single(m => m.Name == nameof(Result.Failure) && m.IsGenericMethodDefinition)
            .MakeGenericMethod(type.GetGenericArguments()[0]);

        return error => failure.Invoke(null, [error])!;
    }
}
