using System.Reflection;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Infrastructure.Serialization;
using BuildingBlocks.Testing.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Wolverine.Runtime;

namespace PrintY.Api.IntegrationTests;

/// <summary>
/// The started PrintY.Api host's messaging (#110): every <c>src/Contracts</c> event under its <c>MessageType</c> with
/// IntegrationJson, routed to its broker exchange only (#178), and its modules' Contracts messages routed only to local queues.
/// </summary>
public sealed class MessagingTests(PrintY.Api.IntegrationTests.PrintYApiFactory api)
{
    [Fact]
    public void The_host_passes_the_messaging_guard()
    {
        var runtime = api.Services.GetRequiredService<IWolverineRuntime>();

        MessagingGuard.Assert(runtime, ContractEvents.All, ModuleContracts());
    }

    [Fact]
    public void The_host_routes_only_its_contract_events_to_its_broker_exchange()
    {
        var runtime = api.Services.GetRequiredService<IWolverineRuntime>();

        MessagingGuard.AssertBroker(runtime, ContractEvents.All, IntegrationEventBroker.PrintY);
    }

    [Fact]
    public void The_host_registers_every_contract_event_with_Wolverine()
    {
        var options = api.Services.GetRequiredService<IWolverineRuntime>().Options;

        Assert.NotEmpty(ContractEvents.All);
        Assert.Equal(ContractEvents.All.ToHashSet(), options.IntegrationEventTypes().ToHashSet());
    }

    internal static IReadOnlyList<Assembly> ModuleContracts() =>
    [
        .. PrintYModules.All.Select(module => Assembly.Load(module.ApplicationAssembly.GetName().Name!.Replace(".Application", ".Contracts", StringComparison.Ordinal))),
    ];
}

/// <summary>The Fleet queries other modules send in process (no role check) have a local route and no other.</summary>
public sealed class FleetQueryRoutingTests(PrintYApiFactory api)
{
    public static TheoryData<string> Queries => [nameof(Fleet.Contracts.FindOrganization), nameof(Fleet.Contracts.FindSite), nameof(Fleet.Contracts.FindPrinter)];

    [Theory]
    [MemberData(nameof(Queries))]
    public void A_Fleet_query_is_routed_to_a_local_queue_only(string query)
    {
        var type = typeof(Fleet.Contracts.FindOrganization).Assembly.GetType($"Fleet.Contracts.{query}")!;
        var runtime = api.Services.GetRequiredService<IWolverineRuntime>();

        var envelopes = runtime.RoutingFor(type).RouteForPublish(System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type), new Wolverine.DeliveryOptions());

        Assert.NotEmpty(envelopes);
        Assert.All(envelopes, envelope => Assert.Equal("local", envelope.Destination?.Scheme));
    }
}
