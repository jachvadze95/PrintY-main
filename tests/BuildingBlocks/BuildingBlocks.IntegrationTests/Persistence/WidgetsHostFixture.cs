using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Testcontainers.PostgreSql;
using Wolverine;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>One PostgreSQL container and one Wolverine host with the widgets module, shared by a test class.</summary>
public sealed class WidgetsHostFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public IHost Host { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();

        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.UseWolverine(opts =>
        {
            opts.Durability.Mode = DurabilityMode.Solo;
            opts.AddModulePipeline(typeof(WidgetsDbContext).Assembly);
            opts.AddModuleDbContext<WidgetsDbContext>(
                _postgres.GetConnectionString(), WidgetsDbContext.Schema, typeof(WidgetsDbContext).Assembly);
        });

        Host = builder.Build();
        await using (var scope = Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<WidgetsDbContext>();
            await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        }

        await Host.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Host.StopAsync();
        Host.Dispose();
        await _postgres.DisposeAsync();
    }

    /// <summary>Status of an envelope in the widgets module's own inbox table, or null when it has no row for it.</summary>
    public async Task<string?> WidgetsInboxStatusAsync(Guid envelopeId, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand(
            "select status from widgets.wolverine_incoming_envelopes where id = @id", connection);
        command.Parameters.AddWithValue("id", envelopeId);
        return (string?)await command.ExecuteScalarAsync(ct);
    }

    public Task<int> ReceiptCountAsync(Guid widgetId, CancellationToken ct) =>
        QueryAsync(db => db.Receipts.CountAsync(r => r.WidgetId == widgetId, ct));

    public Task<bool> WidgetExistsAsync(Guid widgetId, CancellationToken ct) =>
        QueryAsync(db => db.Widgets.AnyAsync(w => w.Id == widgetId, ct));

    private async Task<T> QueryAsync<T>(Func<WidgetsDbContext, Task<T>> query)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WidgetsDbContext>();
        return await query(db);
    }
}
