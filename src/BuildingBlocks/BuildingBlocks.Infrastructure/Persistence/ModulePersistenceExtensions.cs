using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Persistence.Durability;
using Wolverine.Postgresql;

namespace BuildingBlocks.Infrastructure.Persistence;

public static partial class ModulePersistenceExtensions
{
    /// <summary>Schema of the host-wide Wolverine message store (node and agent bookkeeping, messages sent outside a module).</summary>
    public const string HostSchema = "wolverine";

    /// <summary>Name of the EF Core migrations history table, created in each module's schema.</summary>
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    /// <summary>
    /// Registers a module's <typeparamref name="TDbContext"/> on PostgreSQL with Wolverine's durable outbox and inbox
    /// in the module's own <paramref name="schema"/> (ADR 0003, ADR 0012).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The module gets its own Wolverine message store in <paramref name="schema"/>, enrolled with
    /// <typeparamref name="TDbContext"/>. Every handler in <paramref name="moduleAssembly"/> runs in one transaction
    /// on that DbContext: its changes and the messages it sends or publishes are written together, and the messages
    /// are sent only after the commit. If the handler throws, nothing is written and nothing is sent.
    /// </para>
    /// <para>
    /// Every message received by a module handler is first stored in the module's inbox (durable local queues and
    /// durable listeners), keyed by the message id; a second delivery of the same message is discarded instead of
    /// being handled again.
    /// </para>
    /// <para>
    /// The first call also configures the host once: the main message store in <see cref="HostSchema"/>, EF Core
    /// transactional middleware on every handler that uses a DbContext, and durable local queues, listeners and
    /// senders. The DbContext must set <c>HasDefaultSchema(schema)</c> itself. Wolverine creates its own tables at
    /// startup; the module's EF Core migrations do not contain them.
    /// </para>
    /// </remarks>
    public static WolverineOptions AddModuleDbContext<TDbContext>(
        this WolverineOptions options,
        string connectionString,
        string schema,
        Assembly moduleAssembly)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(moduleAssembly);

        if (!SchemaName().IsMatch(schema) || schema is HostSchema or "public")
        {
            throw new ArgumentException(
                $"Schema '{schema}' must be a lower-case identifier (a-z, 0-9, _) and not '{HostSchema}' or 'public'.",
                nameof(schema));
        }

        var registry = Registry(options.Services);
        if (!registry.Schemas.Add(schema) || !registry.DbContexts.Add(typeof(TDbContext)))
        {
            throw new InvalidOperationException(
                $"Module persistence for schema '{schema}' or DbContext {typeof(TDbContext).Name} is already registered.");
        }

        if (registry.Schemas.Count == 1)
        {
            options.PersistMessagesWithPostgresql(connectionString, HostSchema);
            options.UseEntityFrameworkCoreTransactions();
            options.Policies.AutoApplyTransactions();
            options.Policies.UseDurableLocalQueues();
            options.Policies.UseDurableInboxOnAllListeners();
            options.Policies.UseDurableOutboxOnAllSendingEndpoints();
        }

        options.Services.AddDbContext<TDbContext>(
            db => db.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, schema)),
            optionsLifetime: ServiceLifetime.Singleton);
        options.PersistMessagesWithPostgresql(connectionString, schema, MessageStoreRole.Ancillary).Enroll<TDbContext>();
        options.Policies.UseAncillaryStorageFromAssembly(typeof(TDbContext), moduleAssembly);

        return options;
    }

    private static ModulePersistenceRegistry Registry(IServiceCollection services)
    {
        if (services.FirstOrDefault(d => d.ServiceType == typeof(ModulePersistenceRegistry))?.ImplementationInstance
            is ModulePersistenceRegistry existing)
        {
            return existing;
        }

        var registry = new ModulePersistenceRegistry();
        services.AddSingleton(registry);
        return registry;
    }

    [GeneratedRegex("^[a-z][a-z0-9_]{0,62}$", RegexOptions.CultureInvariant)]
    private static partial Regex SchemaName();

    /// <summary>Modules registered on this host, so a schema or DbContext cannot be registered twice.</summary>
    private sealed class ModulePersistenceRegistry
    {
        public HashSet<string> Schemas { get; } = new(StringComparer.Ordinal);

        public HashSet<Type> DbContexts { get; } = [];
    }
}
