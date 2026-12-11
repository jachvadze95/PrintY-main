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
using PrintX.Api;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Wolverine;

[assembly: AssemblyFixture(typeof(PrintX.Api.IntegrationTests.PrintXApiFactory))]

namespace PrintX.Api.IntegrationTests;

/// <summary>
/// The real PrintX.Api host in memory, in the Production environment, on PostgreSQL and RabbitMQ containers, validating tokens of a
/// <see cref="TestTokenIssuer"/> (no Keycloak, no network). One per test assembly.
/// </summary>
public sealed class PrintXApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly DateTimeOffset Start = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-alpine").Build();
    private readonly TestTimeProvider _clock = new(Start);

    public PrintXApiFactory() => Issuer = new TestTokenIssuer(_clock);

    public TestTokenIssuer Issuer { get; }

    /// <summary>The PostgreSQL container's connection string, for tests that read the database directly.</summary>
    public string ConnectionString => _postgres.GetConnectionString();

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
        builder.UseSetting($"ConnectionStrings:{PrintXModules.ConnectionName}", _postgres.GetConnectionString());
        builder.UseSetting($"ConnectionStrings:{IntegrationEventBroker.ConnectionName}", _rabbitMq.GetConnectionString());
        builder.UseSetting("Keycloak:Authority", Issuer.Authority);
        builder.UseInMemoryFileStorage(new InMemoryFileStorage());
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(_clock);
            services.AddTestTokenIssuer(Issuer);
            services.RunWolverineInSoloMode();
        });
    }
}
