using BuildingBlocks.Application.Messaging;
using BuildingBlocks.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace BuildingBlocks.UnitTests.Auth;

/// <summary>What <c>AddKeycloakAuthentication</c> registers. The host is built but never started: no port, no network.</summary>
public sealed class KeycloakAuthenticationExtensionsTests
{
    private const string Authority = "https://id.example.test/realms/printverse";

    [Fact]
    public void JwtBearer_ValidatesIssuerAudienceLifetimeAndSignature()
    {
        using var host = Build(Environments.Production, ("Keycloak:Authority", Authority));

        var options = JwtOptions(host);
        var parameters = options.TokenValidationParameters;

        Assert.Equal(Authority, options.Authority);
        Assert.True(options.RequireHttpsMetadata);
        Assert.False(options.MapInboundClaims);
        Assert.True(parameters.ValidateIssuer);
        Assert.True(parameters.ValidateAudience);
        Assert.Equal([KeycloakAudiences.PrintYApi], parameters.ValidAudiences);
        Assert.True(parameters.ValidateLifetime);
        Assert.True(parameters.RequireExpirationTime);
        Assert.True(parameters.RequireSignedTokens);
        Assert.Equal([SecurityAlgorithms.RsaSha256], parameters.ValidAlgorithms);
        Assert.Equal(TimeSpan.FromSeconds(30), parameters.ClockSkew);
    }

    [Fact]
    public void Development_AllowsHttpMetadata()
    {
        using var host = Build(Environments.Development, ("Keycloak:Authority", "http://localhost:18080/realms/printverse"));

        Assert.False(JwtOptions(host).RequireHttpsMetadata);
    }

    [Fact]
    public void AuthorityAbsent_IsBuiltFromTheAppHostKeycloakReference()
    {
        using var host = Build(Environments.Development, ("services:keycloak:http:0", "http://localhost:18080"));

        Assert.Equal("http://localhost:18080/realms/printverse", JwtOptions(host).Authority);
    }

    [Fact]
    public void AppHostReference_PrefersHttps()
    {
        using var host = Build(
            Environments.Development,
            ("services:keycloak:http:0", "http://localhost:18080"),
            ("services:keycloak:https:0", "https://localhost:18443/"));

        Assert.Equal("https://localhost:18443/realms/printverse", JwtOptions(host).Authority);
    }

    [Fact]
    public void ExplicitAuthority_WinsOverTheAppHostReference()
    {
        using var host = Build(
            Environments.Production,
            ("Keycloak:Authority", Authority),
            ("services:keycloak:http:0", "http://localhost:18080"));

        Assert.Equal(Authority, JwtOptions(host).Authority);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("id.example.test/realms/printverse")]
    [InlineData("ftp://id.example.test/realms/printverse")]
    public async Task MissingOrInvalidAuthority_FailsAtStartup(string? authority)
    {
        using var host = Build(Environments.Production, ("Keycloak:Authority", authority));

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void FallbackPolicy_RequiresAnAuthenticatedUser()
    {
        using var host = Build(Environments.Production, ("Keycloak:Authority", Authority));

        var fallback = host.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value.FallbackPolicy;

        Assert.NotNull(fallback);
        Assert.Contains(fallback.Requirements, requirement => requirement is DenyAnonymousAuthorizationRequirement);
    }

    [Fact]
    public void CurrentUser_IsTheHttpContextAdapter()
    {
        using var host = Build(Environments.Production, ("Keycloak:Authority", Authority));

        Assert.IsType<HttpContextCurrentUser>(host.Services.GetRequiredService<ICurrentUser>());
    }

    private static IHost Build(string environment, params (string Key, string? Value)[] configuration)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = environment,
            DisableDefaults = true,
        });
        builder.Configuration.AddInMemoryCollection(configuration.Select(pair => KeyValuePair.Create(pair.Key, pair.Value)));
        builder.AddKeycloakAuthentication(KeycloakAudiences.PrintYApi);
        return builder.Build();
    }

    private static JwtBearerOptions JwtOptions(IHost host) =>
        host.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
}
