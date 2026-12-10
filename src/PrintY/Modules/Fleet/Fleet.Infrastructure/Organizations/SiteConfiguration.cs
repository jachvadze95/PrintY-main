using Fleet.Domain;
using Fleet.Domain.Organizations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fleet.Infrastructure.Organizations;

internal sealed class SiteConfiguration : IEntityTypeConfiguration<Site>
{
    /// <summary>The private property that holds the upper-case name, the database backstop of the unique-name rule.</summary>
    internal const string NormalizedName = "NormalizedName";

    /// <summary>The unique index on <c>(organization_id, normalized_name)</c>; a violation is <c>Fleet.Site.NameTaken</c>.</summary>
    internal const string NameUniqueIndex = "IX_sites_organization_id_normalized_name";

    public void Configure(EntityTypeBuilder<Site> builder)
    {
        builder.ToTable("sites");
        builder.HasKey(s => s.Id);

        // Assigned by the domain, never by the database: a new site reached through its organization is inserted.
        builder.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(s => s.OrganizationId).HasColumnName("organization_id");
        builder.Property(s => s.Name).HasColumnName("name").HasMaxLength(Names.MaxLength);
        builder.Property<string>(NormalizedName).HasColumnName("normalized_name").HasMaxLength(Names.MaxLength);
        builder.Property(s => s.CreatedAt).HasColumnName("created_at");

        // Two requests racing past the aggregate's check: the loser fails here, answered as Fleet.Site.NameTaken (409).
        builder.HasIndex(nameof(Site.OrganizationId), NormalizedName).IsUnique().HasDatabaseName(NameUniqueIndex);
    }
}
