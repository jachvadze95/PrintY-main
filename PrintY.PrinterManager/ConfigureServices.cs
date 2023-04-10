using Microsoft.EntityFrameworkCore;
using PrintY.PrinterManager.Infrastructure.Persistence;
using PrintY.PrinterManager.Infrastructure.Services;

namespace PrintY.PrinterManager
{
    public static class ConfigureServices
    {
        public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<PrinterDbContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection"),
                builder => builder.MigrationsAssembly(typeof(PrinterDbContext).Assembly.FullName)));

            services.AddScoped<PrinterDbContextInitializer>();

            services.AddSingleton(configuration);

            return services;
        }
    }
}
