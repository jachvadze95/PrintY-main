using BuildingBlocks.Infrastructure.Persistence;
using Fleet.Application.Organizations;
using Fleet.Application.Printers;
using Fleet.Domain;
using Fleet.Infrastructure.Organizations;
using Fleet.Infrastructure.Printers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Fleet.Infrastructure;

public static class FleetInfrastructureExtensions
{
    /// <summary>
    /// Registers the Fleet module's options and port adapters. Its DbContext is registered by <c>FleetModule</c>
    /// through <c>AddModuleDbContext</c>, with its outbox and inbox. The adapters are plain type registrations, not
    /// factories, so Wolverine sees their DbContext and applies its transaction to the handlers that use them.
    /// </summary>
    public static IServiceCollection AddFleetInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<IOrganizationReader, OrganizationReader>();
        services.AddUniqueConstraintError(SiteConfiguration.NameUniqueIndex, FleetErrors.SiteNameTaken);
        services.AddScoped<IPrinterRepository, PrinterRepository>();
        services.AddScoped<IPrinterReader, PrinterReader>();
        services.AddUniqueConstraintError(PrinterConfiguration.SerialNumberUniqueIndex, FleetErrors.PrinterSerialNumberTaken);
        return services;
    }
}
