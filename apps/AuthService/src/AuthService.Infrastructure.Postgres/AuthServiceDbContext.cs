using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Postgres;

public sealed class AuthServiceDbContext(DbContextOptions<AuthServiceDbContext> options) : DbContext(options);
