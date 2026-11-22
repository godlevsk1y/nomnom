using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Infrastructure.Postgres.Configurations;

internal sealed class IngredientConfiguration : IEntityTypeConfiguration<Ingredient>
{
    public void Configure(EntityTypeBuilder<Ingredient> builder)
    {
        builder.ToTable("ingredients");

        builder.HasKey(ingredient => new { ingredient.DishId, ingredient.ProductId });

        builder.Property(ingredient => ingredient.DishId)
            .HasConversion(id => id.Value, value => DishId.Create(value).Value)
            .HasColumnName("dish_id");

        builder.Property(ingredient => ingredient.ProductId)
            .HasConversion(id => id.Value, value => ProductId.Create(value).Value)
            .HasColumnName("product_id");

        builder.ComplexProperty(ingredient => ingredient.Weight, weight =>
            weight.Property(value => value.Value)
                .HasColumnName("weight_grams"));

        builder.HasOne<Dish>()
            .WithMany()
            .HasForeignKey(ingredient => ingredient.DishId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(ingredient => ingredient.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        ImmutableEntityMaterialization.Configure(builder);
    }
}
