using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AuthService.Contracts.Accounts;
using AuthService.Contracts.Sessions;
using Godleback.Shared.Framework.Results;

namespace Desktop.Services;

internal sealed class AccountsApi(HttpClient http)
{
    public Task<ApiResult<LoginResponse>> LoginAsync(string login, string password) =>
        SendAsync<LoginResponse>(HttpMethod.Post, "login", body: new LoginRequest(login, password),
            valid: response => IsSessionToken(response.Token) && IsActive(response.Account));

    public Task<ApiResult<SessionResponse>> GetSessionAsync(string token) =>
        SendAsync<SessionResponse>(HttpMethod.Get, "session", token,
            valid: response => response.AccountId != Guid.Empty && IsKnownRole(response.Role) &&
                !string.IsNullOrWhiteSpace(response.FirstName) && !string.IsNullOrWhiteSpace(response.LastName));

    public Task<ApiResult<LogoutResponse>> LogoutAsync(string token) =>
        SendAsync<LogoutResponse>(HttpMethod.Delete, "session", token, valid: response => response.SignedOut);

    public Task<ApiResult<AccountPageDto>> ListAsync(string token, int page, int pageSize, string search, string? role)
    {
        var query = $"accounts?page={page}&pageSize={pageSize}&search={Uri.EscapeDataString(search)}";
        if (role is not null)
            query += $"&role={Uri.EscapeDataString(role)}";

        return SendAsync<AccountPageDto>(HttpMethod.Get, query, token, valid: response =>
            response.Page == page && response.PageSize == pageSize && response.TotalCount >= 0 &&
            response.Items is not null && response.Items.All(IsActive));
    }

    public Task<ApiResult<AccountDto>> GetAccountAsync(string token, Guid id) =>
        SendAsync<AccountDto>(HttpMethod.Get, $"accounts/{id}", token,
            valid: response => response.Id == id && IsActive(response));

    public Task<ApiResult<AccountDto>> UpdateAsync(string token, Guid id, UpdateAccountRequest update) =>
        SendAsync<AccountDto>(HttpMethod.Put, $"accounts/{id}", token, update,
            valid: response => response.Id == id && IsActive(response));

    public Task<ApiResult<ReplaceAccountPasswordResponse>> ReplacePasswordAsync(
        string token, Guid id, string password, string confirmation) =>
        SendAsync<ReplaceAccountPasswordResponse>(HttpMethod.Put, $"accounts/{id}/password", token,
            new ReplaceAccountPasswordRequest(password, confirmation), valid: response => response.PasswordReplaced);

    public Task<ApiResult<DeletionConfirmed>> DeleteAsync(string token, Guid id) =>
        SendAsync(HttpMethod.Delete, $"accounts/{id}", token, noContent: DeletionConfirmed.Instance);

    private static bool IsActive(AccountDto? account) =>
        account is { State: "Active" } && account.Id != Guid.Empty && IsKnownRole(account.Role) &&
        !string.IsNullOrWhiteSpace(account.Login) && !string.IsNullOrWhiteSpace(account.FirstName) &&
        !string.IsNullOrWhiteSpace(account.LastName);

    private static bool IsSessionToken(string? token) =>
        token is { Length: 43 } && token.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private static bool IsKnownRole(string? role) => role is "Administrator" or "Manager" or "Chef";

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, string? token = null,
        object? body = null, Func<T, bool>? valid = null, T? noContent = null)
        where T : class
    {
        HttpStatusCode? status = null;
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (token is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (body is not null)
                request.Content = JsonContent.Create(body);

            using var timeout = new CancellationTokenSource(http.Timeout);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            status = response.StatusCode;
            if (status == HttpStatusCode.NoContent && noContent is not null)
                return new ApiResult<T>(noContent, null);

            var envelope = await response.Content.ReadFromJsonAsync<Envelope<T>>(timeout.Token).ConfigureAwait(false);
            if (status == HttpStatusCode.OK && noContent is null && envelope is { IsError: false, Error: null, Result: { } result } &&
                (valid is null || valid(result)))
                return new ApiResult<T>(result, null);

            if (!response.IsSuccessStatusCode && envelope?.Error?.Messages is { Count: > 0 } messages &&
                messages.All(message => !string.IsNullOrWhiteSpace(message?.Message)))
            {
                var errors = messages.Select(message => new ApiMessage(message.Message, message.InvalidField)).ToArray();
                return new ApiResult<T>(null, new ApiFailure(status, errors, status == HttpStatusCode.InternalServerError));
            }

            return Failed<T>(status, token is not null);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or
                                            OperationCanceledException or JsonException or NotSupportedException)
        {
            return Failed<T>(status, token is not null);
        }
    }

    private static ApiResult<T> Failed<T>(HttpStatusCode? status, bool hasSession) where T : class
    {
        var message = status switch
        {
            HttpStatusCode.Unauthorized when !hasSession => "Неверный логин или пароль.",
            HttpStatusCode.Unauthorized => "Сеанс недействителен. Войдите снова.",
            HttpStatusCode.TooManyRequests => "Слишком много попыток входа. Повторите попытку позже.",
            HttpStatusCode.Forbidden => "Сервер отказал в доступе.",
            HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout =>
                "Не удалось связаться с Accounts через nginx. Повторите запрос позже.",
            null => "Нет связи с сервером NomNom. Проверьте подключение и повторите запрос.",
            _ => "Сервер NomNom вернул неожиданный ответ.",
        };
        return new ApiResult<T>(null, new ApiFailure(status, [new ApiMessage(message, null)], true));
    }
}

internal sealed class DeletionConfirmed
{
    private DeletionConfirmed() { }

    public static DeletionConfirmed Instance { get; } = new();
}

internal sealed record ApiResult<T>(T? Value, ApiFailure? Failure) where T : class;

internal sealed record ApiMessage(string Text, string? Field)
{
    public string DisplayText => Field switch
    {
        "FirstName" => $"Имя: {Text}",
        "LastName" => $"Фамилия: {Text}",
        "Login" => $"Логин: {Text}",
        "Role" => $"Роль: {Text}",
        "Password" => $"Пароль: {Text}",
        "PasswordConfirmation" => $"Подтверждение пароля: {Text}",
        _ => Text,
    };
}

internal sealed record ApiFailure(HttpStatusCode? Status, IReadOnlyList<ApiMessage> Messages, bool Unconfirmed)
{
    public string Text => string.Join(Environment.NewLine, Messages.Select(message => message.DisplayText));
}
