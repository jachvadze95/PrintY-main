using BuildingBlocks.Domain.Results;
using FluentValidation;
using JasperFx;
using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Frames;
using JasperFx.Core.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using Wolverine.Configuration;
using Wolverine.Middleware;
using Wolverine.Runtime.Handlers;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Adds the pipeline to every handler chain of the host, outermost first: logging, performance, the pipeline scope
/// (unhandled exception logging, and the end-of-handler logs in a finally block), authorization (messages with
/// <see cref="RequiresAuthorizationAttribute"/>) and validation (messages with a registered <see cref="IValidator{T}"/>).
/// Every <see cref="Result"/> a handler returns is completed by <see cref="ResultCompletion"/> instead of being cascaded.
/// </summary>
internal sealed class MessagingPipelinePolicy(IServiceCollection services) : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ResultCompletion.EnsureSupported();
        foreach (var chain in chains)
        {
            Apply(chain, rules);
        }
    }

    private void Apply(HandlerChain chain, GenerationRules rules)
    {
        var messageType = chain.MessageType;
        var requiresAuthorization = messageType.IsDefined(typeof(RequiresAuthorizationAttribute), inherit: true);
        var validatorType = typeof(IValidator<>).MakeGenericType(messageType);
        var hasValidator = services.Any(d => d.ServiceType == validatorType);

        var frames = new List<Frame>
        {
            new MethodCall(typeof(LoggingMiddleware), nameof(LoggingMiddleware.Before)),
            new MethodCall(typeof(PerformanceMiddleware), nameof(PerformanceMiddleware.Before)),
            new PipelineScopeFrame(),
        };

        if (requiresAuthorization || hasValidator)
        {
            var responseType = ResultResponseType(chain);

            if (requiresAuthorization)
            {
                var middleware = typeof(AuthorizationMiddleware<,>).MakeGenericType(messageType, responseType);
                AddShortCircuit(frames, chain, rules, new MethodCall(middleware, "Before"), "authorizationOutgoing");
            }

            if (hasValidator)
            {
                var middleware = typeof(ValidationMiddleware<,>).MakeGenericType(messageType, responseType);
                AddShortCircuit(frames, chain, rules, new MethodCall(middleware, "BeforeAsync"), "validationOutgoing");
            }
        }

        chain.Middleware.InsertRange(0, frames);

        foreach (var result in chain.Handlers.SelectMany(h => h.Creates).Where(v => typeof(Result).IsAssignableFrom(v.VariableType)))
        {
            result.UseReturnAction(v => new ResultCompletionFrame(v), "Result is a response, never a cascaded message");
        }
    }

    private static void AddShortCircuit(
        List<Frame> frames, HandlerChain chain, GenerationRules rules, MethodCall call, string outgoingName)
    {
        frames.Add(call);
        foreach (var outgoing in call.Creates.Where(v => v.VariableType == typeof(OutgoingMessages)))
        {
            outgoing.OverrideName(outgoingName);
            frames.Add(new CaptureCascadingMessages(outgoing));
        }

        if (rules.TryFindContinuationHandler(chain, call, out var continuation))
        {
            frames.Add(continuation!);
        }
    }

    /// <summary>
    /// The <see cref="Result"/> type every handler of the chain returns (Task/ValueTask unwrapped; for a cascading
    /// tuple, its Result element). Throws at startup otherwise: a denied or invalid message must reach the caller as
    /// a failed Result, never as an apparent success (docs/standards/coding.md, rule 6). With several handlers for one
    /// message, the failure is built as the first handler's Result type, so only that type reaches the caller.
    /// </summary>
    private static Type ResultResponseType(HandlerChain chain)
    {
        var responseTypes = chain.Handlers.Select(h => (Handler: h, Response: ResultTypeOf(h.Method.ReturnType))).ToArray();
        var invalid = responseTypes.FirstOrDefault(r => r.Response is null);
        if (responseTypes.Length == 0 || invalid.Handler is not null)
        {
            var handler = invalid.Handler is null
                ? "no handler"
                : $"{invalid.Handler.HandlerType.FullNameInCode()}.{invalid.Handler.Method.Name}";
            throw new InvalidOperationException(
                $"Message {chain.MessageType.FullNameInCode()} requires authorization or has a validator, but {handler} " +
                "does not return Result or Result<T>. Authorization and validation failures must reach the caller as a failed Result.");
        }

        return responseTypes[0].Response!;
    }

    private static Type? ResultTypeOf(Type returnType)
    {
        if (returnType.IsGenericType
            && (returnType.GetGenericTypeDefinition() == typeof(Task<>)
                || returnType.GetGenericTypeDefinition() == typeof(ValueTask<>)))
        {
            returnType = returnType.GetGenericArguments()[0];
        }

        if (typeof(Result).IsAssignableFrom(returnType))
        {
            return returnType;
        }

        var isTuple = returnType.IsGenericType && returnType.FullName!.StartsWith("System.ValueTuple`", StringComparison.Ordinal);
        return isTuple ? returnType.GetGenericArguments().FirstOrDefault(typeof(Result).IsAssignableFrom) : null;
    }
}
