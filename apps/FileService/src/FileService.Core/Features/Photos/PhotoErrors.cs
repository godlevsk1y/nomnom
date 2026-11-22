using Godleback.Shared.Kernel.Errors;

namespace FileService.Core.Features.Photos;

public static class PhotoErrors
{
    public static Error FileRequired() => Error.Validation(new ErrorMessage(
        "photo.file_required", "Загрузите одну фотографию в поле photo.", "photo"));

    public static Error NotFound() => Error.NotFound(new ErrorMessage(
        "photo.not_found", "Фотография не найдена."));
}
