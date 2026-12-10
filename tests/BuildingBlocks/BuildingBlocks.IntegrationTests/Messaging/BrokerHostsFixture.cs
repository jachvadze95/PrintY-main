using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Serialization;
using BuildingBlocks.IntegrationTests.Gadgets;
using BuildingBlocks.IntegrationTests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Wolverine;
using Wolverine.Runtime;

namespace BuildingBlocks.IntegrationTests.Messaging;

/// <summary>
/// Two module hosts on one RabbitMQ broker, wired as PrintX and PrintY are (<see cref="IntegrationEventBroker.PrintX"/>,
/// <see cref="IntegrationEventBroker.PrintY"/>), each with its own database and the widgets and gadgets modules, and
/// every <c>src/Contracts</c> event registered. Shared by a test class.
/// </summary>
public sealed class BrokerHostsFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-alpine").Build();

    public IHost PrintX { get; private set; } = null!;

    public IHost PrintY { get; private set; } = null!;

    /// <summary>The broker's AMQP URI, for tests that read the broker directly.</summary>
    public string BrokerConnectionString => _rabbitMq.GetConnectionString();

    /// <summary>The connection string of a host's database, <c>printx</c> or <c>printy</c>, for tests that read it directly.</summary>
    public string DatabaseConnectionString(string database) =>
        new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString()) { Database = database }.ConnectionString;

    public static IWolverineRuntime Runtime(IHost host) => host.Services.GetRequiredService<IWolverineRuntime>();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());
        PrintX = await StartHostAsync("printx", IntegrationEventBroker.PrintX);
        PrintY = await StartHostAsync("printy", IntegrationEventBroker.PrintY);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var host in new[] { PrintX, PrintY }.OfType<IHost>())
        {
            await host.StopAsync();
            host.Dispose();
        }

        await _rabbitMq.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private async Task<IHost> StartHostAsync(string database, IntegrationEventBroker broker)
    {
        await using (var connection = new NpgsqlConnection(_postgres.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE {database}", connection);
            await command.ExecuteNonQueryAsync();
        }

        var connectionString = DatabaseConnectionString(database);
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.UseWolverine(opts =>
        {
            opts.Durability.Mode = DurabilityMode.Solo;
            opts.Durability.ScheduledJobPollingTime = TimeSpan.FromMilliseconds(250);
            opts.AddMessagingHost(connectionString);
            opts.AddIntegrationEvents(ContractEventsHostFixture.Events);
            opts.AddIntegrationEventBroker(_rabbitMq.GetConnectionString(), broker);
            opts.AddModulePipeline(typeof(WidgetsDbContext).Assembly);
            opts.AddModuleDbContext<WidgetsDbContext>(connectionString, WidgetsDbContext.Schema, typeof(WidgetsDbContext).Assembly);
            opts.AddModulePipeline(typeof(GadgetsDbContext).Assembly);
            opts.AddModuleDbContext<GadgetsDbContext>(connectionString, GadgetsDbContext.Schema, typeof(GadgetsDbContext).Assembly);
        });

        var host = builder.Build();
        await CreateTablesAsync<WidgetsDbContext>(host);
        await CreateTablesAsync<GadgetsDbContext>(host);
        await host.StartAsync();
        return host;
    }

    private static async Task CreateTablesAsync<TDbContext>(IHost host)
        where TDbContext : DbContext
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();
        await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    }
}
