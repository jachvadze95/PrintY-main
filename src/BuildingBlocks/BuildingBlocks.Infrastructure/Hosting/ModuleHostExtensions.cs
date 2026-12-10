using System.Reflection;
using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Http;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Infrastructure.Persistence;
using BuildingBlocks.Infrastructure.Serialization;
using BuildingBlocks.Infrastructure.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace BuildingBlocks.Infrastructure.Hosting;

/// <summary>The shared setup of the product API hosts (PrintX.Api, PrintY.Api), so both stay the same.</summary>
public static class ModuleHostExtensions
{
    /// <summary>
    /// Settings the host gets while the build writes the OpenAPI document. The tool starts the host with a no-op
    /// server, so startup validation runs; Wolverine's message persistence is disabled then, so nothing connects to them.
    /// </summary>
    internal const string DocumentGenerationConnectionString = "Host=openapi.invalid;Database=openapi";

    internal const string DocumentGenerationAuthority = "https://openapi.invalid/realms/printverse";

    internal const string DocumentGenerationBroker = "amqp://openapi.invalid";

    /// <summary>An absolute path, so a host that registers file storage passes its startup check; nothing is written there.</summary>
    internal static readonly string DocumentGenerationFileStorageRoot = Path.Join(Path.GetTempPath(), "printverse-openapi-file-storage");

    /// <summary>
    /// ProblemDetails with a <c>code</c> (a registered unique violation becomes its module's error, see
    /// <see cref="UniqueConstraintErrorsExtensions.AddUniqueConstraintError"/>), typed ID JSON, Keycloak authentication for <see cref="ModuleHost.Audience"/>,
    /// OpenAPI with the bearer scheme on every operation that is not <c>AllowAnonymous</c> and typed IDs as uuid strings, each module's services, and Wolverine: <c>AddMessagingHost</c>, the module pipeline for the host
    /// assembly and every module's application assembly, then each module's persistence.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The database connection string is missing, the broker's when the host has a <see cref="ModuleHost.Broker"/>, or a module did not call <c>AddModuleDbContext</c> for its schema.
    /// </exception>
    public static TBuilder AddModuleHost<TBuilder>(this TBuilder builder, ModuleHost host)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(host);

        var generatingDocument = IsGeneratingDocument();
        if (generatingDocument)
        {
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{host.ConnectionName}"] = DocumentGenerationConnectionString,
                [$"{KeycloakAuthenticationOptions.SectionName}:Authority"] = DocumentGenerationAuthority,
                [$"ConnectionStrings:{IntegrationEventBroker.ConnectionName}"] = DocumentGenerationBroker,
                [$"{LocalFileStorageOptions.SectionName}:RootPath"] = DocumentGenerationFileStorageRoot,
            });
        }

        var connectionString = builder.Configuration.GetConnectionString(host.ConnectionName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{host.ConnectionName}' is missing (ConnectionStrings:{host.ConnectionName}, set by the AppHost reference).");
        }

        var brokerConnectionString = builder.Configuration.GetConnectionString(IntegrationEventBroker.ConnectionName);
        if (host.Broker is not null && string.IsNullOrWhiteSpace(brokerConnectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{IntegrationEventBroker.ConnectionName}' is missing (ConnectionStrings:{IntegrationEventBroker.ConnectionName}, set by the AppHost reference).");
        }

        builder.Services.AddApiProblemDetails();
        builder.Services.AddExceptionHandler<UniqueConstraintExceptionHandler>();
        builder.Services.AddStronglyTypedIdJson();
        builder.AddKeycloakAuthentication(host.Audience);
        builder.Services.AddOpenApi(options => options
            .AddDocumentTransformer<BearerSecurityTransformer>()
            .AddOperationTransformer<BearerSecurityTransformer>()
            .AddSchemaTransformer<StronglyTypedIdSchemaTransformer>());
        builder.Services.AddSingleton(new ModuleCatalog(host.Modules));

        foreach (var module in host.Modules)
        {
            module.AddServices(builder);
        }

        builder.UseWolverine(options => ConfigureMessaging(options, host, connectionString, brokerConnectionString));
        if (generatingDocument)
        {
            builder.Services.DisableAllWolverineMessagePersistence();
            builder.Services.ConfigureWolverine(options => options.StubAllExternalTransports());
        }

        return builder;
    }

    /// <summary>
    /// Problem details for errors and empty error responses, authentication, the OpenAPI document (Development only)
    /// and each module's endpoints, in that order.
    /// </summary>
    public static WebApplication UseModuleHost(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseApiProblemDetails();
        app.UseKeycloakAuthentication();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
        }

        foreach (var module in app.Services.GetRequiredService<ModuleCatalog>().Modules)
        {
            module.MapEndpoints(app);
        }

        return app;
    }

    private static void ConfigureMessaging(WolverineOptions options, ModuleHost host, string connectionString, string? brokerConnectionString)
    {
        options.AddMessagingHost(connectionString);
        options.AddIntegrationEvents(host.IntegrationEvents ?? []);
        if (host.Broker is not null)
        {
            options.AddIntegrationEventBroker(brokerConnectionString!, host.Broker);
        }

        options.AddModulePipeline(host.HostAssembly);

        foreach (var module in host.Modules)
        {
            options.AddModulePipeline(module.ApplicationAssembly);
            module.ConfigureMessaging(options, connectionString);

            if (!options.ModuleSchemas().Contains(module.Schema))
            {
                throw new InvalidOperationException(
                    $"Module '{module.Schema}' did not call {nameof(ModulePersistenceExtensions.AddModuleDbContext)} for its schema.");
            }
        }
    }

    /// <summary>The build runs the host in this tool to write the OpenAPI document (Microsoft.Extensions.ApiDescription.Server).</summary>
    private static bool IsGeneratingDocument() =>
        string.Equals(Assembly.GetEntryAssembly()?.GetName().Name, "GetDocument.Insider", StringComparison.Ordinal);
}
