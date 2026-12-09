using System.Reflection;
using System.Runtime.CompilerServices;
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

    /// <summary>The routed messages each module host handles: classes in its modules' Contracts (not IDs, which are structs).</summary>
    public static IReadOnlyList<Type> ModuleMessages(IEnumerable<Assembly> moduleContracts) =>
    [
        .. moduleContracts.SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false } && !type.IsGenericTypeDefinition),
    ];
}
