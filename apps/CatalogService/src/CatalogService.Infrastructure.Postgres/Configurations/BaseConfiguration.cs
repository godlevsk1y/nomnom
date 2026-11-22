using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Infrastructure.Postgres.Configurations;

internal sealed class BaseConfiguration : IEntityTypeConfiguration<Base>
{
    public void Configure(EntityTypeBuilder<Base> builder)
    {
        builder.ToTable("bases");

        builder.HasKey(dishBase => dishBase.Id);

        builder.Property(dishBase => dishBase.Id)
            .HasConversion(id => id.Value, value => BaseId.Create(value).Value)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.ComplexProperty(dishBase => dishBase.Name, name =>
            name.Property(value => value.Value)
                .HasColumnName("name")
                .HasMaxLength(CatalogName.MaxLength));

        ImmutableEntityMaterialization.Configure(builder);
    }
}
