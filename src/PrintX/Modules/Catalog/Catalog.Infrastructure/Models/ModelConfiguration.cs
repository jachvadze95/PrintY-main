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

        // PostgreSQL's row version: two uploads racing for one model cannot both attach a file.
        builder.Property<uint>("xmin").HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        builder.OwnsOne(m => m.File, file =>
        {
            file.Property(f => f.StorageKey).HasColumnName("file_storage_key").HasMaxLength(ModelFile.StorageKeyMaxLength);
            file.Property(f => f.FileName).HasColumnName("file_name").HasMaxLength(ModelFile.FileNameMaxLength);
            file.Property(f => f.Format).HasColumnName("file_format").HasConversion<string>().HasMaxLength(16);
            file.Property(f => f.SizeBytes).HasColumnName("file_size_bytes");
            file.Property(f => f.Sha256).HasColumnName("file_sha256").HasMaxLength(ModelFile.Sha256HexLength).IsFixedLength();
            file.Property(f => f.UploadedAt).HasColumnName("file_uploaded_at");
        });

        // Every query is owner-scoped; the list pages newest first.
        builder.HasIndex(m => new { m.OwnerId, m.CreatedAt });
    }
}
