using BuildingBlocks.Application.Messaging;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Infrastructure.Auth;

public static class KeycloakAuthenticationExtensions
{
    /// <summary>
    /// Makes the host accept only valid Keycloak access tokens for <paramref name="audience"/> (ADR 0004):
    /// JWT bearer against the <c>printverse</c> realm (see <see cref="KeycloakAuthenticationOptions"/>), realm roles as
    /// role claims, <see cref="ICurrentUser"/> over the HTTP user, and a fallback policy that requires an authenticated
    /// user, so an endpoint that forgets to declare its authorization stays closed. Every endpoint still declares
    /// <c>RequireAuthorization</c> or <c>AllowAnonymous</c> (docs/standards/api.md).
    /// A missing or invalid realm URL, or an <c>http</c> one outside Development, fails the host at startup.
    /// </summary>
    /// <param name="audience">The API's own audience, <see cref="KeycloakAudiences.PrintXApi"/> or <see cref="KeycloakAudiences.PrintYApi"/>.</param>
    public static TBuilder AddKeycloakAuthentication<TBuilder>(this TBuilder builder, string audience)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(audience);

        var services = builder.Services;

        services.AddOptions<KeycloakAuthenticationOptions>()
            .BindConfiguration(KeycloakAuthenticationOptions.SectionName)
            .Configure(options => options.Audience = audience)
            .PostConfigure<IConfiguration>((options, configuration) =>
            {
                if (string.IsNullOrWhiteSpace(options.Authority))
                {
                    options.Authority = KeycloakAuthenticationOptions.AuthorityFromServiceReference(configuration, options.Realm);
                }
            })
            .Validate<IHostEnvironment>(
                (options, environment) => KeycloakAuthenticationOptions.IsValidAuthority(
                    options.Authority, allowHttp: environment.IsDevelopment()),
                $"{KeycloakAuthenticationOptions.SectionName}:Authority (or the AppHost 'keycloak' reference) must be an absolute realm URL, https outside Development.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureKeycloakJwtBearerOptions>();

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .Build());

        services.AddSingleton<ICurrentUser, HttpContextCurrentUser>();

        return builder;
    }

    /// <summary>
    /// Authentication, the caller log scope (<c>sub</c> or client id only) and authorization, in that order.
    /// Call it instead of <c>UseAuthentication</c> / <c>UseAuthorization</c>.
    /// </summary>
    public static IApplicationBuilder UseKeycloakAuthentication(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app
            .UseAuthentication()
            .UseMiddleware<CallerLogScopeMiddleware>()
            .UseAuthorization();
    }
}
