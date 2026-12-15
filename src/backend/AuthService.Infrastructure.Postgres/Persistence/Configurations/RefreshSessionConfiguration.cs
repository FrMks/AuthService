using AuthService.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuthService.Infrastructure.Postgres.Persistence.Configurations;

public sealed class RefreshSessionConfiguration : IEntityTypeConfiguration<RefreshSession>
{
    public void Configure(EntityTypeBuilder<RefreshSession> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("refresh_sessions", "auth");
        builder.HasKey(session => session.Id);

        builder.Property(session => session.Id).HasColumnName("id");
        builder.Property(session => session.UserId).HasColumnName("user_id");
        builder.Property(session => session.FamilyId).HasColumnName("family_id");
        builder.Property(session => session.TokenHash)
            .HasColumnName("token_hash")
            .HasMaxLength(64)
            .IsRequired();
        builder.Property(session => session.CreatedAt).HasColumnName("created_at");
        builder.Property(session => session.ExpiresAt).HasColumnName("expires_at");
        builder.Property(session => session.RevokedAt).HasColumnName("revoked_at");
        builder.Property(session => session.ReplacedById).HasColumnName("replaced_by_id");

        builder.HasIndex(session => session.TokenHash).IsUnique();
        builder.HasIndex(session => session.FamilyId);

        // У Account может быть несколько RefreshSession, но у RefreshSession только один Account.
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(session => session.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        // У RefreshSession может быть несколько потомков, но у потомка только один родитель.
        builder.HasOne<RefreshSession>()
            .WithMany()
            .HasForeignKey(session => session.ReplacedById)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
