using FluentValidation;
using JasperFx;
using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Frames;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using Wolverine.Configuration;
using Wolverine.Middleware;
using Wolverine.Runtime.Handlers;

namespace BuildingBlocks.Application.Messaging;

/// <summary>
/// Adds the pipeline to every handler chain, outermost first: unhandled exception logging, logging,
/// performance, authorization (messages with <see cref="RequiresAuthorizationAttribute"/>) and validation
/// (messages with a registered <see cref="IValidator{T}"/>).
/// </summary>
internal sealed class MessagingPipelinePolicy(IServiceCollection services) : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        foreach (var chain in chains)
        {
            Apply(chain, rules);
        }
    }

    private void Apply(HandlerChain chain, GenerationRules rules)
    {
        var messageType = chain.MessageType;
        var responseType = ResponseType(chain);

        var frames = new List<Frame>
        {
            new UnhandledExceptionFrame(),
            new MethodCall(typeof(LoggingMiddleware), nameof(LoggingMiddleware.Before)),
            new MethodCall(typeof(PerformanceMiddleware), nameof(PerformanceMiddleware.Before)),
        };

        if (messageType.IsDefined(typeof(RequiresAuthorizationAttribute), inherit: true))
        {
            var middleware = typeof(AuthorizationMiddleware<,>).MakeGenericType(messageType, responseType);
            AddShortCircuit(frames, chain, rules, new MethodCall(middleware, "Before"), "authorizationOutgoing");
        }

        var validatorType = typeof(IValidator<>).MakeGenericType(messageType);
        if (services.Any(d => d.ServiceType == validatorType))
        {
            var middleware = typeof(ValidationMiddleware<,>).MakeGenericType(messageType, responseType);
            AddShortCircuit(frames, chain, rules, new MethodCall(middleware, "BeforeAsync"), "validationOutgoing");
        }

        chain.Middleware.InsertRange(0, frames);
        chain.Postprocessors.Insert(0, new MethodCall(typeof(LoggingMiddleware), nameof(LoggingMiddleware.After)));
        chain.Postprocessors.Insert(0, new MethodCall(typeof(PerformanceMiddleware), nameof(PerformanceMiddleware.After)));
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

    /// <summary>The handler's return type with Task/ValueTask unwrapped; <see cref="object"/> when there is none.</summary>
    private static Type ResponseType(HandlerChain chain)
    {
        var returnType = chain.Handlers.FirstOrDefault()?.Method.ReturnType ?? typeof(void);
        if (returnType.IsGenericType
            && (returnType.GetGenericTypeDefinition() == typeof(Task<>)
                || returnType.GetGenericTypeDefinition() == typeof(ValueTask<>)))
        {
            returnType = returnType.GetGenericArguments()[0];
        }

        return returnType == typeof(void) || returnType == typeof(Task) || returnType == typeof(ValueTask)
            ? typeof(object)
            : returnType;
    }
}
