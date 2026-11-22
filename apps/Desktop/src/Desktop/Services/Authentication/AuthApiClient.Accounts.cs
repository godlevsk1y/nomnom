using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using AuthService.Contracts.Accounts;

namespace Desktop.Services.Authentication;

internal sealed partial class AuthApiClient
{
    public async Task<AccountPageDto> ListAccountsAsync(
        string token, int page, string search, string role, CancellationToken cancellationToken)
    {
        var path = "accounts?page=" + page.ToString(CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(search))
            path += "&search=" + Uri.EscapeDataString(search.Trim());
        if (!string.IsNullOrWhiteSpace(role))
            path += "&role=" + Uri.EscapeDataString(role);

        using var request = CreateAuthorizedRequest(HttpMethod.Get, path, token);
        var result = await SendAsync<AccountPageDto>(request, HttpStatusCode.OK, cancellationToken);

        if (result.Items is null || result.Page != page || result.PageSize <= 0 || result.TotalCount < 0 ||
            result.Items.Any(account => !IsValidAccount(account)))
        {
            throw new AuthApiException(InvalidResponse);
        }

        return result;
    }

    public async Task<AccountDto> GetAccountAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        using var request = CreateAuthorizedRequest(HttpMethod.Get, $"accounts/{id}", token);
        return await ReadAccountAsync(request, HttpStatusCode.OK, cancellationToken, id);
    }

    public async Task<AccountDto> CreateAccountAsync(
        string token, CreateAccountRequest account, CancellationToken cancellationToken)
    {
        using var request = CreateAuthorizedRequest(HttpMethod.Post, "accounts", token);
        request.Content = JsonContent.Create(account);
        return await ReadAccountAsync(request, HttpStatusCode.Created, cancellationToken);
    }

    public async Task<AccountDto> UpdateAccountAsync(
        string token, Guid id, UpdateAccountRequest account, CancellationToken cancellationToken)
    {
        using var request = CreateAuthorizedRequest(HttpMethod.Put, $"accounts/{id}", token);
        request.Content = JsonContent.Create(account);
        return await ReadAccountAsync(request, HttpStatusCode.OK, cancellationToken, id);
    }

    public async Task ReplaceAccountPasswordAsync(
        string token, Guid id, ReplaceAccountPasswordRequest password, CancellationToken cancellationToken)
    {
        using var request = CreateAuthorizedRequest(HttpMethod.Put, $"accounts/{id}/password", token);
        request.Content = JsonContent.Create(password);
        var result = await SendAsync<ReplaceAccountPasswordResponse>(request, HttpStatusCode.OK, cancellationToken);
        if (!result.PasswordReplaced)
            throw new AuthApiException(InvalidResponse);
    }

    public async Task DeleteAccountAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        using var request = CreateAuthorizedRequest(HttpMethod.Delete, $"accounts/{id}", token);
        await SendAsync(request, HttpStatusCode.NoContent, cancellationToken);
    }

    private async Task<AccountDto> ReadAccountAsync(
        HttpRequestMessage request, HttpStatusCode status, CancellationToken cancellationToken, Guid? expectedId = null)
    {
        var account = await SendAsync<AccountDto>(request, status, cancellationToken);
        if (!IsValidAccount(account) || (expectedId.HasValue && account.Id != expectedId.Value))
            throw new AuthApiException(InvalidResponse);

        return account;
    }

    private static bool IsValidAccount(AccountDto? account) => account is not null &&
        !string.IsNullOrWhiteSpace(account.Login) &&
        IsValidProfile(account.Id, account.FirstName, account.LastName, account.Role);
}
