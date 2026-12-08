using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.IntegrationTests.Gadgets;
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

/// <summary>
/// One PostgreSQL container and one Wolverine host with two modules, each in its own assembly and schema:
/// widgets (this assembly) and gadgets (BuildingBlocks.IntegrationTests.Gadgets). Shared by a test class.
/// </summary>
public sealed class WidgetsHostFixture : IAsyncLifetime
{
    /// <summary>Generous for a cold CI runner: runtime code generation plus the first database round trips.</summary>
    public static readonly TimeSpan TrackingTimeout = TimeSpan.FromSeconds(30);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public IHost Host { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        var connectionString = _postgres.GetConnectionString();

        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.UseWolverine(opts =>
        {
            opts.Durability.Mode = DurabilityMode.Solo;
            opts.AddMessagingHost(connectionString);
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

    /// <summary>Status of an envelope in the widgets module's inbox table, or null when it has no row for it.</summary>
    public Task<object?> WidgetsInboxStatusAsync(Guid envelopeId, CancellationToken ct) =>
        ScalarAsync("select status from widgets.wolverine_incoming_envelopes where id = @id", envelopeId, ct);

    /// <summary>
    /// The serialized message (UTF-8 JSON) of an envelope stored in the widgets module's inbox table, read from the
    /// stored binary envelope with Wolverine's envelope reader.
    /// </summary>
    public async Task<string> WidgetsInboxMessageJsonAsync(Guid envelopeId, CancellationToken ct)
    {
        var body = (byte[])(await ScalarAsync(
            "select body from widgets.wolverine_incoming_envelopes where id = @id", envelopeId, ct))!;
        return System.Text.Encoding.UTF8.GetString(Wolverine.Runtime.Serialization.EnvelopeSerializer.Deserialize(body).Data!);
    }

    /// <summary>Number of envelopes with this id in the gadgets module's inbox table.</summary>
    public Task<object?> GadgetsInboxCountAsync(Guid envelopeId, CancellationToken ct) =>
        ScalarAsync("select count(*) from gadgets.wolverine_incoming_envelopes where id = @id", envelopeId, ct);

    /// <summary>Number of claims for this event id in the gadgets module's own deduplication table.</summary>
    public Task<object?> GadgetsDeduplicationCountAsync(Guid eventId, CancellationToken ct) =>
        ScalarAsync("select count(*) from gadgets.wolverine_deduplication_hashed where deduplication_id = @id::text", eventId, ct);

    /// <summary>Number of claims for this event id in the widgets module's deduplication table.</summary>
    public Task<object?> WidgetsDeduplicationCountAsync(Guid eventId, CancellationToken ct) =>
        ScalarAsync("select count(*) from widgets.wolverine_deduplication_hashed where deduplication_id = @id::text", eventId, ct);

    public Task<int> ReceiptCountAsync(Guid widgetId, CancellationToken ct) =>
        QueryAsync<WidgetsDbContext, int>(db => db.Receipts.CountAsync(r => r.WidgetId == widgetId, ct));

    public Task<int> ShippedReceiptCountAsync(Guid widgetId, CancellationToken ct) =>
        QueryAsync<GadgetsDbContext, int>(db => db.Receipts.CountAsync(r => r.WidgetId == widgetId, ct));

    public Task<int> InspectedReceiptCountAsync(Guid widgetId, CancellationToken ct) =>
        QueryAsync<GadgetsDbContext, int>(db => db.InspectedReceipts.CountAsync(r => r.WidgetId == widgetId, ct));

    public Task<int> WidgetsPingReceiptCountAsync(Guid widgetId, CancellationToken ct) =>
        QueryAsync<WidgetsDbContext, int>(db => db.PingReceipts.CountAsync(r => r.WidgetId == widgetId, ct));

    public Task<int> GadgetsPingReceiptCountAsync(Guid widgetId, CancellationToken ct) =>
        QueryAsync<GadgetsDbContext, int>(db => db.PingReceipts.CountAsync(r => r.WidgetId == widgetId, ct));

    /// <summary>Claims in the widgets module's deduplication table whose stored id contains this event id.</summary>
    public Task<object?> WidgetsClaimsContainingAsync(Guid eventId, CancellationToken ct) =>
        ScalarAsync("select count(*) from widgets.wolverine_deduplication_hashed where strpos(deduplication_id, @id::text) > 0", eventId, ct);

    /// <summary>Claims in the gadgets module's deduplication table whose stored id contains this event id.</summary>
    public Task<object?> GadgetsClaimsContainingAsync(Guid eventId, CancellationToken ct) =>
        ScalarAsync("select count(*) from gadgets.wolverine_deduplication_hashed where strpos(deduplication_id, @id::text) > 0", eventId, ct);

    public Task<bool> WidgetExistsAsync(Guid widgetId, CancellationToken ct) =>
        QueryAsync<WidgetsDbContext, bool>(db => db.Widgets.AnyAsync(w => w.Id == widgetId, ct));

    /// <summary>Runs <paramref name="work"/> on a fresh widgets DbContext in its own scope (no shared change tracker).</summary>
    public Task<T> WithWidgetsDbAsync<T>(Func<WidgetsDbContext, Task<T>> work) => QueryAsync(work);

    /// <summary>PostgreSQL data type of a column in the widgets schema, e.g. <c>uuid</c>.</summary>
    public async Task<object?> WidgetsColumnTypeAsync(string table, string column, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand(
            "select data_type from information_schema.columns where table_schema = 'widgets' and table_name = @table and column_name = @column",
            connection);
        command.Parameters.AddWithValue("table", table);
        command.Parameters.AddWithValue("column", column);
        return await command.ExecuteScalarAsync(ct);
    }

    private async Task CreateTablesAsync<TDbContext>()
        where TDbContext : DbContext
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();
        await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    }

    private async Task<T> QueryAsync<TDbContext, T>(Func<TDbContext, Task<T>> query)
        where TDbContext : DbContext
    {
        await using var scope = Host.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<TDbContext>());
    }

    private async Task<object?> ScalarAsync(string sql, Guid id, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync(ct);
#pragma warning disable CA2100 // Callers pass constant SQL; the value is a parameter.
        await using var command = new NpgsqlCommand(sql, connection);
#pragma warning restore CA2100
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteScalarAsync(ct);
    }
}
