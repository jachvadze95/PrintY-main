using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrintY.PrinterManager.Models.Entities;

namespace PrintY.PrinterManager.Infrastructure.Persistence.EntityConfiguations
{
    public class PrintJobEntityTypeConfiguration : IEntityTypeConfiguration<PrintJob>
    {
        public void Configure(EntityTypeBuilder<PrintJob> builder)
        {
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Status)
                .IsRequired();

            builder.Property(x => x.Comment)
                .HasMaxLength(255);

            builder.Property(x => x.StartDate)
                .IsRequired();

            builder.Property(x => x.EstimatedEnd)
                .IsRequired();

            builder.Property(x => x.ModelPath)
                .IsRequired();

            builder.HasOne(x => x.Printer);
        }
    }
}
