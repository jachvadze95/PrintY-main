using Accounts.Domain.Profiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Accounts.Infrastructure.Profiles;

internal sealed class ProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable("profiles");
        builder.HasKey(p => p.UserId);

        builder.Property(p => p.UserId).HasColumnName("user_id").HasMaxLength(UserProfile.UserIdMaxLength).ValueGeneratedNever();
        builder.Property(p => p.DisplayName).HasColumnName("display_name").HasMaxLength(UserProfile.DisplayNameMaxLength);
        builder.Property(p => p.CreatedAt).HasColumnName("created_at");
        builder.Property(p => p.UpdatedAt).HasColumnName("updated_at");
    }
}
