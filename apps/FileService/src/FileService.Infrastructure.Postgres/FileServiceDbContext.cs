using Microsoft.EntityFrameworkCore;

namespace FileService.Infrastructure.Postgres;

public sealed class FileServiceDbContext(DbContextOptions<FileServiceDbContext> options) : DbContext(options);
