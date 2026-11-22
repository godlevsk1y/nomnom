using CSharpFunctionalExtensions;
using FileService.Domain.Models;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;

namespace FileService.Core.Features.Photos.Commands.UploadPhoto;

public record UploadPhotoCommand(byte[] Content) : ICommand
{
    public static UnitResult<Error> ValidateFileSize(long length) => Photo.ValidateFileSize(length);
}
