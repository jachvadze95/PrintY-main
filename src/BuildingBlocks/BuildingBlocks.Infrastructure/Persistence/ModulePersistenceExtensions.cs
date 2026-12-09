using System.Reflection;
using System.Text.RegularExpressions;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Serialization;
using JasperFx;
using JasperFx.CodeGeneration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Configuration;
using Wolverine.EntityFrameworkCore;
using Wolverine.Persistence.Durability;
using Wolverine.Postgresql;
using Wolverine.Runtime.Handlers;

namespace BuildingBlocks.Infrastructure.Persistence;

public static partial class ModulePersistenceExtensions
{
    /// <summary>Schema of the host's main Wolverine message store (node and agent records, messages sent outside a module).</summary>
    public const string HostSchema = "wolverine";

    /// <summary>Name of the EF Core migrations history table, created in each module's schema.</summary>
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    /// <summary>Name of the message property a consumer deduplicates on (docs/architecture/print-order-flow.md).</summary>
    public const string EventIdProperty = "EventId";

    /// <summary>How long a handled message id stays in the inbox to discard a redelivery of the same envelope.</summary>
    public static readonly TimeSpan InboxRetention = TimeSpan.FromDays(1);

    /// <summary>How long a consumer remembers an <see cref="EventIdProperty"/> it has handled.</summary>
    public static readonly TimeSpan EventDeduplicationWindow = TimeSpan.FromDays(7);

    /// <summary>
    /// Configures the host's durable messaging once, before any <see cref="AddModuleDbContext{TDbContext}"/> call:
    /// the main message store in <see cref="HostSchema"/>, EF Core transactional middleware on every handler that
    /// uses a DbContext, durable local queues, listeners and senders, the deduplication windows, and the
    /// <see cref="EventIdProperty"/> of every outgoing message as its deduplication id, and message serialization that
    /// writes strongly typed IDs as bare GUID strings, as HTTP does. Host startup fails if no module
    /// calls <see cref="MessagingPipelineExtensions.AddModulePipeline"/>, which would silently ignore
    /// <see cref="RequiresAuthorizationAttribute"/> and validators. Also adds the startup migration runner of the
    /// module DbContexts, which runs only when <c>Database:MigrateOnStartup</c> is true (<see cref="ModuleDbContextTypes"/>), as the
    /// first hosted service, so the migrations finish before messaging starts.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Handlers run with <see cref="MultipleHandlerBehavior.Separated"/>: an event consumed by several modules (fan-out)
    /// gets one handler chain and local queue per consuming handler, so each module handles it in its own transaction
    /// on its own DbContext and claims the event id in its own schema. With Wolverine's default (one combined chain)
    /// the host would not start, or one module's transaction and store would run every module's handler without
    /// deduplication.
    /// </para>
    /// <para>
    /// Handled envelope ids are kept for <see cref="InboxRetention"/> and handled event ids for
    /// <see cref="EventDeduplicationWindow"/>. A duplicate arriving later than that is handled again, so handlers must
    /// still be idempotent (docs/standards/coding.md, rule 7).
    /// </para>
    /// <para>
    /// Messages are serialized by the host's one <see cref="ModuleMessageSerializer"/>. Module messages use Wolverine's
    /// default System.Text.Json options (camelCase, case-insensitive reads) plus
    /// <see cref="StronglyTypedIdJsonConverterFactory"/>, so a typed ID in a message is <c>"printerId":"0193a1b2-..."</c>,
    /// not <c>{"value":...}</c>, and an invalid or empty one fails to deserialize. Integration events registered with
    /// <see cref="IntegrationEventExtensions.AddIntegrationEvents"/> use <see cref="IntegrationJson.Options"/>. A host
    /// must not call <c>UseSystemTextJsonForSerialization</c> or set another default serializer afterwards: that would
    /// replace both.
    /// </para>
    /// </remarks>
    public static WolverineOptions AddMessagingHost(this WolverineOptions options, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        if (options.HasMessagingHost())
        {
            throw new InvalidOperationException($"{nameof(AddMessagingHost)} is already called for this host.");
        }

        var registry = new ModulePersistenceRegistry();
        options.Services.AddSingleton(registry);

        // First of all hosted services: hosted services start in registration order, so the migrations finish before
        // Wolverine's runtime starts its listeners and recovers persisted messages whose handlers use the tables.
        options.Services.Insert(0, ServiceDescriptor.Singleton<IHostedService>(services => new ModuleMigrationRunner(
            services,
            services.GetRequiredService<IConfiguration>(),
            registry.DbContexts,
            services.GetRequiredService<ILogger<ModuleMigrationRunner>>())));
        options.MultipleHandlerBehavior = MultipleHandlerBehavior.Separated;
        var integrationEvents = new IntegrationEventRegistry();
        options.Services.AddSingleton(integrationEvents);
        var moduleJson = Wolverine.Runtime.Serialization.SystemTextJsonSerializer.DefaultOptions();
        moduleJson.AddStronglyTypedIdConverters();
        options.DefaultSerializer = new ModuleMessageSerializer(moduleJson, integrationEvents);
        options.PersistMessagesWithPostgresql(connectionString, HostSchema);
        options.UseEntityFrameworkCoreTransactions();
        options.Policies.AutoApplyTransactions();
        options.Policies.UseDurableLocalQueues();
        options.Policies.UseDurableInboxOnAllListeners();
        options.Policies.UseDurableOutboxOnAllSendingEndpoints();
        options.Durability.KeepAfterMessageHandling = InboxRetention;
        options.Durability.MessageDeduplicationMode = MessageDeduplicationMode.CompareByHash;
        options.Durability.DeduplicationWindow = EventDeduplicationWindow;
        options.MessageDeduplication.ByMemberNamed(EventIdProperty);
        options.Policies.Add(new ModulePipelineRequiredPolicy(options));

        return options;
    }

