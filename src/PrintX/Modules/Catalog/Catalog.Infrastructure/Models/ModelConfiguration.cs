using Catalog.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Catalog.Infrastructure.Models;

internal sealed class ModelConfiguration : IEntityTypeConfiguration<Model>
{
    public void Configure(EntityTypeBuilder<Model> builder)
    {
        builder.ToTable("models");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(m => m.OwnerId).HasColumnName("owner_id").HasMaxLength(Model.OwnerMaxLength);
        builder.Property(m => m.Name).HasColumnName("name").HasMaxLength(Model.NameMaxLength);
        builder.Property(m => m.Description).HasColumnName("description").HasMaxLength(Model.DescriptionMaxLength);
        builder.Property(m => m.CreatedAt).HasColumnName("created_at");

        // Every query is owner-scoped; the list pages newest first.
        builder.HasIndex(m => new { m.OwnerId, m.CreatedAt });
    }
}
