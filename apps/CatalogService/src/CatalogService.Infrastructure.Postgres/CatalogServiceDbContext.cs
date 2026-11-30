using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Infrastructure.Postgres;

public sealed class CatalogServiceDbContext(DbContextOptions<CatalogServiceDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Base> Bases => Set<Base>();

    // Dish deletion and all recipe writes take this lock before changing their rows.
    internal async Task<bool> LockActiveDishAsync(DishId id, CancellationToken cancellationToken)
    {
        var lockedId = await Database.SqlQuery<Guid?>($"""
            SELECT id FROM dishes WHERE id = {id.Value} AND deleted_at IS NULL FOR UPDATE
            """).AsAsyncEnumerable().SingleOrDefaultAsync(cancellationToken);
        return lockedId.HasValue;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogServiceDbContext).Assembly);
}
