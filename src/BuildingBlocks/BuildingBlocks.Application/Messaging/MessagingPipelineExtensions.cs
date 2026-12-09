using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using Wolverine.ErrorHandling;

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
    /// <c>Result</c> / <c>Result&lt;T&gt;</c> (optionally in a Task, ValueTask or cascading tuple). A message denied or
    /// found invalid while no caller awaits its Result throws <see cref="MessageRejectedException"/> and is moved to the
    /// error queue (dead-lettered) without retries.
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
        var registry = PipelineRegistry(options);
        if (!registry.Assemblies.Contains(moduleAssembly))
        {
            registry.Assemblies.Add(moduleAssembly);
        }

        if (configure is not null)
        {
            options.Services.Configure(configure);
        }

        if (!options.HasModulePipeline())
        {
            options.Services.TryAddSingleton(TimeProvider.System);
            options.Services.AddOptions<MessagingPipelineOptions>()
                .Validate(o => o.SlowHandlerThreshold > TimeSpan.Zero, "SlowHandlerThreshold must be positive.")
                .ValidateOnStart();
            options.Policies.Add(new MessagingPipelinePolicy(options.Services));
            options.OnException<MessageRejectedException>().MoveToErrorQueue();
        }

        return options;
    }

    /// <summary>
    /// Whether <see cref="AddModulePipeline"/> has run for this host. Without it, <see cref="RequiresAuthorizationAttribute"/>
    /// and validators are silently ignored, so module hosts assert it at startup.
    /// </summary>
    public static bool HasModulePipeline(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.Policies.OfType<MessagingPipelinePolicy>().Any();
    }

    /// <summary>
    /// The assemblies passed to <see cref="AddModulePipeline"/> for this host, in registration order and without
    /// duplicates. A host test checks every module's application assembly is among them.
    /// </summary>
    public static IReadOnlyList<Assembly> ModulePipelineAssemblies(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return FindRegistry(options)?.Assemblies.ToList() ?? [];
    }

    private static ModulePipelineRegistry? FindRegistry(WolverineOptions options) =>
        options.Services.FirstOrDefault(d => d.ServiceType == typeof(ModulePipelineRegistry))
            ?.ImplementationInstance as ModulePipelineRegistry;

    private static ModulePipelineRegistry PipelineRegistry(WolverineOptions options)
    {
        if (FindRegistry(options) is { } registry)
        {
            return registry;
        }

        registry = new ModulePipelineRegistry();
        options.Services.AddSingleton(registry);
        return registry;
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

    /// <summary>The assemblies registered with <see cref="AddModulePipeline"/>.</summary>
    private sealed class ModulePipelineRegistry
    {
        public List<Assembly> Assemblies { get; } = [];
    }
}
