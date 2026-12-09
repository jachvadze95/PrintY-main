using Fleet.Domain;
using Fleet.Domain.Organizations;
using Fleet.Domain.Printers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fleet.Infrastructure.Printers;

internal sealed class PrinterConfiguration : IEntityTypeConfiguration<Printer>
{
    /// <summary>The private property that holds the upper-case serial number, the database backstop of the unique-serial rule.</summary>
    internal const string NormalizedSerialNumber = "NormalizedSerialNumber";

    /// <summary>The unique index on <c>(organization_id, normalized_serial_number)</c>; a violation is <c>Fleet.Printer.SerialNumberTaken</c>.</summary>
    internal const string SerialNumberUniqueIndex = "IX_printers_organization_id_normalized_serial_number";

    public void Configure(EntityTypeBuilder<Printer> builder)
    {
        builder.ToTable("printers");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(p => p.SiteId).HasColumnName("site_id");
        builder.Property(p => p.OrganizationId).HasColumnName("organization_id");
        builder.Property(p => p.Name).HasColumnName("name").HasMaxLength(Names.MaxLength);
        builder.Property(p => p.Manufacturer).HasColumnName("manufacturer").HasMaxLength(Printer.TextMaxLength);
        builder.Property(p => p.Model).HasColumnName("model").HasMaxLength(Printer.TextMaxLength);
        builder.Property(p => p.SerialNumber).HasColumnName("serial_number").HasMaxLength(Printer.TextMaxLength);
        builder.Property<string>(NormalizedSerialNumber).HasColumnName("normalized_serial_number").HasMaxLength(Printer.TextMaxLength);
        builder.Property(p => p.NozzleSize).HasColumnName("nozzle_size").HasPrecision(5, Printer.NozzleSizeDecimals);
        builder.Property(p => p.CreatedAt).HasColumnName("created_at");

        // Same schema (ADR 0003): real foreign keys, without navigations; a printer is its own aggregate.
        builder.HasOne<Site>().WithMany().HasForeignKey(p => p.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Organization>().WithMany().HasForeignKey(p => p.OrganizationId).OnDelete(DeleteBehavior.Restrict);

        // Two requests racing past the handler's check: the loser fails here, answered as Fleet.Printer.SerialNumberTaken (409).
        builder.HasIndex(nameof(Printer.OrganizationId), NormalizedSerialNumber).IsUnique().HasDatabaseName(SerialNumberUniqueIndex);
        builder.HasIndex(p => p.SiteId);
    }
}
