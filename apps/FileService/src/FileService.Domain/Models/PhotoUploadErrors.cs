using Godleback.Shared.Kernel.Errors;

namespace FileService.Domain.Models;

internal static class PhotoUploadErrors
{
    public static Error InvalidImage() => Error.Validation(new ErrorMessage(
        "photo.invalid_image", "Выберите корректное изображение JPEG или PNG.", "photo"));

    public static Error TooLarge() => Error.BadRequest(new ErrorMessage(
        "photo.too_large", "Размер фотографии не должен превышать 5 МиБ.", "photo"));

    public static Error TooManyPixels() => Error.Validation(new ErrorMessage(
        "photo.too_many_pixels", "Фотография не должна содержать более 16 миллионов пикселей.", "photo"));
}
