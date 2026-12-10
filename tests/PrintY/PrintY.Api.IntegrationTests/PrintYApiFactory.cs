using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Testing.Auth;
using BuildingBlocks.Testing.Storage;
using BuildingBlocks.Testing.Time;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PrintY.Api;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Wolverine;

[assembly: AssemblyFixture(typeof(PrintY.Api.IntegrationTests.PrintYApiFactory))]

namespace PrintY.Api.IntegrationTests;

/// <summary>
/// The real PrintY.Api host in memory, in the Production environment, on PostgreSQL and RabbitMQ containers, validating tokens of a
/// <see cref="TestTokenIssuer"/> (no Keycloak, no network). One per test assembly.
/// </summary>
public sealed class PrintYApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly DateTimeOffset Start = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-alpine").Build();
    private readonly InMemoryFileStorage _files = new();
    private readonly TestTimeProvider _clock = new(Start);

    public PrintYApiFactory() => Issuer = new TestTokenIssuer(_clock);

    public TestTokenIssuer Issuer { get; }

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

        // Starts the host, so a startup failure fails every test with its cause.
        _ = Server;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _rabbitMq.DisposeAsync();
        Issuer.Dispose();
    }

    /// <summary>A GET with an optional bearer token.</summary>
    public async Task<HttpResponseMessage> GetAsync(string path, string? token = null)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
        {
            request.Headers.Authorization = new("Bearer", token);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Settings, not app configuration callbacks: Program reads the connection string before Build().
        builder.UseEnvironment(Environments.Production);
        builder.UseSetting($"ConnectionStrings:{PrintYModules.ConnectionName}", _postgres.GetConnectionString());
        builder.UseSetting($"ConnectionStrings:{IntegrationEventBroker.ConnectionName}", _rabbitMq.GetConnectionString());
        builder.UseSetting("Keycloak:Authority", Issuer.Authority);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        // PrintY.Api registers file storage in its host; the fake keeps the tests off the disk.
        builder.UseInMemoryFileStorage(_files);
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(_clock);
            services.AddTestTokenIssuer(Issuer);
            services.RunWolverineInSoloMode();
        });
    }
}
