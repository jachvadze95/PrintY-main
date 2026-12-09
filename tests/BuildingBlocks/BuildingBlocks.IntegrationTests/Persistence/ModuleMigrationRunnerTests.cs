using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Testcontainers.PostgreSql;
using Wolverine;

namespace BuildingBlocks.IntegrationTests.Persistence;

/// <summary>
/// The startup migration runner added by <c>AddMessagingHost</c> applies every module DbContext's migrations only when
/// <c>Database:MigrateOnStartup</c> is true. Each test starts a module host on its own database.
/// </summary>
public sealed class ModuleMigrationRunnerTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _postgres.StartAsync();

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task Migrations_run_at_startup_when_MigrateOnStartup_is_true()
    {
        var connectionString = await CreateDatabaseAsync("migrate_on");

        await RunHostAsync(connectionString, migrateOnStartup: "true");

        Assert.True(await TableExistsAsync(connectionString, "ledger.entries"));
        Assert.True(await TableExistsAsync(connectionString, $"ledger.{ModulePersistenceExtensions.MigrationsHistoryTable}"));
    }

    [Fact]
    public async Task Migrations_do_not_run_when_MigrateOnStartup_is_not_set()
    {
        var connectionString = await CreateDatabaseAsync("migrate_unset");

        await RunHostAsync(connectionString, migrateOnStartup: null);

        Assert.False(await TableExistsAsync(connectionString, "ledger.entries"));
    }

    [Fact]
    public async Task Migrations_do_not_run_when_MigrateOnStartup_is_false()
    {
        var connectionString = await CreateDatabaseAsync("migrate_off");

        await RunHostAsync(connectionString, migrateOnStartup: "false");

        Assert.False(await TableExistsAsync(connectionString, "ledger.entries"));
    }

    [Fact]
    public async Task A_failing_migration_stops_host_startup()
    {
        var connectionString = await CreateDatabaseAsync("migrate_broken");

        await Assert.ThrowsAsync<PostgresException>(() => RunHostAsync<BrokenDbContext>(connectionString, "true", BrokenDbContext.Schema));
    }

    private Task RunHostAsync(string connectionString, string? migrateOnStartup) =>
        RunHostAsync<LedgerDbContext>(connectionString, migrateOnStartup, LedgerDbContext.Schema);

    private async Task RunHostAsync<TDbContext>(string connectionString, string? migrateOnStartup, string schema)
        where TDbContext : DbContext
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Database:MigrateOnStartup"] = migrateOnStartup });
        builder.UseWolverine(opts =>
        {
            opts.Durability.Mode = DurabilityMode.Solo;
            opts.AddMessagingHost(connectionString);
            opts.AddModulePipeline(typeof(TDbContext).Assembly);
            opts.AddModuleDbContext<TDbContext>(connectionString, schema, typeof(TDbContext).Assembly);
        });

        using var host = builder.Build();
        await host.StartAsync(_ct);
        await host.StopAsync(_ct);
    }

    private async Task<string> CreateDatabaseAsync(string name)
    {
        await using (var connection = new NpgsqlConnection(_postgres.GetConnectionString()))
        {
            await connection.OpenAsync(_ct);
            await using var command = new NpgsqlCommand($"create database {name}", connection);
            await command.ExecuteNonQueryAsync(_ct);
        }

        return new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString()) { Database = name }.ConnectionString;
    }

    private async Task<bool> TableExistsAsync(string connectionString, string table)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(_ct);
        await using var command = new NpgsqlCommand("select to_regclass(@table) is not null", connection);
        command.Parameters.AddWithValue("table", table);
        return (bool)(await command.ExecuteScalarAsync(_ct))!;
    }
}

/// <summary>A module DbContext whose only migration creates <c>ledger.entries</c>; no model, so no snapshot.</summary>
public sealed class LedgerDbContext(DbContextOptions<LedgerDbContext> options) : DbContext(options)
{
    public const string Schema = "ledger";

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning));

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema);
}

[DbContext(typeof(LedgerDbContext))]
[Migration("20261209000000_CreateEntries")]
public sealed class CreateEntries : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(LedgerDbContext.Schema);
        migrationBuilder.CreateTable(
            name: "entries",
            schema: LedgerDbContext.Schema,
            columns: table => new { id = table.Column<Guid>(type: "uuid", nullable: false) },
            constraints: table => table.PrimaryKey("pk_entries", entry => entry.id));
    }
}

/// <summary>A module DbContext whose only migration runs invalid SQL.</summary>
public sealed class BrokenDbContext(DbContextOptions<BrokenDbContext> options) : DbContext(options)
{
    public const string Schema = "broken";

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning));

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema);
}

[DbContext(typeof(BrokenDbContext))]
[Migration("20261209000000_Broken")]
public sealed class Broken : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("select * from no_such_table");
}
