using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;
using SkiaSharp;

namespace FileService.Domain.Models;

public sealed class Photo
{
    private const int MaxFileSize = 5 * 1024 * 1024;
    private const int MaxPixelCount = 16_000_000;

    // Skia can decode all the pixels without reading the final PNG chunk.
    private static ReadOnlySpan<byte> PngEndChunk =>
        [0, 0, 0, 0, (byte)'I', (byte)'E', (byte)'N', (byte)'D', 0xAE, 0x42, 0x60, 0x82];

    public Guid Id { get; }
    public string MediaType { get; }
    public byte[] Content { get; }

    private Photo(Guid id, string mediaType, byte[] content)
    {
        Id = id;
        MediaType = mediaType;
        Content = content;
    }

    public static UnitResult<Error> ValidateFileSize(long length) =>
        length > MaxFileSize ? PhotoUploadErrors.TooLarge() : UnitResult.Success<Error>();

    public static Result<Photo, Error> Create(byte[] content)
    {
        var sizeValidation = ValidateFileSize(content.Length);
        if (sizeValidation.IsFailure)
        {
            return sizeValidation.Error;
        }

        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        var mediaType = codec?.EncodedFormat switch
        {
            SKEncodedImageFormat.Jpeg => "image/jpeg",
            SKEncodedImageFormat.Png when content.AsSpan().EndsWith(PngEndChunk) => "image/png",
            _ => null,
        };

        if (codec is null || mediaType is null)
        {
            return PhotoUploadErrors.InvalidImage();
        }

        var info = codec.Info;
        if ((long)info.Width * info.Height > MaxPixelCount)
        {
            return PhotoUploadErrors.TooManyPixels();
        }

        return codec.GetPixels(out _) == SKCodecResult.Success
            ? new Photo(Guid.NewGuid(), mediaType, content)
            : PhotoUploadErrors.InvalidImage();
    }
}
