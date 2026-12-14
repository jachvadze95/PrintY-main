using System.Net;
using System.Text;
using Accounts.Application.Identity;
using Accounts.Infrastructure.Identity;
using BuildingBlocks.Application.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Accounts.IntegrationTests.Identity;

/// <summary>
/// The adapter behind a real <c>AddStandardResilienceHandler</c> pipeline, as the host builds it (service defaults): an
/// open circuit and a timeout surface as Polly exceptions, not as <see cref="HttpRequestException"/>, and must still be
/// an unavailable identity provider (503), not a 500.
/// </summary>
public sealed class KeycloakResiliencePipelineTests
{
    private const string User = "9d1a0c3e-7b52-4f48-a3d6-5e8c1b2a4f70";

    [Fact]
    public async Task A_timeout_of_the_pipeline_is_an_unavailable_identity_provider()
    {
        var keycloak = new Stub { AssignDelay = TimeSpan.FromSeconds(30) };
        await using var provider = Build(keycloak, o =>
        {
            o.AttemptTimeout.Timeout = TimeSpan.FromMilliseconds(200);
            o.Retry.MaxRetryAttempts = 1;
            o.Retry.Delay = TimeSpan.FromMilliseconds(1);
        });

        var ex = await Assert.ThrowsAsync<IdentityProviderUnavailableException>(() => AssignAsync(provider));

        Assert.IsAssignableFrom<Polly.ExecutionRejectedException>(ex.InnerException);
    }

    [Fact]
    public async Task An_open_circuit_is_an_unavailable_identity_provider()
    {
        var keycloak = new Stub { AssignStatus = HttpStatusCode.InternalServerError };
        await using var provider = Build(keycloak, o =>
        {
            o.Retry.MaxRetryAttempts = 1;
            o.Retry.Delay = TimeSpan.FromMilliseconds(1);
            o.CircuitBreaker.MinimumThroughput = 2;
            o.CircuitBreaker.FailureRatio = 0.1;
        });

        Exception? last = null;
        for (var i = 0; i < 6; i++)
        {
            last = await Assert.ThrowsAsync<IdentityProviderUnavailableException>(() => AssignAsync(provider));
        }

        // The circuit opened: later calls never reached Keycloak, and still end as an unavailable provider.
        Assert.IsAssignableFrom<Polly.ExecutionRejectedException>(last!.InnerException);
        Assert.True(keycloak.AssignCalls < 12, $"{keycloak.AssignCalls} calls reached Keycloak");
    }

    private static async Task AssignAsync(ServiceProvider provider)
    {
        var options = provider.GetRequiredService<IOptions<KeycloakAdminOptions>>();
        var http = provider.GetRequiredService<IHttpClientFactory>().CreateClient("keycloak");
        var admin = new KeycloakRoleAdmin(http, provider.GetRequiredService<KeycloakAdminTokens>(), options, NullLogger<KeycloakRoleAdmin>.Instance);
        await admin.AssignRealmRoleAsync(User, RealmRoles.Creator, TestContext.Current.CancellationToken);
    }

    private static ServiceProvider Build(Stub keycloak, Action<HttpStandardResilienceOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddOptions<KeycloakAdminOptions>().Configure(o => o.ClientSecret = "test-secret");
        services.AddSingleton<KeycloakAdminTokens>();
        services.AddHttpClient("keycloak", c => c.BaseAddress = new Uri("http://keycloak.test/"))
            .ConfigurePrimaryHttpMessageHandler(() => keycloak)
            .AddStandardResilienceHandler(configure);
        return services.BuildServiceProvider();
    }

    private sealed class Stub : HttpMessageHandler
    {
        private int _assignCalls;

        public HttpStatusCode AssignStatus { get; init; } = HttpStatusCode.NoContent;

        public TimeSpan AssignDelay { get; init; }

        public int AssignCalls => _assignCalls;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/token", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"access_token":"token","expires_in":300}""", Encoding.UTF8, "application/json"),
                };
            }

            Interlocked.Increment(ref _assignCalls);
            if (AssignDelay > TimeSpan.Zero)
            {
                await Task.Delay(AssignDelay, cancellationToken);
            }

            return new HttpResponseMessage(AssignStatus);
        }
    }
}
