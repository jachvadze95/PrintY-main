using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace BuildingBlocks.Infrastructure.Auth;

/// <summary>
/// JWT bearer settings for Keycloak access tokens: signature against the realm keys (from the realm metadata),
/// issuer, audience and lifetime validated, realm roles mapped to role claims.
/// </summary>
internal sealed class ConfigureKeycloakJwtBearerOptions(
    IOptions<KeycloakAuthenticationOptions> keycloakOptions,
    IHostEnvironment environment,
    TimeProvider timeProvider) : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(string? name, JwtBearerOptions options)
    {
        if (string.Equals(name, JwtBearerDefaults.AuthenticationScheme, StringComparison.Ordinal))
        {
            Configure(options);
        }
    }

    public void Configure(JwtBearerOptions options)
    {
        var keycloak = keycloakOptions.Value;

        options.Authority = keycloak.Authority;
        options.Audience = keycloak.Audience;
        options.RequireHttpsMetadata = !environment.IsDevelopment();
        options.IncludeErrorDetails = environment.IsDevelopment();
        options.MapInboundClaims = false;
        options.SaveToken = false;
        options.TimeProvider = timeProvider;

        var parameters = options.TokenValidationParameters;
        parameters.ValidateIssuer = true;
        parameters.ValidateAudience = true;
        parameters.ValidAudiences = [keycloak.Audience];
        parameters.ValidateLifetime = true;
        parameters.RequireExpirationTime = true;
        parameters.RequireSignedTokens = true;
        parameters.ValidateIssuerSigningKey = true;
        parameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
        parameters.ClockSkew = KeycloakAuthenticationOptions.ClockSkew;
        parameters.LifetimeValidator = (notBefore, expires, _, _) =>
            IsWithinLifetime(timeProvider.GetUtcNow(), notBefore, expires, KeycloakAuthenticationOptions.ClockSkew);
        parameters.NameClaimType = KeycloakClaimTypes.Subject;
        parameters.RoleClaimType = ClaimTypes.Role;

        options.Events ??= new JwtBearerEvents();
        var next = options.Events.OnTokenValidated;
        options.Events.OnTokenValidated = context =>
        {
            if (context.Principal?.Identity is ClaimsIdentity identity)
            {
                RealmRoleClaims.Map(identity);
            }

            return next(context);
        };
    }

    /// <summary>
    /// The default lifetime check, but on the injected <see cref="TimeProvider"/> rather than the system clock
    /// (IdentityModel keeps its own time provider internal). A token without an expiry is never valid.
    /// </summary>
    internal static bool IsWithinLifetime(DateTimeOffset now, DateTime? notBefore, DateTime? expires, TimeSpan clockSkew)
    {
        if (expires is null)
        {
            return false;
        }

        var utcNow = now.UtcDateTime;
        var validTo = expires.Value.ToUniversalTime();
        if (notBefore is { } validFrom
            && (validFrom.ToUniversalTime() > validTo || validFrom.ToUniversalTime() > utcNow + clockSkew))
        {
            return false;
        }

        return validTo >= utcNow - clockSkew;
    }
}
