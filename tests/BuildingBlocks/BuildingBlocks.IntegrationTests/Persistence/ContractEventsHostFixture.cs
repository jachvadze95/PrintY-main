using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Serialization;
using BuildingBlocks.IntegrationTests.Gadgets;
using Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;
using Wolverine;
using Wolverine.Runtime;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>
/// The widgets and gadgets modules on one host that registers every <c>src/Contracts</c> event, as the product hosts
/// do (<see cref="IntegrationEventExtensions.AddIntegrationEvents"/>). Shared by a test class.
/// </summary>
public sealed class ContractEventsHostFixture : IAsyncLifetime
{
    public static IReadOnlyList<Type> Events { get; } =
    [
        .. typeof(IIntegrationEvent).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IIntegrationEvent).IsAssignableFrom(type)),
    ];

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public IHost Host { get; private set; } = null!;

    public IWolverineRuntime Runtime => Host.Services.GetRequiredService<IWolverineRuntime>();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        var connectionString = _postgres.GetConnectionString();

        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.UseWolverine(opts =>
        {
            opts.Durability.Mode = DurabilityMode.Solo;
            // Recovery of stored incoming envelopes runs on this timer (5 s by default).
            opts.Durability.ScheduledJobPollingTime = TimeSpan.FromMilliseconds(250);
            opts.AddMessagingHost(connectionString);
            opts.AddIntegrationEvents(Events);
            opts.AddModulePipeline(typeof(WidgetsDbContext).Assembly);
            opts.AddModuleDbContext<WidgetsDbContext>(connectionString, WidgetsDbContext.Schema, typeof(WidgetsDbContext).Assembly);
            opts.AddModulePipeline(typeof(GadgetsDbContext).Assembly);
            opts.AddModuleDbContext<GadgetsDbContext>(connectionString, GadgetsDbContext.Schema, typeof(GadgetsDbContext).Assembly);
        });

        Host = builder.Build();
        await CreateTablesAsync<WidgetsDbContext>();
        await CreateTablesAsync<GadgetsDbContext>();
        await Host.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Host.StopAsync();
        Host.Dispose();
        await _postgres.DisposeAsync();
    }

    private async Task CreateTablesAsync<TDbContext>()
        where TDbContext : DbContext
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();
        await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    }
}
