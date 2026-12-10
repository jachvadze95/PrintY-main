using System.Reflection;
using System.Runtime.CompilerServices;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Infrastructure.Serialization;
using Wolverine;
using Wolverine.Runtime;
using Wolverine.Util;

namespace BuildingBlocks.Testing.Hosting;

/// <summary>
/// The messaging guard of a product API (#110; #170 review, O1), run by PrintX.Api and PrintY.Api in their host tests.
/// <list type="bullet">
/// <item>Its one serializer is <see cref="ModuleMessageSerializer"/>, which every integration event uses
/// <c>IntegrationJson</c> through.</item>
/// <item>Each integration event's Wolverine name is its <c>MessageType</c>.</item>
/// <item>The messages in its modules' <c>*.Contracts</c> (in-process queries such as <c>FindOrganization</c>, which
/// check no role) have only local routes, so a broker can never deliver them.</item>
/// <item>With a broker (#178), see <see cref="CheckBroker"/>.</item>
/// </list>
/// </summary>
public static class MessagingGuard
{
    /// <summary>Throws with every problem found, or returns when there is none.</summary>
    public static void Assert(IWolverineRuntime runtime, IEnumerable<Type> integrationEvents, IEnumerable<Assembly> moduleContracts)
    {
        var problems = Check(runtime, integrationEvents, moduleContracts);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Messaging guard failed:\n" + string.Join('\n', problems));
        }
    }

    /// <summary>Every problem found, one line each; empty when the host is wired correctly.</summary>
    public static IReadOnlyList<string> Check(IWolverineRuntime runtime, IEnumerable<Type> integrationEvents, IEnumerable<Assembly> moduleContracts)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(integrationEvents);
        ArgumentNullException.ThrowIfNull(moduleContracts);

        var problems = new List<string>();
        if (runtime.Options.DefaultSerializer is not ModuleMessageSerializer serializer)
        {
            problems.Add($"The default serializer is {runtime.Options.DefaultSerializer.GetType().Name}, not {nameof(ModuleMessageSerializer)}.");
            return problems;
        }

        foreach (var type in integrationEvents)
        {
            var messageType = type.GetField("MessageType", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() as string;
            if (type.ToMessageTypeName() != messageType)
            {
                problems.Add($"{type.FullName} is named '{type.ToMessageTypeName()}', not its MessageType '{messageType}'.");
            }

            if (!serializer.UsesIntegrationJson(type))
            {
                problems.Add($"{type.FullName} is not serialized with IntegrationJson.");
            }
        }

        foreach (var type in ModuleMessages(moduleContracts))
        {
            var message = RuntimeHelpers.GetUninitializedObject(type);
            foreach (var envelope in runtime.RoutingFor(type).RouteForPublish(message, new DeliveryOptions()))
            {
                if (envelope.Destination?.Scheme != "local")
                {
                    problems.Add($"{type.FullName} is routed to {envelope.Destination}, not only to local queues.");
                }
            }
        }

        return problems;
    }

    /// <summary>Throws with every problem <see cref="CheckBroker"/> finds, or returns when there is none.</summary>
    public static void AssertBroker(IWolverineRuntime runtime, IEnumerable<Type> integrationEvents, IntegrationEventBroker broker)
    {
        var problems = CheckBroker(runtime, integrationEvents, broker);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Broker guard failed:\n" + string.Join('\n', problems));
        }
    }

    /// <summary>
    /// The broker routing of a product API (ADR 0016): each integration event the host produces goes to its topic
    /// exchange with its <c>MessageType</c> as the routing key, and nowhere else; an event the other product produces
    /// has no broker route, and every other message the host handles stays local.
    /// </summary>
    public static IReadOnlyList<string> CheckBroker(IWolverineRuntime runtime, IEnumerable<Type> integrationEvents, IntegrationEventBroker broker)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(integrationEvents);
        ArgumentNullException.ThrowIfNull(broker);

        var problems = new List<string>();
        var events = integrationEvents.ToHashSet();
        var produced = events.Where(type => broker.Produces.Contains(type.ToMessageTypeName())).ToHashSet();
        if (produced.Count != broker.Produces.Count)
        {
            problems.Add($"The host registers {produced.Count} of the {broker.Produces.Count} events it produces.");
        }

        foreach (var type in produced)
        {
            var expected = $"rabbitmq://exchange/{broker.PublishExchange} with routing key {type.ToMessageTypeName()}";
            var routes = Routes(runtime, type);
            if (routes.Count != 1 || routes[0] != expected)
            {
                problems.Add($"{type.FullName} is routed to [{string.Join(", ", routes)}], not only to {expected}.");
            }
        }

        foreach (var type in events.Except(produced))
        {
            if (Routes(runtime, type).FirstOrDefault(route => !route.StartsWith("local://", StringComparison.Ordinal)) is { } route)
            {
                problems.Add($"{type.FullName} is produced by the other product but is routed to {route}.");
            }
        }

        var handled = ((WolverineRuntime)runtime).Handlers.Chains.Select(chain => chain.MessageType).Distinct();
        foreach (var type in handled.Where(type => !events.Contains(type)))
        {
            if (Routes(runtime, type).FirstOrDefault(route => !route.StartsWith("local://", StringComparison.Ordinal)) is { } route)
            {
                problems.Add($"{type.FullName} is not an integration event but is routed to {route}.");
            }
        }

        return problems;
    }

    /// <summary>Each publish destination of <paramref name="type"/>, with its routing key when it has one.</summary>
    private static List<string> Routes(IWolverineRuntime runtime, Type type) =>
    [
        .. runtime.RoutingFor(type)
            .RouteForPublish(RuntimeHelpers.GetUninitializedObject(type), new DeliveryOptions())
            .Select(envelope => envelope.TopicName is null ? $"{envelope.Destination}" : $"{envelope.Destination} with routing key {envelope.TopicName}"),
    ];

    /// <summary>The routed messages each module host handles: classes in its modules' Contracts (not IDs, which are structs).</summary>
    public static IReadOnlyList<Type> ModuleMessages(IEnumerable<Assembly> moduleContracts) =>
    [
        .. moduleContracts.SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false } && !type.IsGenericTypeDefinition),
    ];
}
