using CSharpFunctionalExtensions;
using FileService.Contracts.Photos;
using FileService.Core.Features.Photos;
using FileService.Core.Features.Photos.Commands.UploadPhoto;
using FileService.Core.Features.Photos.Queries.GetPhoto;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using Microsoft.AspNetCore.Mvc;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace FileService.Web.Endpoints;

public static class PhotosEndpoints
{
    private const int MaxRequestSize = 6 * 1024 * 1024;

    public static WebApplication MapPhotosEndpoints(this WebApplication app)
    {
        app.MapGet("photos/{photoId:guid}", GetPhotoAsync)
            .AllowAnonymous();

        app.MapPost("photos", UploadPhotoAsync)
            .RequireAuthorization(policy => policy.RequireRole("Administrator", "Manager"))
            .DisableAntiforgery()
            .WithMetadata(
                new RequestSizeLimitAttribute(MaxRequestSize),
                new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaxRequestSize });

        return app;
    }

    private static async Task<IResult> UploadPhotoAsync(
        [FromForm] IFormFile? photo,
        [FromServices] ICommandHandler<UploadPhotoCommand, UploadPhotoResponse> handler,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (photo is null || request.Form.Files.Count != 1)
        {
            return EndpointResults.Error(PhotoErrors.FileRequired());
        }

        var sizeValidation = UploadPhotoCommand.ValidateFileSize(photo.Length);
        if (sizeValidation.IsFailure)
        {
            return Results.Json(Envelope.Failure(sizeValidation.Error), statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        var content = new byte[photo.Length];
        await using var stream = photo.OpenReadStream();
        await stream.ReadExactlyAsync(content, cancellationToken);

        var result = await handler.Handle(new UploadPhotoCommand(content), cancellationToken);
        return result.IsFailure
            ? EndpointResults.Error(result.Error)
            : EndpointResults.Created(string.Empty, result.Value);
    }

    private static async Task<IResult> GetPhotoAsync(
        Guid photoId,
        [FromServices] IQueryHandler<GetPhotoQuery, Result<PhotoContent, Error>> handler,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new GetPhotoQuery(photoId), cancellationToken);
        if (result.IsFailure)
        {
            return EndpointResults.Error(result.Error);
        }

        context.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.File(result.Value.Content, result.Value.MediaType);
    }
}
