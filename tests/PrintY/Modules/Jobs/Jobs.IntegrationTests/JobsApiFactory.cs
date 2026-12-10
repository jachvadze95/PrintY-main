using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Testing.Auth;
using BuildingBlocks.Testing.Storage;
using BuildingBlocks.Testing.Time;
using Jobs.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PrintY.Api;
using Testcontainers.PostgreSql;
using Wolverine;

[assembly: AssemblyFixture(typeof(Jobs.IntegrationTests.JobsApiFactory))]

namespace Jobs.IntegrationTests;

/// <summary>
/// The real PrintY.Api host in memory, in Production, on a PostgreSQL container whose schemas the host migrates at
/// startup, validating tokens of a <see cref="TestTokenIssuer"/>. One per test assembly.
/// </summary>
public sealed class JobsApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly DateTimeOffset Start = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private const string Subject = "c4a9e1d2-6b7f-4c38-8e05-9a1b2c3d4e5f";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly TestTimeProvider _clock = new(Start);

    public JobsApiFactory() => Issuer = new TestTokenIssuer(_clock);

    public TestTokenIssuer Issuer { get; }

    /// <summary>The host's file storage: tests seed model files here.</summary>
    public InMemoryFileStorage Files { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();

        // Starts the host, so a startup failure fails every test with its cause.
        _ = Server;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        Issuer.Dispose();
    }

    /// <summary>A PrintY.Api token with the given realm roles.</summary>
    public string Token(params string[] roles) => Issuer.CreateUserToken(KeycloakAudiences.PrintYApi, Subject, roles);

    /// <summary>Sends a request with an optional bearer token.</summary>
    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, string? token)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var client = CreateClient();
        if (token is not null)
        {
            request.Headers.Authorization = new("Bearer", token);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Runs <paramref name="query"/> on a fresh <see cref="JobsDbContext"/> of the host, outside any request.</summary>
    public async Task<T> QueryAsync<T>(Func<JobsDbContext, Task<T>> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<JobsDbContext>());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Settings, not app configuration callbacks: Program reads the connection string before Build().
        builder.UseEnvironment(Environments.Production);
        builder.UseSetting($"ConnectionStrings:{PrintYModules.ConnectionName}", _postgres.GetConnectionString());
        // Jobs publishes no integration events: the broker endpoints are stubbed, so no RabbitMQ container is needed.
        builder.UseSetting($"ConnectionStrings:{IntegrationEventBroker.ConnectionName}", "amqp://stubbed.invalid");
        builder.UseSetting("Keycloak:Authority", Issuer.Authority);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        // PrintY.Api registers file storage in its host; the fake keeps the tests off the disk.
        builder.UseInMemoryFileStorage(Files);
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(_clock);
            services.AddTestTokenIssuer(Issuer);
            services.RunWolverineInSoloMode();
            services.ConfigureWolverine(options => options.StubAllExternalTransports());
        });
    }
}
