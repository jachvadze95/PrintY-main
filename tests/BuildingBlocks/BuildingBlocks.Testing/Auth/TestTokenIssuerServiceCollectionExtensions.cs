using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks.Testing.Auth;

public static class TestTokenIssuerServiceCollectionExtensions
{
    /// <summary>
    /// Makes the host's JWT bearer scheme fetch metadata and signing keys from <paramref name="issuer"/> in process.
    /// Call it after <c>AddKeycloakAuthentication</c>, and add <see cref="TestTokenIssuer.Configuration"/> to the host configuration.
    /// </summary>
    public static IServiceCollection AddTestTokenIssuer(this IServiceCollection services, TestTokenIssuer issuer)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(issuer);

        services.Configure<JwtBearerOptions>(
            JwtBearerDefaults.AuthenticationScheme,
            options => options.BackchannelHttpHandler = issuer.CreateBackchannelHandler());
        return services;
    }
}
