using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Desktop.Models.Accounts;
using Desktop.Models.Sessions;

namespace Desktop.Services.Authentication;

internal sealed class AuthApiClient(HttpClient httpClient)
{
    private const string InvalidResponse = "Служба авторизации вернула неожиданный ответ. Повторите попытку позже.";
    private const string ServiceUnavailable = "Не удалось связаться со службой авторизации. Повторите попытку позже.";

    private sealed record LoginRequest(string Login, string Password);
    private sealed record RegisteredAccount(string Login);
    private sealed record LogoutResponse(bool SignedOut);

    public async Task<SignedInSession> SignInAsync(string login, string password, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "login")
        {
            Content = JsonContent.Create(new LoginRequest(login, password))
        };

        var session = await SendAsync<SignedInSession>(request, HttpStatusCode.OK, cancellationToken);
        if (session.Token is not { Length: 43 } ||
            session.Token.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')) ||
            !IsValidProfile(session.Account))
        {
            throw new AuthApiException(InvalidResponse);
        }

        return session;
    }

    public async Task<string> RegisterAsync(RegistrationRequest registration, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "register")
        {
            Content = JsonContent.Create(registration)
        };

        try
        {
            var account = await SendAsync<RegisteredAccount>(request, HttpStatusCode.Created, cancellationToken);
            if (string.IsNullOrWhiteSpace(account.Login))
                throw new AuthApiException(InvalidResponse);

            return account.Login;
        }
        catch (AuthApiException exception) when (exception.OutcomeUnconfirmed)
        {
            throw new AuthApiException("Результат регистрации не подтверждён. Попробуйте войти с указанным логином, прежде чем повторять регистрацию.");
        }
    }

    public async Task<AccountProfile> GetCurrentAccountAsync(string token, CancellationToken cancellationToken)
    {
        using var request = CreateSessionRequest(HttpMethod.Get, token);
        var account = await SendAsync<AccountProfile>(request, HttpStatusCode.OK, cancellationToken);
        if (!IsValidProfile(account))
            throw new AuthApiException(InvalidResponse);

        return account;
    }

    public async Task SignOutAsync(string token, CancellationToken cancellationToken)
    {
        using var request = CreateSessionRequest(HttpMethod.Delete, token);
        var result = await SendAsync<LogoutResponse>(request, HttpStatusCode.OK, cancellationToken);
        if (!result.SignedOut)
            throw new AuthApiException(InvalidResponse);
    }

    private static HttpRequestMessage CreateSessionRequest(HttpMethod method, string token) => new(method, "session")
    {
        Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) }
    };

    private async Task<T> SendAsync<T>(
        HttpRequestMessage request, HttpStatusCode successStatus, CancellationToken cancellationToken) where T : class
    {
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (response.StatusCode >= HttpStatusCode.InternalServerError)
                throw new AuthApiException(ServiceUnavailable, response.StatusCode);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new AuthApiException(RateLimitMessage(response.Headers.RetryAfter), response.StatusCode);

            var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            if (body.ValueKind == JsonValueKind.Object)
            {
                if (response.StatusCode == successStatus &&
                    body.TryGetProperty("result", out var result) &&
                    result.Deserialize<T>(JsonSerializerOptions.Web) is { } data)
                {
                    return data;
                }

                if (!response.IsSuccessStatusCode &&
                    body.TryGetProperty("error", out var error) &&
                    error.ValueKind == JsonValueKind.Object &&
                    ReadErrorMessage(error) is { } details)
                {
                    throw new AuthApiException(details, response.StatusCode);
                }
            }

            throw new AuthApiException(InvalidResponse);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AuthApiException(ServiceUnavailable);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw new AuthApiException(ServiceUnavailable);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new AuthApiException(InvalidResponse);
        }
    }

    private static bool IsValidProfile(AccountProfile? account) => account is not null &&
        !string.IsNullOrWhiteSpace(account.FirstName) && !string.IsNullOrWhiteSpace(account.LastName) &&
        account.Role is "Administrator" or "Chef" or "Manager";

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
