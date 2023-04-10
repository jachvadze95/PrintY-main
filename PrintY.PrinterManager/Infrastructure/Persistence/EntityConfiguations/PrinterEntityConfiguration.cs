using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrintY.PrinterManager.Models.Entities;

namespace PrintY.PrinterManager.Infrastructure.Persistence.EntityConfiguations
{
    public class PrinterEntityConfiguration : IEntityTypeConfiguration<Printer>
    {
        public void Configure(EntityTypeBuilder<Printer> builder)
        {
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.Manufacturer)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.Model)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.SerialNumber)
                .IsRequired()
                .HasMaxLength(100);

            builder.HasMany(x => x.Filaments);
        }
    }
}
