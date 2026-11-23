using System.IO;
using System.Net.Http;

namespace Desktop.Services.Files;

internal sealed class FileApiClient(HttpClient httpClient)
{
    private readonly SemaphoreSlim _photoRequests = new(6);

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
}
