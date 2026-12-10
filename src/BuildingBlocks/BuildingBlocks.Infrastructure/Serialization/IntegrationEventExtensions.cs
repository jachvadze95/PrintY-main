using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace BuildingBlocks.Infrastructure.Serialization;

public static class IntegrationEventExtensions
{
    /// <summary>
    /// Registers a host's integration events: each one's Wolverine message type name is its
    /// <c>public const string MessageType</c> (ADR 0016), and the host's <see cref="ModuleMessageSerializer"/> writes and
    /// reads it with <see cref="IntegrationJson.Options"/>. Requires <c>AddMessagingHost</c> first. Startup fails when a
    /// type has no <c>MessageType</c> constant or two types share one.
    /// </summary>
    /// <remarks>
    /// Routing is unchanged: events keep Wolverine's local routing (one queue per handler under
    /// <c>MultipleHandlerBehavior.Separated</c>) until <c>AddIntegrationEventBroker</c> routes
    /// <see cref="IntegrationEventTypes"/>, the explicit list, to RabbitMQ; nothing else is routed to a broker, and never
    /// by convention, namespace or assembly.
    /// </remarks>
    public static WolverineOptions AddIntegrationEvents(this WolverineOptions options, IEnumerable<Type> eventTypes)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(eventTypes);

        var registry = FindRegistry(options)
            ?? throw new InvalidOperationException(
                $"Call {nameof(ModulePersistenceExtensions.AddMessagingHost)} before {nameof(AddIntegrationEvents)}.");

        var names = new Dictionary<Type, string>();
        foreach (var type in eventTypes.Distinct())
        {
            var name = IntegrationEventRegistry.MessageTypeOf(type);
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidOperationException(
                    $"Integration event {type.FullName} has no public const string {IntegrationEventRegistry.MessageTypeField}.");
            }

            var sibling = names.FirstOrDefault(pair => pair.Value == name).Key ?? IntegrationEventNaming.OtherTypeNamed(name, type);
            if (sibling is not null)
            {
                throw new InvalidOperationException(
                    $"Integration events {sibling.FullName} and {type.FullName} share the {IntegrationEventRegistry.MessageTypeField} '{name}'.");
            }

            names.Add(type, name);
        }

        IntegrationEventNaming.Register(names);
        foreach (var (type, name) in names)
        {
            registry.Add(type, name);
            options.RegisterMessageType(type, name);
        }

        return options;
    }

    /// <summary>The integration events registered with <see cref="AddIntegrationEvents"/> for this host.</summary>
    public static IReadOnlyCollection<Type> IntegrationEventTypes(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return FindRegistry(options)?.Types ?? [];
    }

    internal static IntegrationEventRegistry? FindRegistry(WolverineOptions options) =>
        options.Services.FirstOrDefault(d => d.ServiceType == typeof(IntegrationEventRegistry))
            ?.ImplementationInstance as IntegrationEventRegistry;
}
