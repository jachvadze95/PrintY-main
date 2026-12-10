using System.Reflection;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Infrastructure.Serialization;
using BuildingBlocks.Testing.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Wolverine.Runtime;

namespace PrintX.Api.IntegrationTests;

/// <summary>
/// The started PrintX.Api host's messaging (#110): every <c>src/Contracts</c> event under its <c>MessageType</c> with
/// IntegrationJson, routed to its broker exchange only (#178), and its modules' Contracts messages routed only to local queues.
/// </summary>
public sealed class MessagingTests(PrintX.Api.IntegrationTests.PrintXApiFactory api)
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

        MessagingGuard.AssertBroker(runtime, ContractEvents.All, IntegrationEventBroker.PrintX);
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
        .. PrintXModules.All.Select(module => Assembly.Load(module.ApplicationAssembly.GetName().Name!.Replace(".Application", ".Contracts", StringComparison.Ordinal))),
    ];
}
