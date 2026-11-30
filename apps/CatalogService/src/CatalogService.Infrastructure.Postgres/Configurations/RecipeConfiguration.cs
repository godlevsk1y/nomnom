using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Infrastructure.Postgres.Configurations;

internal sealed class RecipeConfiguration : IEntityTypeConfiguration<Recipe>
{
    public void Configure(EntityTypeBuilder<Recipe> builder)
    {
        builder.ToTable("recipes");

        builder.HasKey(recipe => recipe.Id);

        builder.Property(recipe => recipe.Id)
            .HasConversion(id => id.Value, value => RecipeId.Create(value).Value)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.ComplexProperty(recipe => recipe.Name, name =>
            name.Property(value => value.Value)
                .HasColumnName("name")
                .HasMaxLength(CatalogName.MaxLength));

        builder.ComplexProperty(recipe => recipe.PreparationText, preparationText =>
            preparationText.Property(value => value.Value)
                .HasColumnName("preparation_text")
                .HasMaxLength(PreparationText.MaxLength));

        builder.Property(recipe => recipe.DishId)
            .HasConversion(id => id.Value, value => DishId.Create(value).Value)
            .HasColumnName("dish_id");

        builder.Property(recipe => recipe.ModifiedAt).HasColumnName("modified_at");
        builder.Property(recipe => recipe.DeletedAt).HasColumnName("deleted_at");

        builder.HasIndex(recipe => recipe.DeletedAt).HasFilter("deleted_at IS NOT NULL");

        builder.HasOne<Dish>()
            .WithMany()
            .HasForeignKey(recipe => recipe.DishId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
