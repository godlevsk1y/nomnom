using FileService.Domain.Models;

namespace FileService.Core.Features.Photos;

public interface IPhotosRepository
{
    Task SaveAsync(Photo photo, CancellationToken cancellationToken);
}
