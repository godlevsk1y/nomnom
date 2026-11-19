using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuthService.Infrastructure.Postgres.Configurations;

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("accounts");
        builder.HasKey(account => account.Id);
        builder.Property(account => account.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(account => account.Login)
            .HasColumnName("login")
            .HasMaxLength(50)
            .HasConversion(login => login.Value, value => Login.Create(value).Value)
            .IsRequired()
            .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        builder.Property<string>("NormalizedLogin")
            .HasColumnName("normalized_login")
            .HasComputedColumnSql("""upper(login COLLATE "C")""", stored: true)
            .IsRequired();
        builder.HasIndex("NormalizedLogin").IsUnique().HasDatabaseName("uq_accounts_normalized_login");
        builder.Property(account => account.FirstName).HasColumnName("first_name")
            .HasConversion(name => name.Value, value => PersonalName.Create(value, "FirstName").Value).IsRequired();
        builder.Property(account => account.LastName).HasColumnName("last_name")
            .HasConversion(name => name.Value, value => PersonalName.Create(value, "LastName").Value).IsRequired();
        builder.Property(account => account.PasswordHash).HasColumnName("password_hash").IsRequired();
        builder.Property(account => account.Role).HasColumnName("role").HasConversion<string>().IsRequired();
        builder.Property(account => account.State).HasColumnName("state").HasConversion<string>().IsRequired();
    }
}
