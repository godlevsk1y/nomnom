using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AuthService.Contracts.Accounts;
using AuthService.Contracts.Sessions;
using Desktop.Models.Accounts;

namespace Desktop.Services.Authentication;

internal sealed partial class AuthApiClient(HttpClient httpClient)
{
    private const string InvalidResponse = "Служба авторизации вернула неожиданный ответ. Повторите попытку позже.";
    private const string ServiceUnavailable = "Не удалось связаться со службой авторизации. Повторите попытку позже.";

    public async Task<LoginResponse> SignInAsync(LoginRequest credentials, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "login")
        {
            Content = JsonContent.Create(credentials)
        };

        var session = await SendAsync<LoginResponse>(request, HttpStatusCode.OK, cancellationToken);
        if (session.Token is not { Length: 43 } ||
            session.Token.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')) ||
            !IsValidAccount(session.Account))
        {
            throw new AuthApiException(InvalidResponse);
        }

        return session;
    }

    public async Task<AccountDto> RegisterAsync(RegisterAccountRequest registration, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "register")
        {
            Content = JsonContent.Create(registration)
        };

        try
        {
            return await ReadAccountAsync(request, HttpStatusCode.Created, cancellationToken);
        }
        catch (AuthApiException exception) when (exception.OutcomeUnconfirmed)
        {
            throw new AuthApiException("Результат регистрации не подтверждён. Попробуйте войти с указанным логином, прежде чем повторять регистрацию.");
        }
    }

    public async Task<SessionResponse> GetCurrentSessionAsync(string token, CancellationToken cancellationToken)
    {
        using var request = CreateAuthorizedRequest(HttpMethod.Get, "session", token);
        var session = await SendAsync<SessionResponse>(request, HttpStatusCode.OK, cancellationToken);
        if (!IsValidProfile(session.AccountId, session.FirstName, session.LastName, session.Role))
            throw new AuthApiException(InvalidResponse);

        return session;
    }

    public async Task SignOutAsync(string token, CancellationToken cancellationToken)
    {
        using var request = CreateAuthorizedRequest(HttpMethod.Delete, "session", token);
        var result = await SendAsync<LogoutResponse>(request, HttpStatusCode.OK, cancellationToken);
        if (!result.SignedOut)
            throw new AuthApiException(InvalidResponse);
    }

    private static HttpRequestMessage CreateAuthorizedRequest(HttpMethod method, string path, string token) => new(method, path)
    {
        Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) }
    };

    private async Task<T> SendAsync<T>(
        HttpRequestMessage request, HttpStatusCode successStatus, CancellationToken cancellationToken) where T : class
    {
        var result = await SendAsync(request, successStatus, cancellationToken);
        try
        {
            return result.Deserialize<T>(JsonSerializerOptions.Web) ?? throw new AuthApiException(InvalidResponse);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new AuthApiException(InvalidResponse);
        }
    }

    private async Task<JsonElement> SendAsync(
        HttpRequestMessage request, HttpStatusCode successStatus, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (response.StatusCode == successStatus && successStatus == HttpStatusCode.NoContent)
                return default;

            if (response.StatusCode >= HttpStatusCode.InternalServerError)
                throw new AuthApiException(ServiceUnavailable, response.StatusCode);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new AuthApiException(RateLimitMessage(response.Headers.RetryAfter), response.StatusCode);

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
                    throw new AuthApiException(details, response.StatusCode);
                }
            }

            var status = response.IsSuccessStatusCode ? (HttpStatusCode?)null : response.StatusCode;
            throw new AuthApiException(InvalidResponse, status);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AuthApiException(ServiceUnavailable);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw new AuthApiException(ServiceUnavailable);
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

    private static bool IsValidProfile(Guid id, string firstName, string lastName, string role) =>
        id != Guid.Empty && !string.IsNullOrWhiteSpace(firstName) && !string.IsNullOrWhiteSpace(lastName) &&
        role is AccountRole.Administrator or AccountRole.Chef or AccountRole.Manager;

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
