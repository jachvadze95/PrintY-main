using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;

namespace BuildingBlocks.Application.Messaging;

public static class MessagingPipelineExtensions
{
    /// <summary>
    /// Registers a module with Wolverine: discovers its handlers, registers its FluentValidation validators and
    /// adds the BuildingBlocks middleware pipeline.
    /// </summary>
    /// <remarks>
    /// The pipeline is host-wide: it is added once, whatever the number of modules, and applies to every handler
    /// chain of the host, not only to <paramref name="moduleAssembly"/>. <paramref name="configure"/> also changes
    /// the host-wide <see cref="MessagingPipelineOptions"/>; when several modules pass it, the calls run in
    /// registration order and the last value set wins. Startup fails if a message with
    /// <see cref="RequiresAuthorizationAttribute"/> or a validator is handled by a handler that does not return
    /// <c>Result</c> / <c>Result&lt;T&gt;</c> (optionally in a Task, ValueTask or cascading tuple).
    /// </remarks>
    public static WolverineOptions AddModulePipeline(
        this WolverineOptions options,
        Assembly moduleAssembly,
        Action<MessagingPipelineOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(moduleAssembly);

        options.Discovery.IncludeAssembly(moduleAssembly);
        AddValidators(options.Services, moduleAssembly);

        if (configure is not null)
        {
            options.Services.Configure(configure);
        }

        if (!options.Policies.OfType<MessagingPipelinePolicy>().Any())
        {
            options.Services.TryAddSingleton(TimeProvider.System);
            options.Services.AddOptions<MessagingPipelineOptions>()
                .Validate(o => o.SlowHandlerThreshold > TimeSpan.Zero, "SlowHandlerThreshold must be positive.")
                .ValidateOnStart();
            options.Policies.Add(new MessagingPipelinePolicy(options.Services));
        }

        return options;
    }

    private static void AddValidators(IServiceCollection services, Assembly assembly)
    {
        var registrations = assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsGenericTypeDefinition: false })
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValidator<>))
                .Select(i => ServiceDescriptor.Scoped(i, t)));

        foreach (var registration in registrations)
        {
            services.TryAddEnumerable(registration);
        }
    }
}
