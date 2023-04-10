using Microsoft.EntityFrameworkCore;
using PrintY.PrinterManager.Models.Entities;
using System.Reflection;

namespace PrintY.PrinterManager.Infrastructure.Persistence
{
    public class PrinterDbContext : DbContext
    {
        public PrinterDbContext(DbContextOptions<PrinterDbContext> options) : base(options)
        {
        }

        public DbSet<Printer> Printers { get; set; }
        public DbSet<Filament> Filaments { get; set; }
        public DbSet<PrintJob> PrintJobs { get; set; }


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

            base.OnModelCreating(modelBuilder);
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            //Add Interceptors if needed
            base.OnConfiguring(optionsBuilder);
        }

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            //Add Event publishing here
            return await base.SaveChangesAsync(cancellationToken);
        }


    }
}
