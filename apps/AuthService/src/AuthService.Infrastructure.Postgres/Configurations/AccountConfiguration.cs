using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuthService.Infrastructure.Postgres.Configurations;

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public const string LoginUniqueIndexName = "uq_accounts_login";

    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable(
            "accounts",
            table =>
                table.HasCheckConstraint(
                    "ck_accounts_login_lowercase",
                    """login = lower(login COLLATE "C")"""));

        builder.HasKey(account => account.Id);

        builder.Property(account => account.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        // EF Core 10 cannot index complex properties; the migration creates the unique login index.
        builder.ComplexProperty(account => account.Login, login =>
        {
            login.Property(value => value.Value)
                .HasColumnName("login")
                .HasMaxLength(Login.MaxLength)
                .IsRequired();
        });

        builder.ComplexProperty(account => account.Name, name =>
        {
            name.Property(value => value.FirstName)
                .HasColumnName("first_name")
                .IsRequired();

            name.Property(value => value.LastName)
                .HasColumnName("last_name")
                .IsRequired();
        });

        builder.Property(account => account.Patronymic).HasColumnName("patronymic");
        builder.Property(account => account.BirthDate).HasColumnName("birth_date");
        builder.Property(account => account.PhoneNumber).HasColumnName("phone_number");
        builder.Property(account => account.Address).HasColumnName("address");

        builder.Property(account => account.PasswordHash)
            .HasColumnName("password_hash")
            .IsRequired();

        builder.Property(account => account.Role)
            .HasColumnName("role")
            .HasConversion<string>()
            .IsRequired();

        builder.Property(account => account.State)
            .HasColumnName("state")
            .HasConversion<string>()
            .IsRequired();
    }
}
