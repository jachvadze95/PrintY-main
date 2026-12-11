using Accounts.Application.Profiles;
using Accounts.Infrastructure.Profiles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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
        return services;
    }
}