    /// <summary>
    /// Registers a module's <typeparamref name="TDbContext"/> on PostgreSQL with a Wolverine message store (outbox
    /// and inbox) in the module's own <paramref name="schema"/> (ADR 0003, ADR 0012). Requires
    /// <see cref="AddMessagingHost"/> first.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Outbox: every handler in <paramref name="moduleAssembly"/> runs in one transaction on
    /// <typeparamref name="TDbContext"/>. Its changes and the messages it sends or publishes are written together in
    /// the module schema, and the messages are sent only after the commit. If the handler throws, nothing is written
    /// and nothing is sent.
    /// </para>
    /// <para>
    /// A handler that returns a failed <c>Result</c> is undone the same way (the module pipeline's
    /// <see cref="ResultCompletion"/>): its transaction rolls back, including changes it already saved and its event-id
    /// claim, and no message it published, sent or cascaded is sent. The <c>Result</c> itself only goes back to a
    /// caller awaiting it and is never published.
    /// </para>
    /// <para>
    /// Inbox: a message published to a durable local queue from a module handler's transaction is stored as an
    /// incoming envelope in that publishing module's schema, also when the consumer is another module; published
    /// outside a transaction, it is stored in the consuming module's schema. A redelivery of the same envelope id
    /// within <see cref="InboxRetention"/> is discarded where that row lives. For another module's consumer, marking
    /// the row handled is not atomic with the consumer's changes, so the inbox alone does not stop a duplicate there.
    /// </para>
    /// <para>
    /// Consumer deduplication: for every handler in <paramref name="moduleAssembly"/> whose message has an
    /// <see cref="EventIdProperty"/> property, the event id (sent as the envelope's deduplication id) is claimed in
    /// this module's own store (<c>wolverine_deduplication_hashed</c> in <paramref name="schema"/>) in the handler's
    /// transaction, so the claim commits or rolls back with the handler's changes. A second delivery of the same event
    /// id within <see cref="EventDeduplicationWindow"/> is discarded, whatever its envelope id. Cross-module messages
    /// must therefore carry an <see cref="EventIdProperty"/>. Beyond the window, handlers must still be idempotent
    /// (docs/standards/coding.md, rule 7). Publish or send such a message; do not run it inline with
    /// <c>InvokeAsync</c>, which sets no deduplication id and throws. A delivered message without a deduplication id
    /// is moved to the error queue (dead-lettered) and its handler does not run.
    /// </para>
    /// <para>
    /// The DbContext must set <c>HasDefaultSchema(schema)</c> itself. Wolverine creates its own tables at startup;
    /// the module's EF Core migrations do not contain them.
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

