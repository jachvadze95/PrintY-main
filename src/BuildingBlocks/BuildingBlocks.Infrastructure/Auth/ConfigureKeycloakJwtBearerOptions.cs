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

        // Keycloak:Authority is the single source of trust: whatever the scheme's own configuration section
        // (Authentication:Schemes:Bearer) bound for metadata, issuers or keys is overwritten here.
        options.Authority = keycloak.Authority;
        options.MetadataAddress = KeycloakAuthenticationOptions.MetadataAddressOf(keycloak.Authority);
        options.Configuration = null;
        options.ConfigurationManager = null;
        options.Audience = keycloak.Audience;
        options.RequireHttpsMetadata = !environment.IsDevelopment();
        options.IncludeErrorDetails = environment.IsDevelopment();
        options.MapInboundClaims = false;
        options.SaveToken = false;
        options.TimeProvider = timeProvider;

        var parameters = options.TokenValidationParameters;
        parameters.ValidateIssuer = true;
        parameters.ValidIssuer = null;
        parameters.ValidIssuers = null;
        parameters.IssuerSigningKey = null;
        parameters.IssuerSigningKeys = null;
        parameters.ValidateAudience = true;
        parameters.ValidAudience = null;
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
        // The only guard against tokens without exp: with a LifetimeValidator set, IdentityModel no longer
        // enforces RequireExpirationTime itself.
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
