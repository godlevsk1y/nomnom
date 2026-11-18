using Microsoft.EntityFrameworkCore;

namespace CatalogService.Infrastructure.Postgres;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options);
