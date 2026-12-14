using Accounts.Application.Identity;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Infrastructure.Messaging;
using BuildingBlocks.Testing.Auth;
using BuildingBlocks.Testing.Storage;
using BuildingBlocks.Testing.Time;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PrintX.Api;
using Testcontainers.PostgreSql;
using Wolverine;

[assembly: AssemblyFixture(typeof(Accounts.IntegrationTests.AccountsApiFactory))]

namespace Accounts.IntegrationTests;

/// <summary>
/// The real PrintX.Api host in memory, in Production, on a PostgreSQL container whose schemas the host migrates at
/// startup, validating tokens of a <see cref="TestTokenIssuer"/>. One per test assembly.
/// </summary>
public sealed class AccountsApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly DateTimeOffset Start = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly TestTimeProvider _clock = new(Start);

    public AccountsApiFactory() => Issuer = new TestTokenIssuer(_clock);

    public TestTokenIssuer Issuer { get; }

    /// <summary>The identity provider's role administration the host uses: a fake, so no Keycloak is needed.</summary>
    public FakeIdentityRoleAdmin Roles { get; } = new();

    /// <summary>Moves the host's clock on, so a later change gets a later update time.</summary>
    public void Advance(TimeSpan by) => _clock.Advance(by);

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

    /// <summary>A PrintX.Api token of the given user (the <c>sub</c> claim) and, when given, the identity provider claims <c>name</c> and <c>preferred_username</c>.</summary>
    public string Token(Guid subject, string? name = null, string? preferredUsername = null, params string[] extraRoles)
    {
        var claims = new Dictionary<string, object>();
        if (name is not null)
        {
            claims["name"] = name;
        }

        if (preferredUsername is not null)
        {
            claims["preferred_username"] = preferredUsername;
        }

        return Issuer.CreateToken(new TestTokenRequest(KeycloakAudiences.PrintXApi)
        {
            Subject = subject.ToString(),
            Roles = ["user", .. extraRoles],
            Claims = claims,
        });
    }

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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Settings, not app configuration callbacks: Program reads the connection string before Build().
        builder.UseEnvironment(Environments.Production);
        builder.UseSetting($"ConnectionStrings:{PrintXModules.ConnectionName}", _postgres.GetConnectionString());
        // Accounts publishes no integration events: the broker endpoints are stubbed, so no RabbitMQ container is needed.
        builder.UseSetting($"ConnectionStrings:{IntegrationEventBroker.ConnectionName}", "amqp://stubbed.invalid");
        builder.UseSetting("Keycloak:Authority", Issuer.Authority);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseInMemoryFileStorage(new InMemoryFileStorage());
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(_clock);
            services.RemoveAll<IIdentityRoleAdmin>();
            services.AddSingleton<IIdentityRoleAdmin>(Roles);
            services.AddTestTokenIssuer(Issuer);
            services.RunWolverineInSoloMode();
            services.ConfigureWolverine(options => options.StubAllExternalTransports());
        });
    }
}
