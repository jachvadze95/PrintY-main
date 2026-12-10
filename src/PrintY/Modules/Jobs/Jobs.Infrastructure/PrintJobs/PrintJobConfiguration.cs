using Jobs.Domain.PrintJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Jobs.Infrastructure.PrintJobs;

internal sealed class PrintJobConfiguration : IEntityTypeConfiguration<PrintJob>
{
    /// <summary>The longest <see cref="PrintJobStatus"/> name the column holds.</summary>
    internal const int StatusMaxLength = 16;

    public void Configure(EntityTypeBuilder<PrintJob> builder)
    {
        builder.ToTable("print_jobs");
        builder.HasKey(j => j.Id);

        builder.Property(j => j.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(j => j.OrganizationId).HasColumnName("organization_id");
        // Null until a printer is assigned (ADR 0016).
        builder.Property(j => j.PrinterId).HasColumnName("printer_id");
        builder.Property(j => j.ModelKey).HasColumnName("model_key").HasMaxLength(PrintJob.ModelKeyMaxLength);
        builder.Property(j => j.Comment).HasColumnName("comment").HasMaxLength(PrintJob.CommentMaxLength);
        // The name, not the number: reordering the enum never changes stored data.
        builder.Property(j => j.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(StatusMaxLength);
        builder.Property(j => j.CreatedAt).HasColumnName("created_at");

        // No foreign keys to fleet.*: another module's schema (coding.md rule 9). Every query is owner-scoped (ADR 0007).
        builder.HasIndex(j => j.OrganizationId);
        builder.HasIndex(j => j.PrinterId);
    }
}
