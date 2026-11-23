using System.IO;
using System.Net;
using System.Net.Http;
using Desktop.Services.Http;
using FileService.Contracts.Photos;

namespace Desktop.Services.Files;

internal sealed class FileApiClient(HttpClient httpClient, ApiSession session)
{
    private const string InvalidResponse = "Служба фотографий вернула неожиданный ответ.";
    private const string ServiceUnavailable = "Не удалось связаться со службой фотографий.";

    private readonly ApiClient _api = new(httpClient, InvalidResponse, ServiceUnavailable);
    private readonly SemaphoreSlim _photoRequests = new(6);

    public async Task<Guid> UploadPhotoAsync(string path)
    {
        using var stream = OpenPhoto(path);
        using var request = session.CreateRequest(HttpMethod.Post, "photos");
        var form = new MultipartFormDataContent();
        request.Content = form;
        form.Add(new StreamContent(stream), "photo", Path.GetFileName(path));

        var response = await session.SendAsync<UploadPhotoResponse>(_api, request, HttpStatusCode.Created);
        if (response.PhotoId == Guid.Empty)
            throw new ApiException(InvalidResponse);

        return response.PhotoId;
    }

    public async Task<byte[]?> GetPhotoAsync(Guid photoId, CancellationToken cancellationToken)
    {
        await _photoRequests.WaitAsync(cancellationToken);
        try
        {
            return await httpClient.GetByteArrayAsync($"photos/{photoId}", cancellationToken);
        }
        catch (Exception exception) when (
            exception is HttpRequestException or IOException ||
            exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            _photoRequests.Release();
        }
    }

    private static FileStream OpenPhoto(string path)
    {
        try
        {
            return File.OpenRead(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ApiException("Не удалось прочитать выбранный файл.");
        }
    }
}
