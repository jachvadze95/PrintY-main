using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PrintY.PrinterManager.Models.Entities;

namespace PrintY.PrinterManager.Infrastructure.Persistence.EntityConfiguations
{
    public class FilamentEntityConfiguration : IEntityTypeConfiguration<Filament>
    {
        public void Configure(EntityTypeBuilder<Filament> builder)
        {
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(100);
            builder.Property(x => x.Manufacturer)
                .IsRequired()
                .HasMaxLength(100);
            builder.Property(x => x.Weight)
                .IsRequired();
            builder.Property(x => x.Color)
                .IsRequired()
                .HasMaxLength(100);
            builder.Property(x => x.Material)
                .IsRequired();
        }
    }
}
