using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Application.Security;
using BuildingBlocks.Infrastructure.Auth;
using BuildingBlocks.Testing.Auth;
using BuildingBlocks.Testing.Logging;
using BuildingBlocks.Testing.Time;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.IntegrationTests.Auth;

/// <summary>
/// Minimal API host (Production environment, so HTTPS metadata is required) with <c>AddKeycloakAuthentication</c> for
/// <see cref="Audience"/>, served by an in-memory <see cref="TestServer"/> and validating tokens of a <see cref="TestTokenIssuer"/>.
/// </summary>
public sealed partial class AuthTestHost : IAsyncDisposable
{
    public const string Audience = KeycloakAudiences.PrintXApi;

    private readonly WebApplication _app;

    private AuthTestHost(WebApplication app, TestTokenIssuer issuer, TestTimeProvider clock, LogRecorder logs)
    {
        _app = app;
        Issuer = issuer;
        Clock = clock;
        Logs = logs;
        Client = app.GetTestClient();
    }

    public static DateTimeOffset Start { get; } = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public TestTokenIssuer Issuer { get; }

    public TestTimeProvider Clock { get; }

    public LogRecorder Logs { get; }

    public HttpClient Client { get; }

    public static async Task<AuthTestHost> StartAsync()
    {
        var clock = new TestTimeProvider(Start);
        var issuer = new TestTokenIssuer(clock);
        var logs = new LogRecorder();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(issuer.Configuration);
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Trace);
        builder.Logging.AddProvider(logs);
        builder.Services.AddSingleton<TimeProvider>(clock);

        builder.AddKeycloakAuthentication(Audience);
        builder.Services.AddTestTokenIssuer(issuer);

        var app = builder.Build();
        app.UseKeycloakAuthentication();

        app.MapGet("/me", (ICurrentUser user) => user.Subject).RequireAuthorization();
        app.MapGet("/printx-admin", () => "printx admin").RequireAuthorization(policy => policy.RequireRole(RealmRoles.PrintXAdmin));
        app.MapGet("/printy-admin", () => "printy admin").RequireAuthorization(policy => policy.RequireRole(RealmRoles.PrintYAdmin));
        app.MapGet("/is-printy-admin", (ICurrentUser user) => user.IsInRole(RealmRoles.PrintYAdmin)).RequireAuthorization();
        app.MapGet("/anonymous", () => "anyone").AllowAnonymous();
        app.MapCurrentUserEndpoint();
        app.MapGet("/undeclared", () => "forgot to declare authorization");
        app.MapGet("/log", (ILogger<AuthTestHost> logger) =>
        {
            InsideRequest(logger);
            return Results.Ok();
        }).RequireAuthorization();

        await app.StartAsync();
        return new AuthTestHost(app, issuer, clock, logs);
    }

    public async Task<HttpResponseMessage> GetAsync(string path, string? token = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
        {
            request.Headers.Authorization = new("Bearer", token);
        }

        return await Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Inside the request")]
    private static partial void InsideRequest(ILogger logger);

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
        Issuer.Dispose();
    }
}
