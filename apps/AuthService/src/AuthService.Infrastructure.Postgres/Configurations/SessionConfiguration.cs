using AuthService.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuthService.Infrastructure.Postgres.Configurations;

public class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("sessions");

        builder.HasKey(session => session.Id);

        builder.Property(session => session.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(session => session.AccountId)
            .HasColumnName("account_id");

        builder.Property(session => session.TokenHash)
            .HasColumnName("token_hash")
            .IsRequired();

        builder.Property(session => session.CreatedAt)
            .HasColumnName("created_at");

        builder.Property(session => session.ExpiresAt)
            .HasColumnName("expires_at");

        builder.HasIndex(session => session.TokenHash)
            .IsUnique()
            .HasDatabaseName("uq_sessions_token_hash");

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(session => session.AccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
