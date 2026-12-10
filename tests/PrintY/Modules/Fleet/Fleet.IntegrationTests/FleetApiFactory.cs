using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Testing.Auth;
using BuildingBlocks.Testing.Storage;
using BuildingBlocks.Testing.Time;
using Fleet.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using PrintY.Api;
using Testcontainers.PostgreSql;
using Wolverine;

[assembly: AssemblyFixture(typeof(Fleet.IntegrationTests.FleetApiFactory))]

namespace Fleet.IntegrationTests;

/// <summary>
/// The real PrintY.Api host in memory, in Production, on a PostgreSQL container whose <c>fleet</c> schema the host
/// migrates at startup, validating tokens of a <see cref="TestTokenIssuer"/>. One per test assembly. It also runs
/// <see cref="Organizations.RejectAfterAddHandler"/>, a test handler in this assembly on Fleet's store and ports.
/// </summary>
public sealed class FleetApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly DateTimeOffset Start = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private const string Subject = "0b6f8e4c-2d1a-4f7e-9c3b-5a6d7e8f9a0b";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly InMemoryFileStorage _files = new();
    private readonly TestTimeProvider _clock = new(Start);

    public FleetApiFactory() => Issuer = new TestTokenIssuer(_clock);

    public TestTokenIssuer Issuer { get; }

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

    /// <summary>Number of rows in <c>fleet.organizations</c> with this name.</summary>
    public async Task<long> OrganizationCountAsync(string name)
    {
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("select count(*) from fleet.organizations where name = @name", connection);
        command.Parameters.AddWithValue("name", name);
        return (long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    /// <summary>An open connection to the test database, outside the host: to hold a transaction across a request.</summary>
    public async Task<NpgsqlConnection> OpenConnectionAsync()
    {
        var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        return connection;
    }

    /// <summary>Runs SQL on the test database, outside the host: to set up a state the domain would not reach.</summary>
    public async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Settings, not app configuration callbacks: Program reads the connection string before Build().
        builder.UseEnvironment(Environments.Production);
        builder.UseSetting($"ConnectionStrings:{PrintYModules.ConnectionName}", _postgres.GetConnectionString());
        // Fleet publishes no integration events: the broker endpoints are stubbed, so no RabbitMQ container is needed.
        builder.UseSetting($"ConnectionStrings:{IntegrationEventBroker.ConnectionName}", "amqp://stubbed.invalid");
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
            services.ConfigureWolverine(options => options.StubAllExternalTransports());
            services.ConfigureWolverine(options =>
            {
                options.Discovery.IncludeType(typeof(Organizations.RejectAfterAddHandler));
                options.Discovery.IncludeType(typeof(Organizations.AcceptAfterAddHandler));
                options.Policies.UseAncillaryStorageFromAssembly(typeof(FleetDbContext), typeof(FleetApiFactory).Assembly);
            });
        });
    }
}
