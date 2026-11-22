using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Infrastructure.Postgres.Configurations;

internal sealed class DishConfiguration : IEntityTypeConfiguration<Dish>
{
    internal const string PhotoUniqueIndex = "uq_dishes_photo_id";

    public void Configure(EntityTypeBuilder<Dish> builder)
    {
        builder.ToTable("dishes");

        builder.HasKey(dish => dish.Id);

        builder.Property(dish => dish.Id)
            .HasConversion(id => id.Value, value => DishId.Create(value).Value)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property<long>("CreationOrder").HasColumnName("creation_order").UseIdentityAlwaysColumn();
        builder.Property(dish => dish.AuthorId).HasColumnName("author_id");
        builder.Property(dish => dish.LastEditorId).HasColumnName("last_editor_id");
        builder.Property(dish => dish.ModifiedAt).HasColumnName("modified_at");
        builder.Property(dish => dish.DeletedAt).HasColumnName("deleted_at");

        builder.ComplexProperty(dish => dish.Name, name =>
            name.Property(value => value.Value)
                .HasColumnName("name")
                .HasMaxLength(CatalogName.MaxLength));

        builder.ComplexProperty(dish => dish.Yield, yield =>
            yield.Property(value => value.Value)
                .HasColumnName("yield_grams"));

        builder.Property(dish => dish.CategoryId)
            .HasConversion(id => id.Value, value => CategoryId.Create(value).Value)
            .HasColumnName("category_id");

        builder.Property(dish => dish.BaseId)
            .HasConversion(id => id.Value, value => BaseId.Create(value).Value)
            .HasColumnName("base_id");

        builder.Property(dish => dish.PhotoId)
            .HasConversion(id => id!.Value, value => PhotoId.Create(value).Value)
            .HasColumnName("photo_id");

        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(dish => dish.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Base>()
            .WithMany()
            .HasForeignKey(dish => dish.BaseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(dish => dish.PhotoId)
            .IsUnique()
            .HasDatabaseName(PhotoUniqueIndex);
    }
}
