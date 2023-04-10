using Microsoft.EntityFrameworkCore;

namespace PrintY.PrinterManager.Infrastructure.Persistence
{
    public class PrinterDbContextInitializer
    {
        private readonly ILogger<PrinterDbContextInitializer> _logger;
        private readonly PrinterDbContext _context;

        public PrinterDbContextInitializer(ILogger<PrinterDbContextInitializer> logger, PrinterDbContext context)
        {
            _logger = logger;
            _context = context;
        }

        public async Task InitializeAsync()
        {
            try
            {
                if (_context.Database.IsSqlServer())
                {
                    await _context.Database.MigrateAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error while initializing database");
                throw;
            }
        }

        public async Task SeedAsync()
        {
            try
            {
                //Seed here
                await Task.FromResult(0);
            }
            catch(Exception ex)
            {
                _logger.LogError(ex, "An error while initializing database");
                throw;
            }
        }


    }
}
