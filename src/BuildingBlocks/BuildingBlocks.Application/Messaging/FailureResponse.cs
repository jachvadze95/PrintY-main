using BuildingBlocks.Domain.Results;
using Wolverine;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Builds the response a short-circuiting middleware hands back to <c>IMessageBus.InvokeAsync</c>: a failed
/// <typeparamref name="TResponse"/>. The pipeline policy guarantees the handler returns <see cref="Result"/> or
/// <see cref="Result{T}"/>.
/// </summary>
internal static class FailureResponse<TResponse>
    where TResponse : Result
{
    private static readonly Func<Error, Result> _factory = CreateFactory();

    public static OutgoingMessages For(Error error) => [_factory(error)];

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
