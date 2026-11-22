using CSharpFunctionalExtensions;
using FileService.Contracts.Photos;
using FileService.Domain.Models;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;

namespace FileService.Core.Features.Photos.Commands.UploadPhoto;

public sealed class UploadPhotoHandler(IPhotosRepository photosRepository)
    : ICommandHandler<UploadPhotoCommand, UploadPhotoResponse>
{
    public async Task<Result<UploadPhotoResponse, Error>> Handle(
        UploadPhotoCommand command, CancellationToken cancellationToken)
    {
        var result = Photo.Create(command.Content);
        if (result.IsFailure)
        {
            return result.Error;
        }

        var photo = result.Value;
        await photosRepository.SaveAsync(photo, cancellationToken);

        return new UploadPhotoResponse(photo.Id);
    }
}
