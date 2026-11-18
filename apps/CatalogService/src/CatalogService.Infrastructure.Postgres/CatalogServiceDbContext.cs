using Microsoft.EntityFrameworkCore;

namespace CatalogService.Infrastructure.Postgres;

public sealed class CatalogServiceDbContext(DbContextOptions<CatalogServiceDbContext> options) : DbContext(options);
