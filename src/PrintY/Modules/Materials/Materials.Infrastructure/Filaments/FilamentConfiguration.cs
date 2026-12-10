using Materials.Domain.Filaments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Filaments;

internal sealed class FilamentConfiguration : IEntityTypeConfiguration<Filament>
{
    /// <summary>The longest <see cref="Material"/> name the column holds.</summary>
    internal const int MaterialMaxLength = 16;

    public void Configure(EntityTypeBuilder<Filament> builder)
    {
        builder.ToTable("filaments");
        builder.HasKey(f => f.Id);

        builder.Property(f => f.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(f => f.OrganizationId).HasColumnName("organization_id");
        builder.Property(f => f.Name).HasColumnName("name").HasMaxLength(Filament.NameMaxLength);
        builder.Property(f => f.Brand).HasColumnName("brand").HasMaxLength(Filament.BrandMaxLength);
        builder.Property(f => f.Color).HasColumnName("color").HasMaxLength(Filament.ColorMaxLength);
        // The name, not the number: reordering the enum never changes stored data.
        builder.Property(f => f.Material).HasColumnName("material").HasConversion<string>().HasMaxLength(MaterialMaxLength);
        builder.Property(f => f.Diameter).HasColumnName("diameter").HasPrecision(4, Filament.DiameterDecimals);
        builder.Property(f => f.Temperature).HasColumnName("temperature");
        builder.Property(f => f.BedTemperature).HasColumnName("bed_temperature");
        builder.Property(f => f.CreatedAt).HasColumnName("created_at");

        // No foreign key to fleet.organizations: another module's schema (coding.md rule 9). Every query is owner-scoped (ADR 0007).
        builder.HasIndex(f => f.OrganizationId);
    }
}
