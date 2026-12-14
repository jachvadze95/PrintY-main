using Accounts.Application.Identity;
using Accounts.Application.Profiles;
using Accounts.Infrastructure.Identity;
using Accounts.Infrastructure.Profiles;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Accounts.Infrastructure;

public static class AccountsInfrastructureExtensions
{
    /// <summary>
    /// Registers the Accounts module's options and port adapters. Its DbContext is registered by AccountsModule through
    /// <c>AddModuleDbContext</c>, with its outbox and inbox. The adapters are plain type registrations, not factories,
    /// so Wolverine sees their DbContext and applies its transaction to the handlers that use them.
    /// </summary>
    public static IServiceCollection AddAccountsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddScoped<IProfileRepository, ProfileRepository>();
        services.AddKeycloakRoleAdmin(configuration);
        return services;
    }

    /// <summary>
    /// The Keycloak admin adapter of <see cref="IIdentityRoleAdmin"/>. The HTTP client gets the standard resilience handler
    /// of the service defaults (retry on 5xx and network errors, timeouts); the call is idempotent, so retrying is safe.
    /// The secret is read when a role is assigned, not at startup: a host without it still serves everything else.
    /// </summary>
    private static void AddKeycloakRoleAdmin(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<KeycloakAdminOptions>()
            .Bind(configuration.GetSection(KeycloakAdminOptions.SectionName))
            .Configure(options => options.BaseUrl ??= KeycloakBaseUrl(configuration));
        services.TryAddSingleton<KeycloakAdminTokens>();
        services.AddHttpClient<IIdentityRoleAdmin, KeycloakRoleAdmin>((provider, client) =>
        {
            var baseUrl = provider.GetRequiredService<IOptions<KeycloakAdminOptions>>().Value.BaseUrl;
            if (Uri.TryCreate(baseUrl?.TrimEnd('/') + "/", UriKind.Absolute, out var uri))
            {
                client.BaseAddress = uri;
            }
        });
        services.AddExceptionHandler<IdentityProviderUnavailableExceptionHandler>();
    }

    // The realm URL the API validates tokens against, without its /realms/{realm} tail; else the AppHost reference.
    private static string? KeycloakBaseUrl(IConfiguration configuration)
    {
        if (configuration["Keycloak:Authority"] is { Length: > 0 } authority)
        {
            var tail = authority.IndexOf("/realms/", StringComparison.OrdinalIgnoreCase);
            return tail > 0 ? authority[..tail] : authority;
        }

        return configuration["services:keycloak:https:0"] ?? configuration["services:keycloak:http:0"];
    }
}
