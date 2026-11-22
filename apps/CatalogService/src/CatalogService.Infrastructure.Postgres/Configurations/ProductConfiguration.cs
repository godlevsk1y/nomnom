using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Infrastructure.Postgres.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    internal const string ActiveNameUniqueIndex = "uq_products_name";

    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");

        builder.HasKey(product => product.Id);

        builder.Property(product => product.Id)
            .HasConversion(id => id.Value, value => ProductId.Create(value).Value)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(product => product.AuthorId).HasColumnName("author_id");
        builder.Property(product => product.LastEditorId).HasColumnName("last_editor_id");
        builder.Property(product => product.CreatedAt).HasColumnName("created_at");
        builder.Property(product => product.LastModifiedAt).HasColumnName("last_modified_at");
        builder.Property(product => product.DeletedAt).HasColumnName("deleted_at");
        builder.Property(product => product.DeletionObservedAt).HasColumnName("deletion_observed_at");

        builder.HasIndex(product => product.DeletedAt).HasFilter("deleted_at IS NOT NULL");

        // EF Core 10 cannot index a complex property. The migration creates the unique name index.
        builder.ComplexProperty(product => product.Name, name =>
        {
            name.Property(value => value.Value)
                .HasColumnName("name")
                .HasMaxLength(CatalogName.MaxLength);
        });

        builder.ComplexProperty(product => product.Nutrients, nutrients =>
        {
            nutrients.Property(value => value.Protein)
                .HasColumnName("protein")
                .HasPrecision(5, 2);

            nutrients.Property(value => value.Fat)
                .HasColumnName("fat")
                .HasPrecision(5, 2);

            nutrients.Property(value => value.Carbohydrates)
                .HasColumnName("carbohydrates")
                .HasPrecision(5, 2);
        });
    }
}
