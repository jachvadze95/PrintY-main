using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Accounts.Infrastructure;

public static class AccountsInfrastructureExtensions
{
    /// <summary>
    /// Registers the Accounts module's options and adapters. Its DbContext is registered by AccountsModule through
    /// <c>AddModuleDbContext</c>, with its outbox and inbox.
    /// </summary>
    public static IServiceCollection AddAccountsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services;
    }
}
