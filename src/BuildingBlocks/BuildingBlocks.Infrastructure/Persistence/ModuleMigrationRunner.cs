using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Applies the EF Core migrations of every module DbContext (<see cref="ModulePersistenceExtensions.AddModuleDbContext{TDbContext}"/>)
/// at startup, only when <see cref="SettingKey"/> is true: locally through the AppHost and in integration tests. It is
/// the host's first hosted service, so the migrations finish before Wolverine starts listening or recovers persisted
/// messages, and a failing migration stops startup. The
/// default is false, so the build-time OpenAPI run and Production never connect here; how Production applies
/// migrations is decided with the deploy work. Two instances starting together could race on a migration, which is
/// accepted on one host (ADR 0009).
/// </summary>
internal sealed partial class ModuleMigrationRunner(
    IServiceProvider services,
    IConfiguration configuration,
    IReadOnlyCollection<Type> dbContextTypes,
    ILogger<ModuleMigrationRunner> logger) : IHostedService
{
    public const string SettingKey = "Database:MigrateOnStartup";

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!configuration.GetValue<bool>(SettingKey))
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        foreach (var type in dbContextTypes)
        {
            var db = (DbContext)scope.ServiceProvider.GetRequiredService(type);
            await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
            Migrated(logger, type.Name);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Applied the migrations of {DbContext}")]
    private static partial void Migrated(ILogger logger, string dbContext);
}