        var registry = FindRegistry(options)
            ?? throw new InvalidOperationException(
                $"Call {nameof(AddMessagingHost)} before {nameof(AddModuleDbContext)}.");

        if (registry.Schemas.Contains(schema) || registry.DbContexts.Contains(typeof(TDbContext)))
        {
            throw new InvalidOperationException(
                $"Module persistence for schema '{schema}' or DbContext {typeof(TDbContext).Name} is already registered.");
        }

        registry.Schemas.Add(schema);
        registry.DbContexts.Add(typeof(TDbContext));

        options.Services.AddDbContext<TDbContext>(
            db => db.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, schema)),
            optionsLifetime: ServiceLifetime.Singleton);
        options.PersistMessagesWithPostgresql(connectionString, schema, MessageStoreRole.Ancillary).Enroll<TDbContext>();
        options.Policies.UseAncillaryStorageFromAssembly(typeof(TDbContext), moduleAssembly);
        options.Policies.RequireDeduplicationId(chain => IsEventConsumerIn(chain, moduleAssembly));

        return options;
    }

    /// <summary>Whether <see cref="AddMessagingHost"/> has run for this host.</summary>
    public static bool HasMessagingHost(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return FindRegistry(options) is not null;
    }

    /// <summary>The schemas registered with <see cref="AddModuleDbContext{TDbContext}"/> for this host.</summary>
    public static IReadOnlyCollection<string> ModuleSchemas(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return FindRegistry(options)?.Schemas.ToList() ?? [];
    }

    /// <summary>
    /// The DbContext types registered with <see cref="AddModuleDbContext{TDbContext}"/> for this host, whose migrations
    /// run at startup when <c>Database:MigrateOnStartup</c> is true.
    /// </summary>
    public static IReadOnlyCollection<Type> ModuleDbContextTypes(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return FindRegistry(options)?.DbContexts.ToList() ?? [];
    }

    private static ModulePersistenceRegistry? FindRegistry(WolverineOptions options) =>
        options.Services.FirstOrDefault(d => d.ServiceType == typeof(ModulePersistenceRegistry))
            ?.ImplementationInstance as ModulePersistenceRegistry;

    private static bool IsEventConsumerIn(HandlerChain chain, Assembly moduleAssembly) =>
        chain.MessageType.GetProperty(EventIdProperty) is not null
        && chain.Handlers.Count > 0
        && chain.Handlers.All(h => h.HandlerType.Assembly == moduleAssembly);

    [GeneratedRegex("^[a-z][a-z0-9_]{0,62}$", RegexOptions.CultureInvariant)]
    private static partial Regex SchemaName();

    /// <summary>Fails the host at startup, when handler policies apply, if the module pipeline was never added.</summary>
    private sealed class ModulePipelineRequiredPolicy(WolverineOptions options) : IHandlerPolicy
    {
        public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
        {
            if (!options.HasModulePipeline())
            {
                throw new InvalidOperationException(
                    $"No module called {nameof(MessagingPipelineExtensions.AddModulePipeline)}: authorization and validation would be ignored.");
            }
        }
    }

    /// <summary>Marks that <see cref="AddMessagingHost"/> ran, and the modules registered since.</summary>
    private sealed class ModulePersistenceRegistry
    {
        public HashSet<string> Schemas { get; } = new(StringComparer.Ordinal);

        public HashSet<Type> DbContexts { get; } = [];
    }
}
