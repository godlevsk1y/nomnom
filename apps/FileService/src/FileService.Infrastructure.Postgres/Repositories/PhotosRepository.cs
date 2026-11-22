using FileService.Core.Features.Photos;
using FileService.Domain.Models;

namespace FileService.Infrastructure.Postgres.Repositories;

public sealed class PhotosRepository(FileServiceDbContext context) : IPhotosRepository
{
    public async Task SaveAsync(Photo photo, CancellationToken cancellationToken)
    {
        await context.Photos.AddAsync(photo, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }
}
