using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Desktop.Services.Http;

internal sealed class ApiClient(HttpClient httpClient, string invalidResponse, string serviceUnavailable)
{
    public static HttpRequestMessage CreateAuthorizedRequest(HttpMethod method, string path, string token) => new(method, path)
    {
        Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) }
    };

    public async Task<T> SendAsync<T>(
        HttpRequestMessage request, HttpStatusCode successStatus, CancellationToken cancellationToken) where T : class
    {
        var result = await SendAsync(request, successStatus, cancellationToken);
        try
        {
            return result.Deserialize<T>(JsonSerializerOptions.Web) ?? throw new ApiException(invalidResponse);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new ApiException(invalidResponse);
        }
    }

    public async Task<JsonElement> SendAsync(
        HttpRequestMessage request, HttpStatusCode successStatus, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (response.StatusCode == successStatus && successStatus == HttpStatusCode.NoContent)
                return default;

            if (response.StatusCode >= HttpStatusCode.InternalServerError)
                throw new ApiException(serviceUnavailable, response.StatusCode);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new ApiException(RateLimitMessage(response.Headers.RetryAfter), response.StatusCode);

            var currentRole = response.StatusCode == HttpStatusCode.Forbidden &&
                response.Headers.TryGetValues("X-Current-Role", out var roles) ? roles.FirstOrDefault() : null;
            var body = await ReadBodyAsync(response, cancellationToken);
            if (body.ValueKind == JsonValueKind.Object)
            {
                if (response.StatusCode == successStatus &&
                    body.TryGetProperty("result", out var result))
                {
                    return result;
                }

                if (!response.IsSuccessStatusCode &&
                    body.TryGetProperty("error", out var error) &&
                    error.ValueKind == JsonValueKind.Object &&
                    ReadErrorMessage(error) is { } details)
                {
                    throw new ApiException(details, response.StatusCode, currentRole);
                }
            }

            var status = response.IsSuccessStatusCode ? (HttpStatusCode?)null : response.StatusCode;
            var message = status switch
            {
                HttpStatusCode.Unauthorized => "Сессия недействительна. Войдите снова.",
                HttpStatusCode.Forbidden => "Недостаточно прав для выполнения операции.",
                HttpStatusCode.RequestEntityTooLarge => "Размер запроса превышает допустимый предел.",
                _ => invalidResponse
            };
            throw new ApiException(message, status, currentRole);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException(serviceUnavailable);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw new ApiException(serviceUnavailable);
        }
    }

    private static async Task<JsonElement> ReadBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return default;
        }
    }

    private static string? ReadErrorMessage(JsonElement error)
    {
        if (!error.TryGetProperty("messages", out var messages) || messages.ValueKind != JsonValueKind.Array)
            return null;

        var details = new List<string>();
        foreach (var item in messages.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("message", out var message) &&
                message.ValueKind == JsonValueKind.String && message.GetString() is { Length: > 0 } text)
            {
                details.Add(text);
            }
        }

        return details.Count > 0 ? string.Join(Environment.NewLine, details) : null;
    }

    private static string RateLimitMessage(RetryConditionHeaderValue? retryAfter)
    {
        var delay = retryAfter?.Delta ?? retryAfter?.Date - DateTimeOffset.UtcNow;
        var seconds = Math.Ceiling(delay?.TotalSeconds ?? 0);
        return seconds > 0
            ? $"Слишком много попыток. Повторите попытку через {seconds} сек."
            : "Слишком много попыток. Повторите попытку позже.";
    }
}
